using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractApprovalRepository(
    QtkdDbContext db, INotificationDeliveryRepository deliveries, IHttpContextAccessor? http = null) : IApprovalStore
{
    public async Task<ReviewDocument?> Read(Guid id, CancellationToken ct) =>
        (await LoadAsync(db, id, ct))?.Document;

    public async Task<IReadOnlyList<ReviewDocument>> Inbox(ReviewActor actor, string step, bool done, CancellationToken ct)
    {
        var ids = await (from round in db.Set<ApprovalRound>()
                         join task in db.Set<ApprovalStep>() on round.RoundId equals task.RoundId
                         where (round.RecordType == DocumentRecordType.Contract || round.RecordType == DocumentRecordType.PriceList)
                             && task.AssigneeId == actor.Id
                             && (done ? task.StepStatus == ApprovalStepStatus.Completed : round.Result == ApprovalResult.Running)
                         select round.ContractId ?? round.PriceListId!.Value).Distinct().ToListAsync(ct);
        return (await LoadManyAsync(db, ids, ct)).Select(d => d.Document).ToList();
    }

    public Task<T> Locked<T>(Guid id, Func<IApprovalTransaction, Task<T>> action, CancellationToken ct) =>
        InLockedContractAsync(db, id, async () =>
        {
            await db.Set<ApprovalRound>().Where(r => r.ContractId == id || r.PriceListId == id).OrderByDescending(r => r.RoundNo)
                .Select(r => r.RoundId).Take(1).ForUpdate().ToListAsync(ct);
            var stored = await LoadAsync(db, id, ct) ?? throw new ReviewFailure(409, "STEP_NOT_READY");
            return await action(new ApprovalTransaction(db, stored.Document, stored.OwnerId,
                http?.HttpContext?.Connection.RemoteIpAddress?.ToString()));
        }, ct);

    public async Task RetryNotifications(Guid id, CancellationToken ct)
    {
        while (await deliveries.PublishPendingAsync(100, id, ct) == 100) { }
    }

    internal static async Task<T> InLockedContractAsync<T>(QtkdDbContext db, Guid id, Func<Task<T>> action, CancellationToken ct)
    {
        // A caller that already started a transaction (e.g. rollback integration tests) retains ownership.
        await using var owned = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        if (!await LockContractAsync(db, id, ct)) throw new ReviewFailure(404, "NOT_FOUND");
        var result = await action();
        if (owned is not null) await owned.CommitAsync(ct);
        return result;
    }

    /// <summary>Locks the contract, or the price list when the id is one; false when neither exists.</summary>
    internal static async Task<bool> LockContractAsync(QtkdDbContext db, Guid id, CancellationToken ct) =>
        (await db.Contracts.Where(c => c.ContractId == id).Select(c => c.ContractId).ForUpdate().ToListAsync(ct)).Count != 0
        || await PriceReviewDocuments.LockAsync(db, id, ct);

    internal static async Task AssertActorAsync(QtkdDbContext db, ReviewActor actor, CancellationToken ct)
    {
        // Row locks (user, grant) protect the mutable identity/grant until the approval transaction commits.
        // The department is read in a scalar subquery so it is not locked.
        var rows = await (from u in db.UserAccounts
                          join p in db.Set<RolePermission>() on u.Role equals p.Role
                          where p.PermissionCode == actor.Permission && u.UserId == actor.Id
                              && u.Status == UserStatus.Active && !u.MustChangePassword
                          select new
                          {
                              u.Role,
                              Department = db.Set<Department>().Where(d => d.DepartmentId == u.DepartmentId).Select(d => d.Code).Single()
                          }).ForShare().ToListAsync(ct);
        var row = rows.SingleOrDefault();
        if (row is null || !IdentityCodes.RoleCodes.TryGetValue(row.Role, out var code) || code != actor.Role
            || row.Department != actor.Department)
            throw new ReviewFailure(403, "FORBIDDEN");
    }

    /// <summary>The active Board member of the role who may approve; the deployment has one Deputy and one General Director.</summary>
    internal static async Task<Guid?> BoardApproverAsync(QtkdDbContext db, UserRole role, bool mustSign, CancellationToken ct) =>
        await (from u in db.UserAccounts
               join d in db.Set<Department>() on u.DepartmentId equals d.DepartmentId
               where d.Code == "BGD" && u.Role == role && u.Status == UserStatus.Active && !u.MustChangePassword
                   && (!mustSign || u.CanSign)
                   && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve")
               orderby u.UserId
               select (Guid?)u.UserId).FirstOrDefaultAsync(ct);

    internal static async Task<AssignmentDocument?> LoadAsync(QtkdDbContext db, Guid id, CancellationToken ct) =>
        (await LoadManyAsync(db, [id], ct, requireWorkflow: true)).FirstOrDefault();

    /// <summary>
    /// Loads several contracts with their latest round in a fixed number of queries (not per contract), keeping the
    /// order of <paramref name="ids"/>. Contracts that do not exist are skipped.
    /// </summary>
    internal static async Task<IReadOnlyList<AssignmentDocument>> LoadManyAsync(QtkdDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct, bool requireWorkflow = false)
    {
        if (ids.Count == 0) return [];
        var wanted = ids.Distinct().ToArray();
        var byId = await LoadContractsAsync(db, wanted, ct, requireWorkflow);
        var priceIds = wanted.Where(id => !byId.ContainsKey(id)).ToArray();
        if (priceIds.Length > 0)
            foreach (var (id, document) in await PriceReviewDocuments.LoadAsync(db, priceIds, ct, requireWorkflow)) byId[id] = document;
        return wanted.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
    }

    internal sealed record StepRow(ApprovalStep Task, string? AssigneeName);

    /// <summary>Projects the stored steps of a round onto the review steps, in workflow order.</summary>
    internal static List<ReviewStep> StepsOf(IEnumerable<StepRow> rows, ApprovalRound round, string[] configured)
    {
        var steps = new List<ReviewStep>();
        foreach (var (task, assigneeName) in rows.Select(r => (r.Task, r.AssigneeName)))
        {
            if (task.StepOrder < 1 || task.StepOrder > configured.Length)
                throw new ReviewFailure(409, "WORKFLOW_SNAPSHOT_MISSING");
            var key = configured[task.StepOrder - 1] switch
            {
                "SalesManager" or "sales" => "sales",
                "LegalStaff" or "legal" => "legal",
                "BoardMember" or "BoardChair" or "board" => "board",
                _ => throw new ReviewFailure(409, "WORKFLOW_CONFIGURATION_INVALID")
            };
            var predecessorsApproved = steps.All(s => s.State == "done" && s.Decision == "approve" && s.ReviewedVersion == round.RecordVersion);
            var state = ApprovalStageState.Project(task.StepStatus.ToString(), task.AssigneeId.HasValue,
                predecessorsApproved, round.Result == ApprovalResult.Running);
            var decision = task.Decision switch
            {
                null => null, ApprovalDecision.Approve => "approve", ApprovalDecision.RequestRevision => "revision", _ => "reject"
            };
            steps.Add(new(task.StepId, key, task.StepOrder, task.AssigneeId, assigneeName, state,
                decision, task.StepStatus == ApprovalStepStatus.Completed ? round.RecordVersion : null,
                task.Comment, task.DecidedAt, key == "legal", task.AssignedAt));
        }
        return steps;
    }

    internal static string[]? StagesOf(JsonElement snapshot) =>
        snapshot.TryGetProperty("workflow", out var config) && config.ValueKind == JsonValueKind.Object
            && config.TryGetProperty("stages", out var stages) && stages.ValueKind == JsonValueKind.Array
            ? stages.EnumerateArray().Select(s => s.ValueKind == JsonValueKind.String ? s.GetString()! : s.GetProperty("key").GetString()!).ToArray()
            : null;

    private static async Task<Dictionary<Guid, AssignmentDocument>> LoadContractsAsync(QtkdDbContext db, Guid[] wanted, CancellationToken ct, bool requireWorkflow)
    {
        var sources = await (from contract in db.Contracts.AsNoTracking()
                             join customer in db.Set<Customer>().AsNoTracking() on contract.CustomerId equals customer.CustomerId
                             join owner in db.UserAccounts.AsNoTracking() on contract.OwnerId equals owner.UserId
                             join department in db.Set<Department>().AsNoTracking() on owner.DepartmentId equals department.DepartmentId
                             join candidateRound in db.Set<ApprovalRound>().AsNoTracking() on contract.ContractId equals candidateRound.ContractId
                             join user in db.UserAccounts.AsNoTracking() on candidateRound.SubmittedBy equals user.UserId into submitters
                             from submitter in submitters.DefaultIfEmpty()
                             where wanted.Contains(contract.ContractId)
                                 && candidateRound.RoundNo == db.Set<ApprovalRound>()
                                     .Where(r => r.ContractId == contract.ContractId).Max(r => r.RoundNo)
                             select new { Contract = contract, Round = candidateRound, customer.CustomerName, owner.FullName, department.Code,
                                 SubmittedByName = submitter == null ? null : submitter.FullName })
            .ToListAsync(ct);
        if (sources.Count == 0) return new();

        var roundIds = sources.Select(s => s.Round.RoundId).ToArray();
        var contractIds = sources.Select(s => s.Contract.ContractId).ToArray();
        var tasks = (await (from task in db.Set<ApprovalStep>().AsNoTracking()
                            join user in db.UserAccounts.AsNoTracking() on task.AssigneeId equals user.UserId into assignees
                            from assignee in assignees.DefaultIfEmpty()
                            where roundIds.Contains(task.RoundId)
                            orderby task.StepOrder
                            select new StepRow(task, assignee == null ? null : assignee.FullName)).ToListAsync(ct))
            .ToLookup(t => t.Task.RoundId);
        var attachments = (await db.Set<Attachment>().AsNoTracking()
                .Where(a => a.ContractId != null && contractIds.Contains(a.ContractId.Value))
                .Select(a => new { ContractId = a.ContractId!.Value, Item = new ReviewAttachment(a.FileName, a.FilePath, a.AttachmentId) }).ToListAsync(ct))
            .ToLookup(a => a.ContractId, a => a.Item);
        var notificationPending = (await db.Notifications.AsNoTracking()
                .Where(n => n.RecordType == RecordType.Contract && contractIds.Contains(n.RecordId)
                    && (n.SendStatus == SendStatus.Pending || n.SendStatus == SendStatus.Failed))
                .Select(n => n.RecordId).Distinct().ToListAsync(ct)).ToHashSet();
        var appendices = await LoadAppendicesAsync(db, sources.Select(s => s.Contract).ToArray(), ct);
        var serviceIds = contractIds.Concat(appendices.Parents.Keys).ToArray();
        var services = (await (from item in db.Set<ContractItem>().AsNoTracking()
                               join service in db.Services.AsNoTracking() on item.ServiceId equals service.ServiceId
                               where serviceIds.Contains(item.ContractId)
                               select new { item.ContractId, Item = new ReviewService(service.ServiceName, item.AreaNameSnapshot, service.Unit) }).ToListAsync(ct))
            .ToLookup(s => s.ContractId, s => s.Item);

        var byId = new Dictionary<Guid, AssignmentDocument>();
        foreach (var source in sources)
        {
            var id = source.Contract.ContractId;
            var round = source.Round;
            using var snapshot = JsonDocument.Parse(round.RecordSnapshot);
            var configured = StagesOf(snapshot.RootElement);
            if (configured is null)
            {
                if (requireWorkflow) throw new ReviewFailure(409, "WORKFLOW_SNAPSHOT_MISSING");
                continue;
            }
            var steps = StepsOf(tasks[round.RoundId], round, configured);

            var pending = string.Join(" ", new[]
            {
                round.Result == ApprovalResult.Running && steps.Any(s => s.State == "unassigned")
                    ? "Bước hiện tại đang chờ trưởng bộ phận phân công." : null,
                notificationPending.Contains(id) ? "Thông báo đang chờ gửi." : null
            }.Where(part => part is not null));
            var contractRecord = source.Contract;
            byId[id] = new(new ReviewDocument(id, contractRecord.Title, source.CustomerName, source.FullName, source.Code,
                contractRecord.ContractValue, Status(contractRecord.Status), contractRecord.Version, round.RoundId, round.RoundNo,
                round.RecordVersion, Result(round.Result), round.SubmittedAt, steps, contractRecord.Content,
                contractRecord.PaymentTerms, attachments[id].ToList(), pending.Length == 0 ? null : pending, contractRecord.ContractType,
                contractRecord.StartDate, contractRecord.EndDate, services[id].ToList(), contractRecord.ContractCode,
                source.SubmittedByName, contractRecord.UpdatedAt,
                contractRecord.DocumentType switch
                {
                    ContractDocumentType.Appendix => "appendix", ContractDocumentType.Contract => "contract", _ => "exit"
                },
                AppendixOf(contractRecord, appendices, services), PriceListsOf(snapshot.RootElement)), contractRecord.OwnerId);
        }
        return byId;
    }

    /// <summary>Price lists pinned in the round snapshot; rounds submitted before price lists joined the round have none.</summary>
    internal static IReadOnlyList<ReviewPriceList>? PriceListsOf(JsonElement snapshot) =>
        snapshot.TryGetProperty("priceLists", out var lists) && lists.ValueKind == JsonValueKind.Array
            ? lists.EnumerateArray().Select(p => new ReviewPriceList(p.GetProperty("code").GetString()!, p.GetProperty("version").GetInt32(),
                DateOnly.Parse(p.GetProperty("effectiveFrom").GetString()!), DateOnly.Parse(p.GetProperty("effectiveTo").GetString()!),
                p.GetProperty("lines").EnumerateArray().Select(l => new ReviewPriceLine(l.GetProperty("service").GetString()!,
                    l.GetProperty("area").GetString(), l.GetProperty("unit").GetString()!, l.GetProperty("unitPrice").GetDecimal(),
                    l.GetProperty("taxRate").GetDecimal())).ToList())).ToList()
            : null;

    private sealed record AppendixRow(Contract Contract, AppendixDetails Details);
    private sealed record AppendixData(IReadOnlyDictionary<Guid, AppendixDetails> Details, IReadOnlyDictionary<Guid, Contract> Parents,
        ILookup<Guid, AppendixRow> Siblings, IReadOnlyDictionary<string, string> ServiceNames, IReadOnlyDictionary<string, string> AreaNames);

    /// <summary>Batch-loads appendix details, parents, siblings and catalog names of changed services.</summary>
    private static async Task<AppendixData> LoadAppendicesAsync(QtkdDbContext db, IReadOnlyList<Contract> contracts, CancellationToken ct)
    {
        var ids = contracts.Where(c => c.DocumentType == ContractDocumentType.Appendix).Select(c => c.ContractId).ToArray();
        var parentIds = contracts.Where(c => c.DocumentType == ContractDocumentType.Appendix && c.ParentContractId != null)
            .Select(c => c.ParentContractId!.Value).Distinct().ToArray();
        if (ids.Length == 0) return new(new Dictionary<Guid, AppendixDetails>(), new Dictionary<Guid, Contract>(), Array.Empty<AppendixRow>().ToLookup(r => Guid.Empty),
            new Dictionary<string, string>(), new Dictionary<string, string>());
        var details = await db.Set<AppendixDetails>().AsNoTracking().Where(d => ids.Contains(d.ContractId)).ToDictionaryAsync(d => d.ContractId, ct);
        var parents = await db.Contracts.AsNoTracking()
            .Where(c => parentIds.Contains(c.ContractId) && c.DocumentType == ContractDocumentType.Contract).ToDictionaryAsync(c => c.ContractId, ct);
        var statuses = AppendixReviewRules.RelatedStatuses.ToArray();
        var siblings = (await (from c in db.Contracts.AsNoTracking()
                               join d in db.Set<AppendixDetails>().AsNoTracking() on c.ContractId equals d.ContractId
                               where c.ParentContractId != null && parentIds.Contains(c.ParentContractId.Value)
                                   && c.DocumentType == ContractDocumentType.Appendix && statuses.Contains(c.Status)
                               orderby d.EffectiveFrom, c.ContractCode
                               select new AppendixRow(c, d)).ToListAsync(ct))
            .ToLookup(r => r.Contract.ParentContractId!.Value);
        var changes = details.Values.SelectMany(d => Changes(d.ServiceChanges)).ToArray();
        var serviceCodes = changes.Select(c => c.ServiceCode).Distinct().ToArray();
        var areaCodes = changes.Where(c => c.AreaCode != null).Select(c => c.AreaCode!).Distinct().ToArray();
        var serviceNames = await db.Services.AsNoTracking().Where(s => serviceCodes.Contains(s.ServiceCode)).ToDictionaryAsync(s => s.ServiceCode, s => s.ServiceName, ct);
        var areaNames = await db.Areas.AsNoTracking().Where(a => areaCodes.Contains(a.AreaCode)).ToDictionaryAsync(a => a.AreaCode, a => a.AreaName, ct);
        return new(details, parents, siblings, serviceNames, areaNames);
    }

    private static ReviewAppendix? AppendixOf(Contract appendix, AppendixData data, ILookup<Guid, ReviewService> services)
    {
        if (appendix.DocumentType != ContractDocumentType.Appendix || appendix.ParentContractId is not Guid parentId
            || !data.Details.TryGetValue(appendix.ContractId, out var detail) || !data.Parents.TryGetValue(parentId, out var parent))
            return null;
        // contract.end_date holds the resolved applicable-until date.
        var related = data.Siblings[parentId].Where(r => r.Contract.ContractId != appendix.ContractId)
            .Select(r => new ReviewRelatedAppendix(r.Contract.ContractCode, r.Contract.Title, ContractRules.ToClientStatus(r.Contract.Status.ToString()),
                Types(r.Details.AdjustmentTypes), r.Details.EffectiveFrom, r.Contract.EndDate,
                AppendixReviewRules.Overlaps(detail.EffectiveFrom, appendix.EndDate, r.Details.EffectiveFrom, r.Contract.EndDate)))
            .ToList();
        var changes = Changes(detail.ServiceChanges).Select(c => new ReviewServiceChange(c.Operation,
            data.ServiceNames.GetValueOrDefault(c.ServiceCode, c.ServiceCode),
            c.AreaCode is null ? null : data.AreaNames.GetValueOrDefault(c.AreaCode, c.AreaCode))).ToList();
        return new(new ReviewParent(parent.ContractId, parent.ContractCode, parent.Title, ContractRules.ToClientStatus(parent.Status.ToString()),
                parent.StartDate, parent.EndDate, parent.ContractValue, parent.Content, services[parent.ContractId].ToList()),
            Types(detail.AdjustmentTypes), detail.EffectiveFrom, detail.ApplicableUntil, detail.OriginalEndDate, detail.NewContractEndDate,
            changes, detail.TermsBefore, detail.TermsAfter, detail.OtherName, detail.OtherBefore, detail.OtherAfter,
            detail.Reason, related);
    }

    private static IReadOnlyList<string> Types(string json) => JsonSerializer.Deserialize<string[]>(json) ?? [];
    private static ServiceAdjustment[] Changes(string json) => JsonSerializer.Deserialize<ServiceAdjustment[]>(json, JsonSerializerOptions.Web) ?? [];

    private static string Status(ContractStatus value) => value switch
    {
        ContractStatus.Submitted => "submitted", ContractStatus.UnderReview => "under-review",
        ContractStatus.RevisionRequested => "revision-requested", ContractStatus.Approved => "approved",
        ContractStatus.Signing => "signing", ContractStatus.Signed => "signed",
        ContractStatus.Active => "active", ContractStatus.Expired => "expired",
        ContractStatus.Rejected => "rejected", ContractStatus.Cancelled => "cancelled", ContractStatus.Terminated => "terminated", _ => "draft"
    };

    internal static string Result(ApprovalResult value) => value switch
    {
        ApprovalResult.Running => "in-progress", ApprovalResult.Completed => "completed",
        ApprovalResult.RevisionRequested => "revision", ApprovalResult.Rejected => "rejected", _ => "withdrawn"
    };

    private sealed class ApprovalTransaction(QtkdDbContext db, ReviewDocument document, Guid ownerId, string? ip) : IApprovalTransaction
    {
        public ReviewDocument Document => document;
        public Guid OwnerId => ownerId;

        public async Task<IReadOnlyList<Guid>> AssignmentManagers(string step, CancellationToken ct)
        {
            var department = step == "legal" ? "PC" : "BGD";
            var role = step == "legal" ? UserRole.LegalManager : UserRole.BoardChair;
            return await (from d in db.Set<Department>()
                          join u in db.UserAccounts on d.ManagerId equals u.UserId
                          join permission in db.Set<RolePermission>() on u.Role equals permission.Role
                          where d.Code == department && u.Role == role && u.Status == UserStatus.Active
                              && !u.MustChangePassword && permission.PermissionCode == "approvals.assign"
                          select u.UserId).Distinct().ToListAsync(ct);
        }

        public Task AssertActor(ReviewActor actor, CancellationToken ct) => AssertActorAsync(db, actor, ct);

        public Task<Guid?> BoardApprover(UserRole role, bool mustSign, CancellationToken ct) => BoardApproverAsync(db, role, mustSign, ct);

        public async Task<ApprovalReceipt?> Receipt(Guid actorId, string key, CancellationToken ct)
        {
            // Receipt keys live inside the existing jsonb audit payload.
            var match = JsonSerializer.Serialize(new { key });
            var value = await db.AuditLogs.AsNoTracking()
                .Where(a => a.EntityType == "ContractApproval" && a.EntityId == Document.Id && a.ActorId == actorId
                    && EF.Functions.JsonContains(a.ValueAfter!, match))
                .OrderByDescending(a => a.ActedAt).Select(a => a.ValueAfter).FirstOrDefaultAsync(ct);
            if (value is null) return null;
            using var json = JsonDocument.Parse(value);
            return new(json.RootElement.GetProperty("fingerprint").GetString()!,
                json.RootElement.GetProperty("outcome").Deserialize<ReviewOutcome>()!);
        }

        public async Task Save(ReviewCommand command, ReviewDocument next, string fingerprint, IReadOnlyList<ApprovalMessage> messages, CancellationToken ct)
        {
            if (command.Action == "accept" && command.Expected.Step == "sales")
            {
                var withdrawalOwners = await db.Set<ChangeRequest>().Where(r => r.ContractId == next.Id && r.RequestType == ChangeRequestType.Withdrawal && r.Status == ChangeRequestStatus.Pending)
                    .Select(r => r.RequestedBy).Distinct().ToListAsync(ct);
                await db.Set<ChangeRequest>().Where(r => r.ContractId == next.Id && r.RequestType == ChangeRequestType.Withdrawal && r.Status == ChangeRequestStatus.Pending)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ChangeRequestStatus.Rejected).SetProperty(r => r.ApprovedBy, command.Actor.Id)
                        .SetProperty(r => r.DecidedAt, DateTime.UtcNow).SetProperty(r => r.ApproverComment, "Không thể rút vì quá trình rà soát đã bắt đầu."), ct);
                foreach (var owner in withdrawalOwners) db.Notifications.Add(new Notification { RecipientId = owner, RecordType = RecordType.Contract, RecordId = next.Id,
                    Content = $"Yêu cầu rút {next.Code} không còn hợp lệ vì Trưởng phòng đã bắt đầu rà soát." });
            }
            // Apply steps in workflow order so PostgreSQL's history guard sees the completed predecessor.
            foreach (var step in next.Steps.OrderBy(s => s.Order))
            {
                if (step == Document.Steps.Single(s => s.Id == step.Id)) continue;
                var status = step.State switch
                {
                    "done" => ApprovalStepStatus.Completed, "reviewing" => ApprovalStepStatus.Reviewing,
                    "pending-accept" => ApprovalStepStatus.Pending, "stopped" => ApprovalStepStatus.Skipped,
                    _ => ApprovalStepStatus.NotStarted
                };
                ApprovalDecision? decision = step.Decision switch
                {
                    "approve" => ApprovalDecision.Approve, "revision" => ApprovalDecision.RequestRevision,
                    "reject" => ApprovalDecision.Reject, _ => null
                };
                Guid? decidedBy = step.State == "done" ? command.Actor.Id : null;
                var conclusion = step.Key == "legal" ? step.Comment : null;
                var assigned = status is ApprovalStepStatus.Pending or ApprovalStepStatus.Reviewing;
                var accepted = status == ApprovalStepStatus.Reviewing;
                // The history guard only lets an assignee be set on the move to Pending, so a Board step opened directly passes through it.
                if (accepted && step.AssigneeId is not null && Document.Steps.Single(s => s.Id == step.Id).AssigneeId is null)
                    await db.Set<ApprovalStep>().Where(s => s.StepId == step.Id)
                        .ExecuteUpdateAsync(u => u.SetProperty(s => s.StepStatus, ApprovalStepStatus.Pending)
                            .SetProperty(s => s.AssigneeId, step.AssigneeId).SetProperty(s => s.AssignedAt, DateTime.UtcNow), ct);
                await db.Set<ApprovalStep>().Where(s => s.StepId == step.Id)
                    .ExecuteUpdateAsync(u => u.SetProperty(s => s.StepStatus, status).SetProperty(s => s.AssigneeId, step.AssigneeId)
                        .SetProperty(s => s.Decision, decision).SetProperty(s => s.Comment, step.Comment)
                        .SetProperty(s => s.LegalConclusion, conclusion).SetProperty(s => s.DecidedBy, decidedBy)
                        .SetProperty(s => s.DecidedAt, step.DecidedAt)
                        .SetProperty(s => s.AssignedAt, s => assigned ? s.AssignedAt ?? DateTime.UtcNow : s.AssignedAt)
                        .SetProperty(s => s.AcceptedAt, s => accepted ? s.AcceptedAt ?? DateTime.UtcNow : s.AcceptedAt), ct);
            }

            if (next.RoundResult != Document.RoundResult)
            {
                var result = next.RoundResult switch
                {
                    "completed" => ApprovalResult.Completed, "revision" => ApprovalResult.RevisionRequested,
                    "rejected" => ApprovalResult.Rejected, _ => ApprovalResult.Running
                };
                await db.Set<ApprovalRound>().Where(r => r.RoundId == next.RoundId)
                    .ExecuteUpdateAsync(u => u.SetProperty(r => r.Result, result).SetProperty(r => r.EndedAt, _ => (DateTime?)DateTime.UtcNow), ct);
            }

            var isPrice = next.DocumentType == "price";
            if (isPrice) await PriceReviewDocuments.FollowAsync(db, next, DateTime.UtcNow, ct);
            else
            {
                var sourceStatus = next.Status switch
                {
                    "approved" => ContractStatus.Approved, "revision-requested" => ContractStatus.RevisionRequested,
                    "rejected" => ContractStatus.Rejected, _ => ContractStatus.UnderReview
                };
                if (await db.Contracts.Where(c => c.ContractId == next.Id && c.Version == next.Version)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.Status, sourceStatus), ct) != 1)
                    throw new ReviewFailure(409, "VERSION_MISMATCH");
                if (next.DocumentType is "contract" or "appendix")
                    await ContractPriceBundle.FollowAsync(db, next.Id, sourceStatus, DateTime.UtcNow, ct);
            }

            db.Notifications.AddRange(messages.Select(m => new Notification
            {
                RecipientId = m.RecipientId, RecordType = isPrice ? RecordType.PriceList : RecordType.Contract, RecordId = next.Id,
                Content = m.Content, SendStatus = SendStatus.Pending
            }));
            var action = command.Action switch
            {
                "accept" => "REVIEW_ACCEPTED", "handoff" => "REVIEW_HANDED_OFF",
                "approve" when command.Expected.Step == "legal" => "REVIEW_APPROVED_AND_FORWARDED",
                "approve" => "REVIEW_APPROVED", "revision" => "REVIEW_REVISION_REQUESTED",
                "reject" => "REVIEW_REJECTED", var other => other
            };
            db.Add(new AuditLog
            {
                EntityType = "ContractApproval", EntityId = next.Id, Action = action, ActorId = command.Actor.Id,
                StatusBefore = Document.Status, StatusAfter = next.Status, Note = command.Comment, IpAddress = ip,
                ValueAfter = JsonSerializer.Serialize(new
                {
                    key = command.IdempotencyKey, fingerprint, outcome = new ReviewOutcome(next, next.PendingTask),
                    roundId = next.RoundId, stepId = command.Expected.StepId, version = next.SubmittedVersion
                })
            });
            await db.SaveChangesAsync(ct);
        }
    }
}
