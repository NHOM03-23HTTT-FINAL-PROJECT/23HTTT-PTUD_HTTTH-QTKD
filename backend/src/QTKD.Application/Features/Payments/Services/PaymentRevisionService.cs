using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

/// <summary>Revision requests for payment statements that can no longer be edited directly.</summary>
public sealed class PaymentRevisionService(IPaymentRepository payments, IPaymentRevisionRepository repository,
    IPaymentCancellationRepository statements, IContractFileStorage files, PaymentService readAccess)
{
    public static readonly PaymentStatus[] Requestable =
        [PaymentStatus.Submitted, PaymentStatus.Approved, PaymentStatus.Signing, PaymentStatus.Signed, PaymentStatus.Issued];

    public static readonly string[] Sources = ["Review", "SourceChange", "SignedCheck", "CustomerFeedback"];
    private static readonly string[] DocumentTypes = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".eml", ".msg"];
    private const long MaxFileSize = 20 * 1024 * 1024;

    public async Task<PaymentRevisionView> View(Actor actor, string code, CancellationToken ct)
    {
        await readAccess.RequireReadable(actor, code, ct);
        var record = await payments.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        var row = await statements.FindAsync(s.StatementId, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var requests = await repository.RequestsAsync(s.StatementId, ct);
        var adjustment = s.Status is PaymentStatus.Signed or PaymentStatus.Issued ? await repository.AdjustmentInProgressAsync(s.StatementId, ct) : null;
        var adjustments = await repository.AdjustmentsAsync(s.StatementId, ct);
        var canAdjust = CanAdjust(s.Status, requests, adjustments) && !row.PendingRevision && !row.PendingCancellation;
        var (blocker, kind) = Blocker(s.Status, s.CreatedBy == actor.Id, row.PendingRevision, row.PendingCancellation, adjustment, canAdjust);

        var source = s.Status is PaymentStatus.Rejected or PaymentStatus.Cancelled ? null
            : await payments.SourceAsync(s.ContractId, s.BillingPeriod, false, ct);
        var change = source is null ? null : PaymentService.SourceChange(record, source);
        var changed = change is null || source is null ? [] : PaymentService.ChangedLines(record, source);
        var current = source?.Lines.ToDictionary(l => l.VolumeLineId) ?? [];
        var lines = record.Lines.Select(l =>
        {
            var now = change is null ? null : current.GetValueOrDefault(l.Line.VolumeLineId);
            return new PaymentRevisionLine(l.Line.VolumeLineId, l.ServiceName, l.AreaCode, l.Unit, l.Line.Quantity, l.Line.UnitPrice, l.Line.Amount,
                now?.Quantity, now is null ? null : PaymentService.Amount(now.Quantity, l.Line.UnitPrice), changed.Contains(l.Line.VolumeLineId));
        }).ToList();

        var step = Requestable.Contains(s.Status) ? await statements.RunningStepAsync(s.StatementId, ct) : null;
        var signing = Requestable.Contains(s.Status) ? await statements.RunningSigningAsync(s.StatementId, ct) : null;
        return new PaymentRevisionView(s.Code, s.Status.ToString(), record.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod, s.TotalAmount,
            step is null ? null : new(step.StepName, step.Assignee),
            signing is null ? null : new(signing.Status.ToString(), signing.SentAt, signing.CustomerSignerName),
            s.Status is PaymentStatus.Signed or PaymentStatus.Issued, change, lines,
            requests.Select(r => Item(r, actor)).ToList(), blocker is null, blocker, kind, adjustment, canAdjust,
            adjustments.Select(a => new PaymentAdjustmentItem(a.Code, a.Status.ToString(), a.TotalAmount, a.VolumeRevision, a.CreatedAt)).ToList());
    }

    /// <summary>Drafts an adjustment statement from the current source data; the signed statement keeps its figures.</summary>
    public async Task<PaymentRevisionView> Adjust(Actor actor, string code, CancellationToken ct)
    {
        await payments.WriteAsync(async () =>
        {
            var record = await payments.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var original = record.Statement;
            var row = await statements.FindAsync(original.StatementId, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var allowed = CanAdjust(original.Status, await repository.RequestsAsync(original.StatementId, ct),
                await repository.AdjustmentsAsync(original.StatementId, ct)) && !row.PendingRevision && !row.PendingCancellation;
            if (!allowed)
                throw new BusinessException("ADJUSTMENT_NOT_ALLOWED", 409, new
                {
                    message = "Bảng không có yêu cầu chỉnh sửa đã duyệt đang chờ lập bảng điều chỉnh, hoặc bảng điều chỉnh đã được lập.",
                });

            var source = await payments.SourceAsync(original.ContractId, original.BillingPeriod, true, ct)
                ?? throw new BusinessException("NOT_FOUND", 404);
            var check = PaymentService.Evaluate(source with { Processing = null, Issued = null }, original.BillingPeriod);
            if (!check.CanCreate) throw new BusinessException("PAYMENT_NOT_ELIGIBLE", 409, new { message = check.Issues[0].Message, issues = check.Issues });

            var now = DateTime.UtcNow;
            var statement = PaymentService.Build(source, original.BillingPeriod, actor, now,
                await payments.NextCodeAsync(now.AddHours(7).Year, ct), out var lines);
            statement.OriginalStatementId = original.StatementId;
            payments.Add(statement, lines);
            payments.AddHistory(statement.StatementId, actor.Id, "PAYMENT_CREATE", null, PaymentStatus.Draft, note: $"Bảng điều chỉnh của {code}");
            await payments.SaveAsync(ct);
            return true;
        }, ct);
        return await View(actor, code, ct);
    }

    private static bool CanAdjust(PaymentStatus status, IReadOnlyList<PaymentRevisionRow> requests, IReadOnlyList<PaymentAdjustmentRow> adjustments)
    {
        if (status is not (PaymentStatus.Signed or PaymentStatus.Issued)) return false;
        var approved = requests.Where(r => r.Status == ChangeRequestStatus.Approved).Max(r => r.DecidedAt);
        var made = adjustments.Where(a => a.Status is not (PaymentStatus.Rejected or PaymentStatus.Cancelled)).Max(a => (DateTime?)a.CreatedAt);
        return approved is not null && (made is null || made < approved);
    }

    public async Task<PaymentRevisionView> Create(Actor actor, string code, PaymentRevisionCreate request, Stream? content, string? fileName,
        long length, CancellationToken ct)
    {
        var errors = new Dictionary<string, string>();
        var sourceKind = request.Source?.Trim() ?? "";
        if (!Sources.Contains(sourceKind)) errors["source"] = "Chọn nguồn phát hiện sai sót.";
        var description = Text(request.Description, "Nhập nội dung sai sót.", errors, "description");
        var reason = Text(request.Reason, "Nhập lý do chỉnh sửa.", errors, "reason");
        var hasFile = content is not null && !string.IsNullOrWhiteSpace(fileName) && length > 0;
        if (hasFile && !DocumentTypes.Contains(Path.GetExtension(fileName!).ToLowerInvariant()))
            errors["file"] = $"Chỉ nhận tệp {string.Join(", ", DocumentTypes)}.";
        else if (hasFile && length > MaxFileSize) errors["file"] = "Tệp tối đa 20 MB.";

        var view = await View(actor, code, ct);
        var lineIds = (request.LineIds ?? []).Distinct().ToList();
        if (lineIds.Any(id => view.Lines.All(l => l.VolumeLineId != id))) errors["lineIds"] = "Dòng dịch vụ đã chọn không thuộc bảng thanh toán.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 400, new { message = errors.Values.First(), fieldErrors = errors });
        if (view.Blocker is { } blocker) throw new BusinessException("REVISION_NOT_ALLOWED", 409, new { message = blocker, kind = view.BlockerKind });

        var name = hasFile ? Path.GetFileName(fileName!.Trim()) : null;
        var staged = hasFile ? await files.StageAsync(content!, name!, length, ct) : null;
        var keep = false;
        try
        {
            var record = await payments.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var created = await repository.RequestAsync(actor, record.Statement.StatementId, Requestable, code,
                new NewPaymentRevision(sourceKind, lineIds, description, reason, name, name is null ? null : ContentType(name), staged), ct);
            if (created is null)
                throw new BusinessException("STATE_CHANGED", 409, new
                {
                    message = "Bảng thanh toán vừa đổi trạng thái hoặc vừa có yêu cầu khác được gửi. Vui lòng tải lại và kiểm tra trạng thái mới nhất.",
                });
            keep = true;
        }
        finally { if (staged is not null && !keep) files.Discard(staged); }
        return await View(actor, code, ct);
    }

    public async Task<PaymentRevisionView> Withdraw(Actor actor, string code, Guid requestId, PaymentRevisionWithdraw request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string>();
        var reason = Text(request.Reason, "Nhập lý do rút yêu cầu.", errors, "reason");
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 400, new { message = errors["reason"], fieldErrors = errors });
        var record = await payments.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var pending = (await repository.RequestsAsync(record.Statement.StatementId, ct)).SingleOrDefault(r => r.Id == requestId)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (pending.RequestedById != actor.Id)
            throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người lập yêu cầu được rút yêu cầu này." });
        if (pending.Status != ChangeRequestStatus.Pending || !await repository.WithdrawAsync(actor, record.Statement.StatementId, requestId, code, reason, ct))
            throw new BusinessException("REQUEST_DECIDED", 409, new { message = Decided(pending.Status) });
        return await View(actor, code, ct);
    }

    public async Task<IReadOnlyList<PendingRevisionItem>> Pending(CancellationToken ct) =>
        (await repository.PendingAsync(ct)).Select(r => new PendingRevisionItem(r.RequestId, r.Code, r.ContractCode, r.CustomerName, r.BillingPeriod,
            r.Status.ToString(), r.TotalAmount, r.Source, r.Reason, r.RequestedBy, r.RequestedAt)).ToList();

    public async Task<PaymentRevisionView> Decide(Actor actor, string code, Guid requestId, PaymentRevisionDecision request, CancellationToken ct)
    {
        var errors = new Dictionary<string, string>();
        var comment = Text(request.Comment, request.Approve ? "Nhập ý kiến duyệt." : "Nhập lý do không duyệt.", errors, "comment");
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 400, new { message = errors["comment"], fieldErrors = errors });
        var record = await payments.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var target = (await repository.RequestsAsync(record.Statement.StatementId, ct)).SingleOrDefault(r => r.Id == requestId)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (target.Status != ChangeRequestStatus.Pending) throw new BusinessException("REQUEST_DECIDED", 409, new { message = Processed(target) });

        switch (await repository.DecideAsync(actor, record.Statement.StatementId, requestId, code, request.Approve, comment, request.ConfirmSigned, ct))
        {
            case RevisionDecisionOutcome.Decided:
                throw new BusinessException("REQUEST_DECIDED", 409, new { message = "Yêu cầu vừa được xử lý hoặc được rút. Vui lòng tải lại để xem kết quả." });
            case RevisionDecisionOutcome.SignedConfirm:
                throw new BusinessException("STATEMENT_SIGNED", 409, new
                {
                    message = "Bảng thanh toán vừa chuyển sang Ký hoàn tất. Nếu vẫn duyệt, nội dung đã ký được giữ nguyên và Kế toán lập bảng điều chỉnh.",
                });
            case RevisionDecisionOutcome.Closed:
                throw new BusinessException("REQUEST_CLOSED", 409, new
                {
                    message = "Bảng thanh toán đã Bị từ chối hoặc Đã hủy nên yêu cầu được đóng; bảng không thay đổi.",
                });
        }
        return await View(actor, code, ct);
    }

    public async Task<(string Name, Stream Content)> File(Actor actor, string code, Guid requestId, CancellationToken ct)
    {
        await readAccess.RequireReadable(actor, code, ct);
        var record = await payments.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var file = (await repository.RequestsAsync(record.Statement.StatementId, ct)).SingleOrDefault(r => r.Id == requestId)?.File
            ?? throw new BusinessException("NOT_FOUND", 404);
        return (file.Name, files.Open(file));
    }

    private static (string? Message, string? Kind) Blocker(PaymentStatus status, bool owner, bool revisionPending, bool cancellationPending,
        string? adjustment, bool canAdjust) =>
        status switch
        {
            PaymentStatus.Draft or PaymentStatus.Calculated or PaymentStatus.Reconciled or PaymentStatus.Revision when owner =>
                ("Bảng chưa trình duyệt hoặc đang Yêu cầu sửa nên không cần lập yêu cầu; hãy chỉnh sửa trực tiếp bảng thanh toán.", "Editable"),
            PaymentStatus.Draft or PaymentStatus.Calculated or PaymentStatus.Reconciled or PaymentStatus.Revision =>
                ("Bảng chưa trình duyệt hoặc đang Yêu cầu sửa nên không cần lập yêu cầu. Chỉ người lập bảng thanh toán được chỉnh sửa trực tiếp bảng này.",
                    "Closed"),
            PaymentStatus.Rejected or PaymentStatus.Cancelled =>
                ("Bảng thanh toán đã Bị từ chối hoặc Đã hủy nên không lập được yêu cầu chỉnh sửa. Nếu vẫn cần thu phí, hãy lập bảng thanh toán mới.", "Closed"),
            _ when revisionPending =>
                ("Bảng đang có yêu cầu chỉnh sửa chờ duyệt. Nội dung bổ sung được gửi sau khi yêu cầu hiện tại được xử lý hoặc được rút.", "Pending"),
            _ when cancellationPending =>
                ("Bảng đang có đề nghị hủy chờ duyệt. Nội dung chỉnh sửa được gửi sau khi đề nghị hủy được xử lý.", "Pending"),
            _ when canAdjust =>
                ("Yêu cầu chỉnh sửa đã được duyệt; nội dung đã ký giữ nguyên. Hãy lập bảng điều chỉnh từ dữ liệu nguồn hiện hành.", "Adjust"),
            _ when adjustment is not null =>
                ($"Bảng đã có bảng điều chỉnh {adjustment} đang xử lý; sai lệch bổ sung được xử lý trên bảng điều chỉnh đó.", "Adjustment"),
            _ => (null, null),
        };

    private static string Decided(ChangeRequestStatus status) => status switch
    {
        ChangeRequestStatus.Approved => "Giám đốc đã duyệt yêu cầu này nên không thể rút.",
        ChangeRequestStatus.Rejected => "Giám đốc đã không duyệt yêu cầu này nên không thể rút.",
        ChangeRequestStatus.Withdrawn => "Yêu cầu đã được rút trước đó.",
        _ => "Yêu cầu vừa được xử lý. Vui lòng tải lại để xem kết quả.",
    };

    private static string Processed(PaymentRevisionRow r) => r.Status == ChangeRequestStatus.Withdrawn
        ? "Yêu cầu đã được người lập rút nên không xử lý lại."
        : $"Yêu cầu đã được {r.DecidedBy} {(r.Status == ChangeRequestStatus.Approved ? "duyệt" : "không duyệt")} nên không xử lý lại.";

    private static PaymentRevisionItem Item(PaymentRevisionRow r, Actor actor) =>
        new(r.Id, r.Source, r.StatementStatus?.ToString(), r.LineIds, r.Description, r.Reason, r.Status.ToString(), r.RequestedBy, r.RequestedAt,
            r.DecidedBy, r.Comment, r.DecidedAt, r.WithdrawnReason, r.WithdrawnAt, r.File?.Name,
            r.Status == ChangeRequestStatus.Pending && r.RequestedById == actor.Id);

    private static string Text(string? value, string missing, Dictionary<string, string> errors, string field)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0) errors[field] = missing;
        else if (text.Length > 2000) errors[field] = "Nội dung tối đa 2000 ký tự.";
        return text;
    }

    private static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".eml" => "message/rfc822",
        ".doc" => "application/msword", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => "application/octet-stream"
    };
}
