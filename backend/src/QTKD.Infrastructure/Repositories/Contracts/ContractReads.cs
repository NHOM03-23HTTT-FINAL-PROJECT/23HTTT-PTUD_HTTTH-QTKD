using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Reads of a contract within the actor's scope, with its approval rounds, log and cancellation requests.</summary>
public partial class ContractRepository
{
    public Task<ContractRecord?> FindAsync(Actor actor, string code, CancellationToken ct) =>
        FindDocumentAsync(actor, code, ContractDocumentType.Contract, ct);

    public async Task<ContractRecord?> FindLifecycleAsync(Actor actor, string code, CancellationToken ct)
    {
        var type = await db.Contracts.Where(c => c.ContractCode == code).Select(c => (ContractDocumentType?)c.DocumentType).SingleOrDefaultAsync(ct);
        return type == null ? null : await FindDocumentAsync(actor, code, type.Value, ct);
    }

    public async Task<ContractRecord?> LockLifecycleAsync(Actor actor, string code, CancellationToken ct)
    {
        await db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, true, ct);
        var current = await FindLifecycleAsync(actor, code, ct);
        if (current == null) return null;
        var parent = await db.Contracts.Where(c => c.ContractId == current.Id).Select(c => c.ParentContractId).SingleAsync(ct);
        if (parent != null) await db.Contracts.Where(c => c.ContractId == parent).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        await db.Contracts.Where(c => c.ContractId == current.Id).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        return await FindLifecycleAsync(actor, code, ct);
    }

    private async Task<ContractRecord?> FindDocumentAsync(Actor actor, string code, ContractDocumentType type, CancellationToken ct)
    {
        var row = await (
            from k in Scoped(actor, type).Where(k => k.ContractCode == code)
            from cu in db.Set<Customer>().AsNoTracking().Where(cu => cu.CustomerId == k.CustomerId)
            from o in Users.Where(o => o.UserId == k.OwnerId)
            select new { Contract = k, cu.CustomerCode, cu.CustomerName, OwnerName = o.FullName })
            .FirstOrDefaultAsync(ct);
        if (row is null)
        {
            return null;
        }

        var c = row.Contract;
        var id = c.ContractId;

        var items = await (
            from ci in Items.Where(ci => ci.ContractId == id)
            from s in Services.Where(s => s.ServiceId == ci.ServiceId)
            from a in Areas.Where(a => a.AreaId == ci.AreaId).DefaultIfEmpty()
            orderby ci.ItemId
            select new ContractItemRecord(ci.ItemId, s.ServiceCode, s.ServiceName, s.Unit, s.RequiresArea,
                a == null ? null : a.AreaCode, a == null ? null : (bool?)(a.Status == AreaStatus.Active), a == null ? null : a.AreaName))
            .ToListAsync(ct);
        items = await WithSuspensionTimes(items, ct);

        var attachments = await db.Set<Attachment>().AsNoTracking()
            .Where(f => f.ContractId == id)
            .OrderBy(f => f.UploadedAt)
            .Select(f => new ContractAttachmentRecord(f.AttachmentId, f.FileName, f.FileSize))
            .ToListAsync(ct);

        var cancellation = c.CancelledAt is DateTime cancelledAt
            ? new ContractCancellationRecord(
                await Users.Where(u => u.UserId == c.CancelledBy).Select(u => u.FullName).FirstOrDefaultAsync(ct),
                cancelledAt,
                c.CancellationReason)
            : null;

        var lastDecision = c.Status is ContractStatus.RevisionRequested or ContractStatus.Rejected
            ? await (
                from r in Rounds.Where(r => r.ContractId == id)
                from s in Steps.Where(s => s.RoundId == r.RoundId &&
                    (s.Decision == ApprovalDecision.RequestRevision || s.Decision == ApprovalDecision.Reject))
                from u in Users.Where(u => u.UserId == s.DecidedBy)
                orderby s.DecidedAt descending
                select new ApprovalDecisionRecord(s.StepName, u.FullName, s.DecidedAt, s.Comment))
                .FirstOrDefaultAsync(ct)
            : null;

        var history = await (
            from a in db.Set<AuditLog>().AsNoTracking().Where(a => a.EntityType == "Contract" && a.EntityId == id)
            from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
            orderby a.ActedAt
            select new ContractHistoryRecord(a.ActedAt, a.Action, u == null ? null : u.FullName, a.ValueAfter, a.Note, a.StatusBefore, a.StatusAfter))
            .ToListAsync(ct);

        return new ContractRecord(
            id, c.ContractCode, c.Title, c.ContractType, c.SourceMode, c.TemplateCode,
            c.StartDate, c.EndDate, c.ContractValue, c.PaymentTerms, c.Content, c.Status.ToString(),
            c.OwnerId, row.OwnerName, c.OwningDepartmentId, row.CustomerCode, row.CustomerName, c.CustomerSnapshot,
            c.Version, c.CreatedAt, c.UpdatedAt,
            items, attachments, await RoundsOf(id, ct), await CancellationRequestsOf(id, ct), cancellation, lastDecision, history);
    }

    /// <summary>
    /// SYS-CTR-14 step 9: for items whose area is suspended, the start of the suspension now in effect. A suspended
    /// branch is audited on the area the manager suspended, so the latest suspension of the area or any suspended
    /// ancestor counts.
    /// </summary>
    private async Task<List<ContractItemRecord>> WithSuspensionTimes(List<ContractItemRecord> items, CancellationToken ct)
    {
        if (!items.Any(i => i.AreaActive == false)) return items;

        var areas = await Areas.Select(a => new { a.AreaId, a.AreaCode, a.ParentAreaId, a.Status }).ToListAsync(ct);
        var byCode = areas.ToDictionary(a => a.AreaCode, StringComparer.OrdinalIgnoreCase);
        var byId = areas.ToDictionary(a => a.AreaId);
        IEnumerable<Guid> SuspendedChain(string code)
        {
            var seen = new HashSet<Guid>();
            for (var a = byCode.GetValueOrDefault(code); a is not null && a.Status != AreaStatus.Active && seen.Add(a.AreaId);
                 a = a.ParentAreaId is { } p ? byId.GetValueOrDefault(p) : null)
                yield return a.AreaId;
        }

        var chains = items.Where(i => i.AreaActive == false && i.AreaCode is not null)
            .Select(i => i.AreaCode!).Distinct()
            .ToDictionary(code => code, code => SuspendedChain(code).ToList(), StringComparer.OrdinalIgnoreCase);
        var ids = chains.Values.SelectMany(c => c).Distinct().ToList();
        var suspendedAt = await db.Set<AuditLog>().AsNoTracking()
            .Where(l => l.EntityType == "Area" && l.EntityId != null && ids.Contains(l.EntityId.Value)
                && (l.Action == "AREA_STATUS_CHANGED" || l.Action == "CHANGE_STATUS") && l.StatusAfter == "Suspended")
            .GroupBy(l => l.EntityId!.Value)
            .Select(g => new { AreaId = g.Key, At = g.Max(l => l.ActedAt) })
            .ToDictionaryAsync(x => x.AreaId, x => x.At, ct);

        return items.Select(i => i.AreaActive == false && i.AreaCode is not null
                ? i with { AreaSuspendedAt = chains[i.AreaCode].Where(suspendedAt.ContainsKey).Select(id => (DateTime?)suspendedAt[id]).Max() }
                : i)
            .ToList();
    }

    // All scope checks happen before any other filter. A role alone never grants board/legal access.
    private IQueryable<Contract> Scoped(Actor actor, ContractDocumentType type = ContractDocumentType.Contract)
    {
        var contracts = db.Contracts.AsNoTracking().Where(c => c.DocumentType == type);
        var me = actor.Id;
        return actor.Role switch
        {
            "SalesStaff" => contracts.Where(c => c.OwnerId == me),
            "SalesManager" when actor.ManagedDepartmentId is Guid department => contracts.Where(c => c.OwningDepartmentId == department),
            "LegalStaff" or "LegalManager" or "BoardMember" or "BoardChair" => contracts.Where(c =>
                db.Set<ApprovalRound>().Any(r => r.ContractId == c.ContractId &&
                    db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == me)) ||
                db.Set<ContractCancellationRequest>().Any(r => r.ContractId == c.ContractId && (r.SalesAssigneeId == me || r.BoardAssigneeId == me))),
            _ => contracts.Where(c => false)
        };
    }

    private async Task<IReadOnlyList<ApprovalRoundRecord>> RoundsOf(Guid contractId, CancellationToken ct)
    {
        var rounds = await (
            from r in Rounds.Where(r => r.ContractId == contractId)
            from u in Users.Where(u => u.UserId == r.SubmittedBy)
            orderby r.RoundNo
            select new { Round = r, SubmittedByName = u.FullName })
            .ToListAsync(ct);
        var ids = rounds.Select(r => r.Round.RoundId).ToList();

        var steps = await (
            from s in Steps.Where(s => ids.Contains(s.RoundId))
            from au in Users.Where(u => u.UserId == s.AssigneeId).DefaultIfEmpty()
            from du in Users.Where(u => u.UserId == s.DecidedBy).DefaultIfEmpty()
            orderby s.StepOrder
            select new
            {
                Step = s,
                AssigneeName = au == null ? null : au.FullName,
                AssigneeRole = au == null ? (UserRole?)null : au.Role,
                DecidedByName = du == null ? null : du.FullName
            })
            .ToListAsync(ct);

        var log = await ApprovalLogOf(contractId, steps.ToDictionary(s => s.Step.StepId, s => s.Step.RoundId), ct);

        return rounds.Select(x => new ApprovalRoundRecord(
            x.Round.RoundId, x.Round.RoundNo, x.Round.SubmittedBy, x.SubmittedByName, x.Round.SubmittedAt, x.Round.RecordVersion,
            x.Round.RecordSnapshot, x.Round.EndedAt, x.Round.Result.ToString(),
            steps.Where(s => s.Step.RoundId == x.Round.RoundId).Select(s => new ApprovalStepRecord(
                s.Step.StepId, s.Step.StepOrder, s.Step.StepName, s.Step.AssigneeId, s.AssigneeName, s.AssigneeRole?.ToString(),
                s.Step.AssignedAt, s.Step.AcceptedAt, s.Step.StepStatus.ToString(), s.Step.Decision?.ToString(),
                s.DecidedByName, s.Step.DecidedAt, s.Step.Comment)).ToList(),
            log.Where(l => l.RoundId == x.Round.RoundId).Select(l => l.Entry).ToList(), x.Round.EndReason)).ToList();
    }

    /// <summary>Approval decisions and assignments of the contract, each matched to its round through the step it acted on.</summary>
    private async Task<List<(Guid RoundId, ApprovalLogRecord Entry)>> ApprovalLogOf(Guid contractId, Dictionary<Guid, Guid> roundOfStep, CancellationToken ct)
    {
        var rows = await (
            from a in db.Set<AuditLog>().AsNoTracking()
                .Where(a => a.EntityId == contractId && (a.EntityType == "ContractApproval" || a.EntityType == "ContractApprovalAssignment"))
            from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
            orderby a.ActedAt
            select new { a.ActedAt, a.EntityType, a.Action, ActorName = u == null ? null : u.FullName, a.StatusBefore, a.StatusAfter, a.ValueAfter, a.Note })
            .ToListAsync(ct);

        var parsed = rows.Select(r =>
        {
            var value = r.ValueAfter is null ? null : JsonNode.Parse(r.ValueAfter);
            return (Row: r, StepId: Id(value?["stepId"]), RoundId: Id(value?["roundId"]), AssigneeId: Id(value?["assigneeId"]));
        }).ToList();

        var assigneeIds = parsed.Where(p => p.AssigneeId is not null).Select(p => p.AssigneeId!.Value).Distinct().ToList();
        var names = await Users.Where(u => assigneeIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var result = new List<(Guid, ApprovalLogRecord)>();
        foreach (var (r, stepId, roundId, assigneeId) in parsed)
        {
            if (stepId is not Guid step || !roundOfStep.TryGetValue(step, out var round) || (roundId is Guid id && id != round))
            {
                continue;
            }

            var assignment = r.EntityType == "ContractApprovalAssignment";
            var note = assignment
                ? assigneeId is Guid a && names.TryGetValue(a, out var name) ? $"Giao cho {name}" : null
                : r.Note;
            result.Add((round, new ApprovalLogRecord(r.ActedAt, step, r.Action, r.ActorName,
                assignment ? null : r.StatusBefore, assignment ? null : r.StatusAfter, note)));
        }

        return result;
    }

    private static Guid? Id(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && Guid.TryParse(s, out var id) ? id : null;

    private Task<List<CancellationRequestRecord>> CancellationRequestsOf(Guid contractId, CancellationToken ct) =>
        (from r in CancellationRequests.Where(r => r.ContractId == contractId)
         from u in Users.Where(u => u.UserId == r.RequestedBy)
         from s in Users.Where(u => u.UserId == r.SalesAssigneeId)
         from b in Users.Where(u => u.UserId == r.BoardAssigneeId).DefaultIfEmpty()
         orderby r.RequestedAt descending
         select new CancellationRequestRecord(
             r.RequestId, r.Party, r.Reason, r.Status, u.FullName, r.RequestedAt, r.Version,
             r.SalesAssigneeId, s.FullName, r.SalesApproved, r.SalesReason, r.SalesDecidedAt,
             r.BoardAssigneeId, b == null ? null : b.FullName, r.BoardApproved, r.BoardReason, r.BoardDecidedAt,
             db.Set<ContractDelivery>().Where(d => d.RequestId == r.RequestId).Select(d => d.Status).FirstOrDefault()))
        .ToListAsync(ct);
}
