using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>Submits and withdraws price lists and owns the price rules; the shared approval engine runs the review itself.</summary>
public sealed class PriceApprovalService(IPriceApprovalRepository repository, IPriceListRepository prices,
    IContractRepository receipts, IAppendixEffectivity effectivity, TimeProvider clock, IContractFileStorage files)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static string Text(string? value) => ContractValidator.Reason(value);
    private static ApprovalRound Running(PriceApprovalData d, Guid id) =>
        d.Rounds.SingleOrDefault(r => r.RoundId == id && r.Result == ApprovalResult.Running)
        ?? throw new BusinessException("STEP_DONE");
    private static ApprovalStep[] Steps(PriceApprovalData d, Guid round) => d.Steps.Where(s => s.RoundId == round).OrderBy(s => s.StepOrder).ToArray();
    private static void Version(PriceApprovalData d, int version) => ContractRules.RequireVersion(d.List.Version, version);
    private static void Owner(Actor actor, PriceApprovalData d) => ContractRules.RequireOwner(actor, d.List.OwnerId);

    /// <summary>Danh sách bảng giá đang chờ chính tài khoản này xử lý (dashboard "Việc cần làm").</summary>
    public Task<IReadOnlyList<PriceTask>> Tasks(Actor actor, CancellationToken ct) => repository.TasksAsync(actor, ct);

    public Task<object> Progress(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, d => View(actor, d, ct), ct);

    public async Task<PriceSubmitPreview> SubmitPreview(Actor actor, string code, int version, CancellationToken ct)
    {
        var data = await repository.ReadAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var (assignee, confirmation) = await CheckSubmit(actor, data, version, ct);
        var names = await repository.NamesAsync([assignee], ct);
        if (!names.TryGetValue(assignee, out var name)) throw new BusinessException("NO_APPROVER");
        return new(data.List.Version, NextRoundNo(data), new(assignee, name),
            new(confirmation.Id, confirmation.DocumentName, confirmation.RecordedAt));
    }

    public async Task<(FileMetadata File, Stream Content)> BasisFile(Actor actor, string code, Guid roundId, Guid attachmentId, CancellationToken ct)
    {
        var d = await repository.ReadAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var round = d.Rounds.SingleOrDefault(r => r.RoundId == roundId) ?? throw new BusinessException("NOT_FOUND", 404);
        var basis = JsonNode.Parse(round.RecordSnapshot)?["basis"]?["appendix"];
        var allowed = basis?["attachments"]?.AsArray().Any(a => a?["id"]?.GetValue<Guid>() == attachmentId) == true;
        var attachment = allowed ? await repository.BasisFileAsync(attachmentId, ct) : null;
        if (attachment == null) throw new BusinessException("NOT_FOUND", 404);
        var metadata = new FileMetadata(attachment.AttachmentId, attachment.FileName, attachment.FileSize, attachment.ContentType, attachment.FilePath);
        return (metadata, files.Open(metadata));
    }

    private async Task<JsonObject> Write(Actor actor, string code, string operation, string key, object payload,
        Func<PriceApprovalData, Task> action, CancellationToken ct)
    {
        // Revalidate scope even when an Idempotency-Key returns a stored receipt.
        if (await repository.ReadAsync(actor, code, ct) == null) throw new BusinessException("NOT_FOUND", 404);
        return await receipts.IdempotentAsync(actor, $"prices:{code}:{operation}", ContractService.Key(key), payload,
            () => repository.LockedAsync(actor, code, async d =>
            {
                await action(d);
                await repository.SaveAsync(ct);
                return new JsonObject { ["progress"] = JsonSerializer.SerializeToNode(await View(actor, d, ct), Json), ["replayed"] = false };
            }, ct), ct);
    }

    public Task<JsonObject> Submit(Actor actor, string code, PriceSubmitRequest request, string key, CancellationToken ct) =>
        Write(actor, code, "submit", key, request, async d =>
        {
            var (sales, agreed) = await CheckSubmit(actor, d, request.BaseVersion, ct);
            var roundNo = NextRoundNo(d);
            if (request.Expected is { } expected && expected != new PriceSubmitExpectation(roundNo, sales, agreed.Id))
                throw new BusinessException("SUBMISSION_PREVIEW_CHANGED", 409);
            var before = d.List.Status.ToString();
            // Existing DB requires Rejected -> Draft -> Submitted. Both transitions stay in this transaction.
            if (d.List.Status == PriceListStatus.Rejected) { d.List.Status = PriceListStatus.Draft; await repository.SaveAsync(ct); }
            d.List.Status = PriceListStatus.Submitted;
            var view = await prices.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var round = new ApprovalRound
            {
                RoundId = Guid.NewGuid(), RecordType = DocumentRecordType.PriceList, PriceListId = d.List.PriceListId,
                RecordVersion = d.List.Version, RoundNo = roundNo,
                SubmittedBy = actor.Id, SubmittedAt = Now, Result = ApprovalResult.Running,
                RecordSnapshot = JsonSerializer.Serialize(new { priceList = view, confirmation = new { agreed.Id, agreed.Version, agreed.DocumentName, agreed.RecordedAt, agreed.By },
                    basis = await repository.BasisAsync(d, ct), workflow = new { version = 1, stages = BoardApprovalPolicy.ReviewStages(d.Contract.ContractValue) },
                    priceLists = new[] { new { code = view.Code, version = view.Version, effectiveFrom = view.EffectiveFrom, effectiveTo = view.EffectiveTo,
                        lines = view.Lines.Select(l => new { service = l.ServiceName, area = l.AreaName, unit = l.Unit, unitPrice = l.UnitPrice, taxRate = l.TaxRate }) } } }, Json)
            };
            ApprovalStep[] steps =
            [
                new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = 1, StepName = "Rà soát kinh doanh", AssigneeId = sales, AssignedAt = Now, StepStatus = ApprovalStepStatus.Pending },
                new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = 2, StepName = "Rà soát pháp lý", StepStatus = ApprovalStepStatus.NotStarted },
                .. BoardApprovalPolicy.ResolveStages(d.Contract.ContractValue).Select((_, i) => new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round.RoundId,
                    StepOrder = 3 + i, StepName = "Phê duyệt", StepStatus = ApprovalStepStatus.NotStarted })
            ];
            repository.AddRound(round, steps);
            // Make the newly created round visible to the response assembled below.
            d.Rounds.Add(round); d.Steps.AddRange(steps);
            repository.Notify(sales, d.List.PriceListId, $"Bảng giá {code} chờ phê duyệt.");
            repository.Audit(actor, d.List, "PRICE_SUBMITTED", before, new { roundId = round.RoundId, round.RecordVersion }, null);
        }, ct);

    private static int NextRoundNo(PriceApprovalData data) => data.Rounds.Select(r => r.RoundNo).DefaultIfEmpty().Max() + 1;

    private async Task<(Guid Assignee, PriceListResponse Confirmation)> CheckSubmit(Actor actor, PriceApprovalData data, int version, CancellationToken ct)
    {
        Owner(actor, data);
        Version(data, version);
        if (!await repository.CanSubmitAsync(actor, ct)) throw new BusinessException("FORBIDDEN", 403);
        if (data.List.Status is not (PriceListStatus.Draft or PriceListStatus.RevisionRequested or PriceListStatus.Rejected))
            throw new BusinessException("PRICE_LIST_STATUS");
        if (data.Rounds.Any(r => r.Result == ApprovalResult.Running)) throw new BusinessException("ALREADY_SUBMITTED");
        await Validate(data, ct);
        var activity = await prices.ActivityAsync([data.List.PriceListId], ct);
        if (PriceConfirmation.Compute(data.List.Version, activity.Sends, activity.Responses) != ConfirmationState.Agreed)
            throw new BusinessException("CUSTOMER_CONFIRMATION_REQUIRED");
        var confirmation = activity.Responses.Where(r => r.Version == data.List.Version && r.Result == CustomerResult.Agreed)
            .OrderByDescending(r => r.RecordedAt).First();
        var assignee = await repository.SalesManagerAsync(data.Contract.OwningDepartmentId, data.List.OwnerId, ct)
            ?? throw new BusinessException("NO_APPROVER");
        return (assignee, confirmation);
    }

    /// <summary>The price rules a reviewer's approval must still satisfy; used by the shared approval engine.</summary>
    public async Task CheckForApproval(Guid priceListId, CancellationToken ct) =>
        await Validate(await repository.DataAsync(priceListId, ct) ?? throw new BusinessException("NOT_FOUND", 404), ct);

    private async Task Validate(PriceApprovalData d, CancellationToken ct)
    {
        if (d.Customer.Status != ActiveStatus.Active) throw new BusinessException("CUSTOMER_SUSPENDED");
        if (d.Contract.Status is not (ContractStatus.Approved or ContractStatus.Signed or ContractStatus.Active)) throw new BusinessException("CONTRACT_STATUS");
        var end = await effectivity.EffectiveEndAsync(d.Contract.ContractId, ContractCalendar.Today(clock), ct);
        _ = await repository.BasisAsync(d, ct);
        if (d.List.EffectiveFrom > d.List.EffectiveTo || d.List.EffectiveFrom < d.Contract.StartDate || d.List.EffectiveTo > end)
            throw new BusinessException("PRICE_DATES_INVALID");
        var items = await prices.ContractItemsAsync(d.Contract.ContractId, ct);
        if (d.Lines.Count == 0 || d.Lines.Any(l => l.UnitPrice <= 0 || l.TaxRate is < 0 or > 100 || string.IsNullOrWhiteSpace(l.Unit) ||
            !items.Any(i => i.ItemId == l.ContractItemId && i.ServiceId == l.ServiceId && (l.AreaId == null || i.AreaId == l.AreaId && i.AreaActive))))
            throw new BusinessException("PRICE_LINES_INVALID");
        if (d.List.ParentPriceListId is Guid parent && await repository.HasBilledFromAsync(parent, d.List.EffectiveFrom, ct)) throw new BusinessException("PRICE_VERSION_DATE_INVALID");
        var conflicts = await repository.ConflictingAsync(d, ct);
        if (conflicts.Count > 0) throw new BusinessException("PRICE_OVERLAP", 409, new { conflicts });
    }

    public Task<JsonObject> Withdraw(Actor actor, string code, PriceWithdrawRequest request, string key, CancellationToken ct) =>
        Write(actor, code, "withdraw", key, request, async d =>
        {
            Version(d, request.BaseVersion); var round = Running(d, request.RoundId); var steps = Steps(d, round.RoundId);
            if (round.RecordVersion != d.List.Version) throw new BusinessException("VERSION_MISMATCH");
            if (round.SubmittedBy != actor.Id || !actor.IsSalesStaff) throw new BusinessException("NOT_OWNER", 403);
            if (!await repository.CanSubmitAsync(actor, ct)) throw new BusinessException("FORBIDDEN", 403);
            var reason = Text(request.Reason);
            if (d.List.Status != PriceListStatus.Submitted || steps.Length == 0 || steps[0].Decision != null || steps[0].AcceptedAt != null)
                throw new BusinessException("WITHDRAWAL_TOO_LATE");
            foreach (var s in steps) s.StepStatus = ApprovalStepStatus.Skipped;
            await repository.SaveAsync(ct); // DB history guard only allows changing steps of a running round.
            round.Result = ApprovalResult.Withdrawn; round.EndedAt = Now; round.EndReason = "RequesterWithdrawal";
            var before = d.List.Status.ToString(); d.List.Status = PriceListStatus.Draft;
            foreach (var id in steps.Where(s => s.AssigneeId != null).Select(s => s.AssigneeId!.Value).Distinct())
                repository.Notify(id, d.List.PriceListId, $"Bảng giá {code} đã được người trình rút lại: {reason}");
            repository.Audit(actor, d.List, "PRICE_WITHDRAWN", before, new { roundId = round.RoundId }, reason);
        }, ct);

    private async Task<object> View(Actor actor, PriceApprovalData d, CancellationToken ct)
    {
        var names = await repository.NamesAsync(d.Rounds.Select(r => r.SubmittedBy).Concat(d.Steps.SelectMany(s => new[] { s.AssigneeId, s.AssignedBy }).OfType<Guid>()), ct);
        string? Name(Guid? id) => id is Guid value ? names.GetValueOrDefault(value) : null;
        var current = d.Rounds.LastOrDefault(r => r.Result == ApprovalResult.Running);
        var steps = current == null ? [] : Steps(d, current.RoundId);
        var first = steps.FirstOrDefault(s => s.Decision == null && s.StepStatus != ApprovalStepStatus.Skipped);
        return new
        {
            code = d.List.PriceListCode, status = d.List.Status.ToString(), version = d.List.Version, asOf = Now,
            canSubmit = actor.IsSalesStaff && actor.Id == d.List.OwnerId && d.List.Status is PriceListStatus.Draft or PriceListStatus.RevisionRequested or PriceListStatus.Rejected
                && d.Contract.Status is ContractStatus.Approved or ContractStatus.Signed or ContractStatus.Active,
            canWithdraw = current?.SubmittedBy == actor.Id && d.List.Status == PriceListStatus.Submitted && first?.StepOrder == 1 && first.AcceptedAt == null,
            rounds = d.Rounds.OrderByDescending(r => r.RoundNo).Select(r => new
            {
                id = r.RoundId, no = r.RoundNo, version = r.RecordVersion, result = r.Result.ToString(), r.SubmittedBy, submittedByName = Name(r.SubmittedBy), r.SubmittedAt, r.EndedAt, r.EndReason,
                snapshot = JsonNode.Parse(r.RecordSnapshot),
                steps = Steps(d, r.RoundId).Select(s => new { id = s.StepId, order = s.StepOrder, name = s.StepName, s.AssigneeId, assigneeName = Name(s.AssigneeId), assignedByName = Name(s.AssignedBy), s.AssignedAt,
                    status = s.StepStatus.ToString(), decision = s.Decision?.ToString(), s.Comment, s.DecidedAt })
            })
        };
    }
}
