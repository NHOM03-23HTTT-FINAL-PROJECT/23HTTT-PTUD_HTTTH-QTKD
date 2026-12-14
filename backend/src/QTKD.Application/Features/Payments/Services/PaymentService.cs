using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Signatures;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;

namespace QTKD.Application.Features.Payments;

public sealed partial class PaymentService(IPaymentRepository repository, TimeProvider clock, IPriceMailSender? mail = null, IContractFileStorage? files = null,
    SigningOptions? links = null)
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Only contracts and periods a statement can be created for right now.</summary>
    public async Task<PaymentOptions> Options(CancellationToken ct)
    {
        var options = await repository.ContractOptionsAsync(ct);
        var sources = await repository.SourcesAsync(options.SelectMany(o => o.Periods.Select(p => (o.ContractId, p))).ToList(), ct);
        var contracts = new List<PaymentContractOption>();
        var notices = new List<PaymentNotice>();
        foreach (var option in options)
        {
            var periods = new List<string>();
            foreach (var period in option.Periods)
            {
                if (!sources.TryGetValue((option.ContractId, period), out var source)) continue;
                var result = Evaluate(source, period);
                if (result.CanCreate) periods.Add(period);
                else notices.AddRange(SalesNotices(source, period, result.Issues));
            }
            if (periods.Count > 0) contracts.Add(option with { Periods = periods });
        }
        await repository.NotifyOnceAsync(notices, Now, ct);
        await repository.SaveAsync(ct);
        return new(contracts);
    }

    public async Task<PaymentPage> List(PaymentListQuery request, CancellationToken ct, Actor? actor = null)
    {
        var query = PaymentValidator.List(request);
        var (items, total, counts) = await repository.ListAsync(query, ct, actor);
        return new PaymentPage(items, total, query.Page, query.PageSize, counts);
    }

    public async Task<PaymentCheckResult> Check(PaymentCheckRequest request, CancellationToken ct)
    {
        PaymentValidator.Check(request);
        var source = await Load(request.ContractId, request.BillingPeriod, false, ct);
        var result = Evaluate(source, request.BillingPeriod);
        await repository.NotifyOnceAsync(SalesNotices(source, request.BillingPeriod, result.Issues).ToList(), Now, ct);
        await repository.SaveAsync(ct);
        return result;
    }

    public async Task<PaymentDetail> Create(Actor actor, PaymentCreateRequest request, CancellationToken ct)
    {
        PaymentValidator.Create(request);
        var code = await repository.WriteAsync(async () =>
        {
            var source = await Load(request.ContractId, request.BillingPeriod, true, ct);
            var check = Evaluate(source, request.BillingPeriod);
            if (check.Existing is { } existing && check.Issues.All(i => i.Code == "PAYMENT_IN_PROGRESS"))
                throw new BusinessException("PAYMENT_IN_PROGRESS", 409, new { existing = existing.Code, message = check.Issues[0].Message });
            if (!check.CanCreate) throw new BusinessException("PAYMENT_NOT_ELIGIBLE", 409, new { issues = check.Issues });
            if (check.Preview!.SourceToken != request.SourceToken)
                throw new BusinessException("PAYMENT_SOURCE_CHANGED", 409, new
                {
                    message = "Hợp đồng, bảng giá hoặc sản lượng đã thay đổi. Vui lòng kiểm tra lại dữ liệu trước khi lập bảng.",
                });

            var now = Now;
            var statement = Build(source, request.BillingPeriod, actor, now,
                await repository.NextCodeAsync(LocalYear(now), ct), out var lines);
            repository.Add(statement, lines);
            repository.AddHistory(statement.StatementId, actor.Id, "PAYMENT_CREATE", null, PaymentStatus.Draft);
            await repository.SaveAsync(ct);
            return statement.Code;
        }, ct);
        return await Get(actor, code, ct);
    }

    public Task<PaymentDetail> Get(string code, CancellationToken ct, Actor? actor = null) =>
        GetCoreAsync(code, actor, ct);

    public async Task<PaymentDetail> Get(Actor actor, string code, CancellationToken ct)
    {
        await RequireReadable(actor, code, ct);
        return await GetCoreAsync(code, actor, ct);
    }

    public async Task RequireReadable(Actor actor, string code, CancellationToken ct)
    {
        if (actor.Role == "Accountant" && !await repository.CanReadAsAccountant(code, actor.Id, ct))
            throw new BusinessException("NOT_FOUND", 404);
    }

    private async Task<PaymentDetail> GetCoreAsync(string code, Actor? actor, CancellationToken ct)
    {
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        var source = await Load(s.ContractId, s.BillingPeriod, false, ct);
        var reconciliation = await repository.ReconciliationAsync(s.StatementId, false, ct);
        var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);
        var accountingManager = await repository.ActiveDepartmentManagerAsync("KTOAN", ct);
        var boardManager = await repository.ActiveDepartmentManagerAsync("BGD", ct);
        var isCreatorCheckingSubmit = actor is not null
            && PaymentApprovalService.IsEligibleCreator(actor, s)
            && s.Status is PaymentStatus.Reconciled or PaymentStatus.Rejected;
        var hasAccounting = PaymentApprovalRoute.HasAccountingReviewStep(s.CreatedByRole);
        var hasAccountingReviewer = !isCreatorCheckingSubmit || !hasAccounting
            || await repository.HasEligibleAccountingReviewerAsync(s.CreatedBy, actor!.Id, ct);
        var boardApprover = isCreatorCheckingSubmit && !hasAccounting
            ? await repository.ActiveBoardApproverAsync(UserRole.BoardMember, s.CreatedBy, actor!.Id, ct)
            : null;
        return ToDetail(record, source, reconciliation, lifecycle, actor, accountingManager, boardManager, files, hasAccountingReviewer, boardApprover);
    }

    public async Task<PaymentDetail> Confirm(Actor actor, string code, CancellationToken ct)
    {
        await repository.WriteAsync(async () =>
        {
            var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var s = record.Statement;
            if (s.Status != PaymentStatus.Draft)
                throw new BusinessException("PAYMENT_NOT_DRAFT", 409, new { message = "Bảng thanh toán không còn ở trạng thái Nháp." });
            var source = await Load(s.ContractId, s.BillingPeriod, true, ct);
            var change = SourceChange(record, source);
            if (change is { PeriodUnlocked: true })
                throw new BusinessException("PERIOD_UNLOCKED", 409, new { message = change.Message });
            if (change is not null) throw new BusinessException("PAYMENT_SOURCE_CHANGED", 409, new { message = change.Message });
            var failed = Checks(record, source).Where(c => !c.Passed).ToList();
            if (failed.Count > 0)
                throw new BusinessException("PAYMENT_CHECK_FAILED", 409, new { message = failed[0].Message, checks = failed });

            s.Status = PaymentStatus.Calculated;
            repository.AddHistory(s.StatementId, actor.Id, "PAYMENT_CALCULATE", PaymentStatus.Draft, PaymentStatus.Calculated);
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await Get(actor, code, ct);
    }

    private async Task<PaymentSource> Load(Guid contractId, string period, bool lockPeriod, CancellationToken ct) =>
        await repository.SourceAsync(contractId, period, lockPeriod, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    internal static PaymentCheckResult Evaluate(PaymentSource source, string period)
    {
        var issues = new List<PaymentIssue>();
        var warnings = new List<PaymentIssue>();
        var label = PeriodLabel(period);
        var (start, end) = Range(period);
        var contract = source.Contract;
        PaymentExistingRef? existing = null;

        if (source.Processing is { } processing)
        {
            existing = new(processing.Code, processing.Status.ToString());
            issues.Add(new("PAYMENT_IN_PROGRESS", $"Kỳ {label} đã có bảng {processing.Code} đang xử lý. Mở bảng hiện có để tiếp tục, không tạo bảng trùng."));
        }
        else if (source.Issued is { } issued)
        {
            existing = new(issued.Code, issued.Status.ToString());
            issues.Add(new("PAYMENT_ISSUED", $"Hợp đồng {contract.Code} kỳ {label} đã có bảng {issued.Code} phát hành. Nếu có sai lệch, hãy lập yêu cầu chỉnh sửa."));
        }

        var inTerm = contract.Status is ContractStatus.Active or ContractStatus.Expired && contract.Start <= end && contract.EffectiveEnd >= start;
        if (!inTerm)
            issues.Add(new("CONTRACT_NOT_ACTIVE", $"Hợp đồng {contract.Code} không có hiệu lực trong kỳ {label}. Đã thông báo Phòng Kinh doanh bổ sung."));
        if (!source.HasEffectivePriceList)
            issues.Add(new("PRICE_LIST_MISSING", $"Hợp đồng {contract.Code} chưa có bảng giá Effective áp dụng trong kỳ {label}. Đã thông báo Phòng Kinh doanh bổ sung."));

        var volume = source.Period;
        if (volume is not { IsLockedForBilling: true, LockedRevision: not null })
            issues.Add(new("PERIOD_NOT_LOCKED", volume is null || volume.LockedRevision is null
                ? $"Kỳ sản lượng {label} chưa khóa. Không thể lập bảng thanh toán từ sản lượng chưa khóa. Đề nghị Phòng Khai thác hoàn tất xác nhận và khóa kỳ."
                : $"Kỳ sản lượng {label} đang mở khóa để điều chỉnh. Đề nghị Phòng Khai thác hoàn tất xác nhận và khóa lại kỳ."));
        else if (source.Lines.Count == 0)
            issues.Add(new("VOLUME_EMPTY", $"Kỳ sản lượng {label} đã khóa nhưng không có dòng sản lượng để tính phí."));
        else
        {
            var missing = source.Lines.Where(l => l.Price is null).Select(LineLabel).Distinct().ToList();
            if (missing.Count > 0)
                issues.Add(new("PRICE_MISSING",
                    "Có dịch vụ chưa có đơn giá trong bảng giá. Đã thông báo Nhân viên Kinh doanh lập bảng giá cập nhật; không nhập đơn giá thủ công.",
                    missing));
        }

        if (contract.Customer.Status == ActiveStatus.Suspended)
            warnings.Add(new("CUSTOMER_SUSPENDED", (contract.Customer.StatusDecidedAt is { } since
                ? $"Khách hàng đang Tạm ngưng từ {LocalDate(since):dd/MM/yyyy}. "
                : "Khách hàng đang Tạm ngưng. ") + "Chỉ lập bảng cho dịch vụ đã thực hiện theo hợp đồng và sản lượng đã khóa."));

        var canCreate = issues.Count == 0;
        PaymentPreview? preview = null;
        if (volume is { IsLockedForBilling: true, LockedRevision: { } revision })
            preview = new(revision, volume.LockedByName, volume.LockedAt, PriceListLabel(source.Lines),
                source.Lines.Select(l => new PaymentPreviewLine(l.VolumeLineId, l.ServiceName, l.AreaCode, l.Unit, l.Quantity, l.Price?.UnitPrice)).ToList(),
                Token(revision, source.Lines));
        return new(canCreate, issues, warnings, preview, existing);
    }

    private static IEnumerable<PaymentNotice> SalesNotices(PaymentSource source, string period, IReadOnlyList<PaymentIssue> issues)
    {
        var contract = source.Contract;
        foreach (var issue in issues.Where(i => i.Code is "CONTRACT_NOT_ACTIVE" or "PRICE_LIST_MISSING" or "PRICE_MISSING"))
        {
            var text = issue.Code switch
            {
                "PRICE_MISSING" => $"Hợp đồng {contract.Code} kỳ {PeriodLabel(period)} có dịch vụ chưa có đơn giá: {string.Join("; ", issue.Items!)}. Vui lòng lập bảng giá cập nhật.",
                "PRICE_LIST_MISSING" => $"Hợp đồng {contract.Code} chưa có bảng giá Effective trong kỳ {PeriodLabel(period)}. Vui lòng bổ sung để Kế toán lập bảng thanh toán.",
                _ => $"Hợp đồng {contract.Code} không có hiệu lực trong kỳ {PeriodLabel(period)}. Vui lòng kiểm tra để Kế toán lập bảng thanh toán.",
            };
            var detail = issue.Items is null ? "" : string.Join("|", issue.Items);
            yield return new(contract.OwnerId, contract.Id, $"payments:{issue.Code}:{contract.Id:N}:{period}:{Hash(detail)[..12]}", text);
        }
    }

    internal static PaymentStatement Build(PaymentSource source, string period, Actor actor, DateTime now, string code,
        out List<PaymentStatementLine> lines)
    {
        var statementId = Guid.NewGuid();
        (lines, var subtotal, var tax) = Priced(source, statementId);
        var customer = source.Contract.Customer;
        return new PaymentStatement
        {
            StatementId = statementId, Code = code, ContractId = source.Contract.Id, BillingPeriod = period,
            PriceListId = LatestPriceList(source),
            VolumePeriodId = source.Period!.Id, VolumeRevision = source.Period.LockedRevision!.Value,
            CustomerNameSnapshot = customer.Name, TaxCodeSnapshot = customer.TaxCode, AddressSnapshot = customer.Address,
            RepresentativeSnapshot = customer.Representative,
            Subtotal = subtotal, TaxAmount = tax, TotalAmount = subtotal + tax, Status = PaymentStatus.Draft,
            CreatedBy = actor.Id, CreatedAt = now, Version = 1,
            CreatedByRole = actor.Role switch
            {
                nameof(UserRole.Accountant) => UserRole.Accountant,
                nameof(UserRole.AccountingManager) => UserRole.AccountingManager,
                _ => throw new BusinessException("FORBIDDEN", 403),
            },
        };
    }

    /// <summary>One statement line per locked volume line, priced from the effective price list; every line must have a price.</summary>
    private static (List<PaymentStatementLine> Lines, decimal Subtotal, decimal Tax) Priced(PaymentSource source, Guid statementId)
    {
        var lines = source.Lines.Select(l => new PaymentStatementLine
        {
            LineId = Guid.NewGuid(), StatementId = statementId, PriceListLineId = l.Price!.PriceListLineId, VolumeLineId = l.VolumeLineId,
            Quantity = l.Quantity, UnitPrice = l.Price.UnitPrice, Amount = Amount(l.Quantity, l.Price.UnitPrice), IsMandatory = l.Mandatory,
        }).ToList();
        var subtotal = lines.Sum(l => l.Amount);
        var tax = source.Lines.Zip(lines, (s, l) => LineTax(l.Amount, s.Price!.TaxRate)).Sum();
        return (lines, subtotal, tax);
    }

    private static Guid LatestPriceList(PaymentSource source) =>
        source.Lines.Select(l => l.Price!).OrderByDescending(p => p.EffectiveFrom).First().PriceListId;

    internal static PaymentDetail ToDetail(
        PaymentStatementRecord record,
        PaymentSource source,
        PaymentReconciliationRecord? reconciliation,
        PaymentLifecycleData lifecycle,
        Actor? actor,
        PaymentDepartmentManager? accountingManager,
        PaymentDepartmentManager? boardManager,
        IContractFileStorage? fileStorage,
        bool hasAccountingReviewer = true,
        PaymentBoardApprover? boardApprover = null)
    {
        var s = record.Statement;
        var viewer = actor?.Id ?? Guid.Empty;
        var activePreSign = s.Status is PaymentStatus.Draft or PaymentStatus.Calculated or PaymentStatus.Reconciled or PaymentStatus.Submitted or PaymentStatus.Revision;
        var change = activePreSign ? SourceChange(record, source) : null;
        var changed = change is null ? [] : ChangedLines(record, source);
        var warnings = Evaluate(source, s.BillingPeriod).Warnings;
        var checks = Checks(record, source);
        var volume = VolumeResult(reconciliation, s, change);

        var reconciliationSummary = BuildReconciliationSummary(lifecycle.Reconciliation, lifecycle.VolumeConfirmedByName, change);
        var pendingView = lifecycle.PendingChangeRequest is { } pending
            ? new PaymentPendingRequestView(pending.RequestId, pending.RequestType.ToString(), pending.Reason,
                lifecycle.PendingChangeRequestedByName ?? "Người yêu cầu", pending.RequestedAt)
            : null;

        var approval = PaymentApprovalService.BuildApprovalProgress(
            record, source, lifecycle, actor, accountingManager, boardManager, change, hasAccountingReviewer, boardApprover);
        var issueCheck = s.Status is PaymentStatus.Signed or PaymentStatus.Issued
            ? PaymentIssueService.BuildIssuePreview(record, lifecycle, actor, fileStorage)
            : null;
        var issueDelivery = lifecycle.LatestIssueDelivery is { } delivery
            ? new PaymentDeliveryView(delivery.Id, delivery.State, delivery.Recipient, delivery.Attempts, delivery.SentAt)
            : null;

        return new PaymentDetail(
            s.StatementId,
            s.Code,
            s.Status.ToString(),
            record.ContractCode,
            s.CustomerNameSnapshot,
            s.BillingPeriod,
            record.CreatedByName,
            s.CreatedAt,
            new PaymentSourceInfo(s.VolumeRevision, source.Period?.LockedByName, source.Period?.LockedAt,
                $"{record.PriceListCode} · phiên bản {record.PriceListVersionNo}", record.PriceListFrom, s.CustomerNameSnapshot, s.TaxCodeSnapshot),
            record.Lines.Select(l => new PaymentLineView(l.Line.LineId, l.Line.VolumeLineId, l.ServiceName, l.AreaCode, l.Unit, l.Line.Quantity,
                l.Line.UnitPrice, l.Line.Amount, l.TaxRate, LineTax(l.Line.Amount, l.TaxRate), changed.Contains(l.Line.VolumeLineId))).ToList(),
            s.Subtotal,
            s.TaxAmount,
            s.TotalAmount,
            checks,
            change,
            warnings,
            new PaymentReconciliationView(volume, reconciliation?.Row.PriceConfirmedAt, reconciliation?.Row.PriceMismatchAt is not null,
                reconciliation?.Row.SentToCustomerAt, reconciliation?.Row.CustomerResult?.ToString()),
            s.Status == PaymentStatus.Calculated && s.CreatedBy == viewer && change is null && volume is null or { Status: "Discrepancy" or "Stale" },
            s.Status == PaymentStatus.Calculated && s.CreatedBy == viewer && change is null && volume is { Status: "Confirmed" },
            Editable.Contains(s.Status) && s.CreatedBy == viewer,
            s.Version,
            s.CreatedBy,
            s.SubmissionNote,
            s.IsLocked,
            s.IssuedAt,
            record.IssuedByName,
            lifecycle.OriginalStatement,
            lifecycle.AdjustedByStatements,
            reconciliationSummary,
            pendingView,
            approval,
            issueCheck,
            issueDelivery);
    }

    internal static PaymentApprovalReconciliationSummary BuildReconciliationSummary(Reconciliation? r, string? volumeConfirmedByName, PaymentSourceChange? sourceChange)
    {
        if (r is null)
            return new PaymentApprovalReconciliationSummary(false, null, null, false, null, null, null, null, null, false);

        var volumeOk = r.VolumeConfirmedBy is not null && r.VolumeConfirmedAt is not null && (r.VolumeStatus is null || r.VolumeStatus == "Confirmed");
        var priceOk = r.PriceConfirmedAt is not null && r.PriceMismatchAt is null;
        var customerAgreed = r.CustomerResult == CustomerResult.Agreed;
        var isValid = volumeOk && priceOk && customerAgreed && r.CompletedAt is not null && sourceChange is null;
        return new PaymentApprovalReconciliationSummary(
            volumeOk,
            volumeConfirmedByName,
            r.VolumeConfirmedAt,
            priceOk,
            r.PriceConfirmedAt,
            r.CustomerResult?.ToString(),
            r.CustomerFeedback,
            r.SentToCustomerAt,
            r.CompletedAt,
            isValid);
    }

    internal static IReadOnlyList<PaymentCheckItem> Checks(PaymentStatementRecord record, PaymentSource source)
    {
        var s = record.Statement;
        var label = PeriodLabel(s.BillingPeriod);
        var covered = record.Lines.Select(l => l.Line.VolumeLineId).ToHashSet();
        var missingLines = source.Lines.Count(l => !covered.Contains(l.VolumeLineId));
        var missingMandatory = source.Lines.Count(l => l.Mandatory && !covered.Contains(l.VolumeLineId));
        var unpriced = source.Lines.Where(l => l.Price is null && covered.Contains(l.VolumeLineId)).Select(LineLabel).ToList();
        var locked = source.Period is { IsLockedForBilling: true } && source.Period.LockedRevision == s.VolumeRevision;
        var linesPassed = record.Lines.Count > 0 && missingLines == 0 && missingMandatory == 0;
        var linesMsg = record.Lines.Count == 0
            ? "Bảng thanh toán chưa có dòng dịch vụ nào (PAY-04)"
            : missingMandatory > 0
                ? $"Thiếu {missingMandatory} dòng dịch vụ bắt buộc so với sản lượng đã khóa (PAY-04)"
                : missingLines == 0
                    ? $"Đủ {record.Lines.Count} dòng dịch vụ theo sản lượng đã khóa"
                    : $"Thiếu {missingLines} dòng dịch vụ so với sản lượng đã khóa";
        return
        [
            new("LINES", linesMsg, linesPassed),
            new("PRICES", unpriced.Count == 0 ? "Mọi dòng có đơn giá" : $"{unpriced.Count} dòng chưa có đơn giá: {string.Join("; ", unpriced)}",
                unpriced.Count == 0),
            new("TOTAL", s.TotalAmount >= 0 && s.Subtotal >= 0 && s.TaxAmount >= 0 && s.TotalAmount == s.Subtotal + s.TaxAmount
                ? $"Tổng tiền không âm: {Money(s.TotalAmount)} ₫"
                : "Tổng tiền âm hoặc sai lệch cộng thuế (PAY-04)", s.TotalAmount >= 0 && s.Subtotal >= 0 && s.TaxAmount >= 0 && s.TotalAmount == s.Subtotal + s.TaxAmount),
            new("PERIOD", locked ? $"Kỳ {label} đang khóa, không có điều chỉnh chưa xử lý"
                : source.Period is { IsLockedForBilling: true } ? $"Kỳ {label} đã khóa lại với phiên bản mới, có thay đổi chưa xử lý"
                : $"Kỳ {label} đang mở khóa", locked),
        ];
    }

    internal static PaymentSourceChange? SourceChange(PaymentStatementRecord record, PaymentSource source)
    {
        var s = record.Statement;
        var label = PeriodLabel(s.BillingPeriod);
        if (source.Period is not { IsLockedForBilling: true })
            return new($"Kỳ sản lượng {label} đang mở khóa để điều chỉnh. Vui lòng chờ kỳ được khóa lại.", null, true);
        var revision = source.Period.LockedRevision;
        var current = source.Lines.ToDictionary(l => l.VolumeLineId);
        var details = new List<string>();
        foreach (var l in record.Lines)
        {
            if (!current.TryGetValue(l.Line.VolumeLineId, out var now)) { details.Add($"Dòng {l.ServiceName} không còn trong sản lượng đã khóa"); continue; }
            if (now.Quantity != l.Line.Quantity)
                details.Add($"Dòng {l.ServiceName} thay đổi {Money(l.Line.Quantity)} → {Money(now.Quantity)} {now.Unit}");
            else if (now.Price?.UnitPrice != l.Line.UnitPrice)
                details.Add($"Dòng {l.ServiceName} đổi đơn giá {Money(l.Line.UnitPrice)} → {(now.Price is null ? "chưa có đơn giá" : Money(now.Price.UnitPrice))}");
        }
        var added = source.Lines.Count(l => record.Lines.All(r => r.Line.VolumeLineId != l.VolumeLineId));
        if (added > 0) details.Add($"Có thêm {added} dòng sản lượng mới");
        if (revision == s.VolumeRevision && details.Count == 0) return null;
        var head = revision != s.VolumeRevision
            ? $"Sản lượng kỳ {label} đã được khóa lại với phiên bản v{revision}."
            : $"Bảng giá áp dụng trong kỳ {label} đã thay đổi.";
        return new($"{head} {string.Join(". ", details)}".Trim(), revision != s.VolumeRevision ? revision : null, false);
    }

    internal static HashSet<Guid> ChangedLines(PaymentStatementRecord record, PaymentSource source)
    {
        var current = source.Lines.ToDictionary(l => l.VolumeLineId);
        return record.Lines.Where(l => !current.TryGetValue(l.Line.VolumeLineId, out var now) || now.Quantity != l.Line.Quantity
                || now.Price?.UnitPrice != l.Line.UnitPrice)
            .Select(l => l.Line.VolumeLineId).ToHashSet();
    }

    private static string? PriceListLabel(IReadOnlyList<PaymentSourceLine> lines) =>
        lines.Select(l => l.Price).OfType<PaymentPrice>().OrderByDescending(p => p.EffectiveFrom).Select(p =>
            $"{p.PriceListCode} · phiên bản {p.VersionNo}").FirstOrDefault();

    private static string Token(int revision, IEnumerable<PaymentSourceLine> lines)
    {
        var text = revision + ";" + string.Join(";", lines.OrderBy(l => l.VolumeLineId)
            .Select(l => $"{l.VolumeLineId:N}:{l.Quantity.ToString(CultureInfo.InvariantCulture)}:{l.Price?.PriceListLineId:N}:{l.Price?.UnitPrice.ToString(CultureInfo.InvariantCulture)}"));
        return Hash(text);
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    internal static decimal Amount(decimal quantity, decimal unitPrice) => Math.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);

    internal static decimal LineTax(decimal amount, decimal taxRate) => Math.Round(amount * taxRate / 100m, 2, MidpointRounding.AwayFromZero);

    private static string LineLabel(PaymentSourceLine l) => $"{l.ServiceName} · {l.AreaCode ?? "không gắn khu vực"} · {l.Unit}";

    private static (DateOnly Start, DateOnly End) Range(string period)
    {
        var start = DateOnly.ParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return (start, start.AddMonths(1).AddDays(-1));
    }

    internal static string PeriodLabel(string period) => $"{period[5..]}/{period[..4]}";

    internal static string Money(decimal value) => value.ToString("#,##0", Vi);

    private static DateTime LocalDate(DateTime utc) => utc.AddHours(7);

    private static int LocalYear(DateTime utc) => utc.AddHours(7).Year;
}
