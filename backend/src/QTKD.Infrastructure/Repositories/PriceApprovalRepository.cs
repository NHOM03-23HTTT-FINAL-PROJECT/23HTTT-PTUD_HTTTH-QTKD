using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed class PriceApprovalRepository(QtkdDbContext db, TimeProvider clock) : IPriceApprovalRepository
{
    private IQueryable<ApprovalRound> Rounds => db.Set<ApprovalRound>();
    private IQueryable<ApprovalStep> Steps => db.Set<ApprovalStep>();
    private IQueryable<UserAccount> Users => db.Set<UserAccount>();

    public async Task<T> LockedAsync<T>(Actor actor, string code, Func<PriceApprovalData, Task<T>> action, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, true, ct);
        // Share the lock family with draft creation, confirmation and price application.
        var contractId = await db.Set<PriceList>().Where(p => p.PriceListCode == code).Select(p => (Guid?)p.ContractId).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        await db.Database.AdvisoryLockAsync("price-draft:" + contractId, ct);
        await db.Database.AdvisoryLockAsync("price-applied:" + contractId, ct);
        await db.Contracts.Where(c => c.ContractId == contractId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        var id = await db.Set<PriceList>().Where(p => p.PriceListCode == code).Select(p => p.PriceListId).SingleAsync(ct);
        await db.Database.AdvisoryLockAsync("price-list:" + id, ct);
        await db.Set<PriceList>().Where(p => p.PriceListId == id).Select(p => p.PriceListId).ForUpdate().ToListAsync(ct);
        var data = await ReadAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        db.Attach(data.List);
        foreach (var round in data.Rounds) db.Attach(round);
        foreach (var step in data.Steps) db.Attach(step);
        var result = await action(data);
        if (tx != null) await tx.CommitAsync(ct);
        return result;
    }

    public async Task<PriceApprovalData?> ReadAsync(Actor actor, string code, CancellationToken ct)
    {
        var p = await db.Set<PriceList>().AsNoTracking().SingleOrDefaultAsync(p => p.PriceListCode == code, ct);
        if (p == null) return null;
        var c = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == p.ContractId, ct);
        var assigned = await Rounds.AnyAsync(r => r.PriceListId == p.PriceListId && Steps.Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id), ct);
        var assigner = await CanAssignAsync(actor, ct) && await Rounds.AnyAsync(r => r.PriceListId == p.PriceListId && r.Result == ApprovalResult.Running &&
            Steps.Any(s => s.RoundId == r.RoundId && s.StepOrder == 1 && s.Decision == ApprovalDecision.Approve), ct);
        if (!(actor.IsSalesStaff && p.OwnerId == actor.Id) &&
            !(actor.Role == "SalesManager" && actor.ManagedDepartmentId != null && actor.ManagedDepartmentId == c.OwningDepartmentId) &&
            !(actor.Role is "BoardMember" or "BoardChair" && (assigned || assigner))) return null;
        var rounds = await Rounds.AsNoTracking().Where(r => r.PriceListId == p.PriceListId).OrderBy(r => r.RoundNo).ToListAsync(ct);
        var ids = rounds.Select(r => r.RoundId).ToList();
        return new(p, c, await db.Set<Customer>().AsNoTracking().SingleAsync(x => x.CustomerId == c.CustomerId, ct),
            await db.Set<PriceListLine>().AsNoTracking().Where(l => l.PriceListId == p.PriceListId).ToListAsync(ct), rounds,
            await Steps.AsNoTracking().Where(s => ids.Contains(s.RoundId)).OrderBy(s => s.StepOrder).ToListAsync(ct));
    }

    private IQueryable<UserAccount> Eligible => Users.Where(u => u.Status == UserStatus.Active && !u.MustChangePassword &&
        db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve") &&
        db.Set<RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)));
    public Task<Guid?> SalesManagerAsync(Guid? department, Guid owner, CancellationToken ct) =>
        (from d in db.Departments where d.DepartmentId == department
         from u in Eligible where u.UserId == d.ManagerId && u.DepartmentId == d.DepartmentId && u.Role == UserRole.SalesManager && u.UserId != owner
         select (Guid?)u.UserId).SingleOrDefaultAsync(ct);
    public async Task<IReadOnlyList<PriceApprover>> CandidatesAsync(CancellationToken ct) =>
        await Eligible.Where(u => u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair)
            .OrderBy(u => u.FullName).Select(u => new PriceApprover(u.UserId, u.FullName)).ToListAsync(ct);
    public async Task<IReadOnlyList<PriceApprover>> AssignmentManagersAsync(CancellationToken ct) =>
        await Users.Where(u => u.Status == UserStatus.Active && !u.MustChangePassword && (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) &&
            db.Departments.Any(d => d.ManagerId == u.UserId && d.DepartmentId == u.DepartmentId) &&
            db.Set<RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)) &&
            db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.assign"))
            .Select(u => new PriceApprover(u.UserId, u.FullName)).ToListAsync(ct);
    public Task<bool> CanSubmitAsync(Actor actor, CancellationToken ct) => Users.AnyAsync(u => u.UserId == actor.Id && u.Role == UserRole.SalesStaff &&
        u.Status == UserStatus.Active && !u.MustChangePassword && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "contracts.create"), ct);
    public Task<bool> CanAssignAsync(Actor actor, CancellationToken ct) => Users.AnyAsync(u => u.UserId == actor.Id &&
        u.Status == UserStatus.Active && !u.MustChangePassword && (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) &&
        db.Departments.Any(d => d.ManagerId == u.UserId && d.DepartmentId == u.DepartmentId) &&
        db.Set<RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)) &&
        db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.assign"), ct);
    public Task<bool> CanApproveAsync(Actor actor, CancellationToken ct) => Eligible.AnyAsync(u => u.UserId == actor.Id && u.Role.ToString() == actor.Role &&
        (u.Role != UserRole.SalesManager || db.Departments.Any(d => d.DepartmentId == actor.ManagedDepartmentId && d.ManagerId == u.UserId)), ct);

    public async Task<IReadOnlyList<PriceApprovalConflict>> ConflictingAsync(PriceApprovalData d, CancellationToken ct)
    {
        var others = await db.Set<PriceList>().AsNoTracking().Where(p => p.ContractId == d.Contract.ContractId && p.PriceListId != d.List.PriceListId &&
            (p.Status == PriceListStatus.Approved || p.Status == PriceListStatus.Effective) &&
            p.EffectiveFrom <= d.List.EffectiveTo && d.List.EffectiveFrom <= p.EffectiveTo).ToListAsync(ct);
        var ids = others.Select(p => p.PriceListId).ToList();
        var lines = await db.Set<PriceListLine>().AsNoTracking().Where(l => ids.Contains(l.PriceListId)).ToListAsync(ct);
        var scope = d.Lines.Select(l => (l.ServiceId, l.AreaId)).ToHashSet();
        // Only the actual ancestor chain may be superseded, and its scope must remain identical.
        var ancestors = new HashSet<Guid>();
        for (var parent = d.List.ParentPriceListId; parent is Guid id && ancestors.Add(id);)
            parent = await db.Set<PriceList>().Where(p => p.PriceListId == id).Select(p => p.ParentPriceListId).SingleAsync(ct);
        var conflicts = others.Where(p => lines.Any(l => l.PriceListId == p.PriceListId && scope.Contains((l.ServiceId, l.AreaId))) &&
            !(ancestors.Contains(p.PriceListId) && lines.Where(l => l.PriceListId == p.PriceListId).Select(l => (l.ServiceId, l.AreaId)).ToHashSet().SetEquals(scope))).ToList();
        var serviceIds = lines.Select(l => l.ServiceId).ToList(); var areaIds = lines.Select(l => l.AreaId).OfType<Guid>().ToList();
        var services = await db.Set<QTKD.Domain.Entities.Service>().Where(s => serviceIds.Contains(s.ServiceId)).ToDictionaryAsync(s => s.ServiceId, s => s.ServiceName, ct);
        var areas = await db.Set<Area>().Where(a => areaIds.Contains(a.AreaId)).ToDictionaryAsync(a => a.AreaId, a => a.AreaName, ct);
        return conflicts.SelectMany(p => lines.Where(l => l.PriceListId == p.PriceListId && scope.Contains((l.ServiceId, l.AreaId)))
            .Select(l => new PriceApprovalConflict(p.PriceListCode, p.Status.ToString(), services[l.ServiceId], l.AreaId is Guid id ? areas.GetValueOrDefault(id) : null,
                p.EffectiveFrom > d.List.EffectiveFrom ? p.EffectiveFrom!.Value : d.List.EffectiveFrom!.Value, p.EffectiveTo < d.List.EffectiveTo ? p.EffectiveTo!.Value : d.List.EffectiveTo!.Value))).ToList();
    }
    public async Task<bool> HasBilledFromAsync(Guid priceListId, DateOnly from, CancellationToken ct)
    {
        try
        {
            return await db.Database.SqlQuery<bool>($"""
                SELECT EXISTS(SELECT 1 FROM qtkd.price_billed_periods({priceListId}, {from})
                    WHERE period >= to_char({from}::date, 'YYYY-MM')) AS "Value"
                """).SingleAsync(ct);
        }
        catch (Npgsql.NpgsqlException) { throw new BusinessException("BILLING_SOURCE_UNAVAILABLE", 503); }
    }
    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken ct) =>
        await Users.Where(u => ids.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
    public async Task<object?> BasisAsync(PriceApprovalData d, CancellationToken ct)
    {
        var parent = d.List.ParentPriceListId == null ? null : await db.Set<PriceList>().AsNoTracking().SingleAsync(p => p.PriceListId == d.List.ParentPriceListId, ct);
        var parentLines = parent == null ? [] : await db.Set<PriceListLine>().AsNoTracking().Where(l => l.PriceListId == parent.PriceListId).ToListAsync(ct);
        if (parent != null && (parent.ContractId != d.List.ContractId || parent.VersionNo + 1 != d.List.VersionNo ||
            parent.Status is not (PriceListStatus.Approved or PriceListStatus.Effective or PriceListStatus.Expired) || d.List.EffectiveFrom < parent.EffectiveFrom ||
            !parentLines.Select(l => (l.ServiceId, l.AreaId)).ToHashSet().SetEquals(d.Lines.Select(l => (l.ServiceId, l.AreaId)))))
            throw new BusinessException("PRICE_VERSION_DATE_INVALID");
        var appendix = d.List.AppendixContractId == null ? null : await
            (from c in db.Contracts.AsNoTracking() join detail in db.Set<AppendixDetails>() on c.ContractId equals detail.ContractId
             where c.ContractId == d.List.AppendixContractId select new { c.ContractCode, c.Status, c.ParentContractId, detail.EffectiveFrom }).SingleOrDefaultAsync(ct);
        if (d.List.AppendixContractId != null && (appendix == null || appendix.Status is not (ContractStatus.Signed or ContractStatus.Active or ContractStatus.Expired)))
            throw new BusinessException("APPENDIX_NOT_APPROVED");
        if (appendix != null && (appendix.ParentContractId != d.List.ContractId || d.List.EffectiveFrom < appendix.EffectiveFrom))
            throw new BusinessException("PRICE_VERSION_DATE_INVALID");
        var files = await db.Set<Attachment>().AsNoTracking().Where(a => a.ContractId == d.List.AppendixContractId && d.List.AppendixContractId != null)
            .Select(a => new { id = a.AttachmentId, a.FileName, a.FileSize }).ToListAsync(ct);
        return new { original = parent == null ? null : new { code = parent.PriceListCode, parent.VersionNo, parent.EffectiveFrom, parent.EffectiveTo,
            lines = parentLines.Select(l => new { l.ServiceId, l.AreaId, l.Unit, l.UnitPrice, l.TaxRate }) },
            appendix = appendix == null ? null : new { code = appendix.ContractCode, attachments = files } };
    }
    public Task<Attachment?> BasisFileAsync(Guid id, CancellationToken ct) => db.Set<Attachment>().AsNoTracking().SingleOrDefaultAsync(a => a.AttachmentId == id, ct);
    public void AddRound(ApprovalRound round, IEnumerable<ApprovalStep> steps) { db.Add(round); db.AddRange(steps); }
    public void Notify(Guid recipient, Guid list, string content) => db.Notifications.Add(new Notification
        { RecipientId = recipient, RecordType = RecordType.PriceList, RecordId = list, Content = content });
    public void Audit(Actor actor, PriceList p, string action, string before, object details, string? note) => db.Add(new AuditLog
    {
        EntityType = "PriceListApproval", EntityId = p.PriceListId, Action = action, ActorId = actor.Id,
        ActedAt = clock.GetUtcNow().UtcDateTime, StatusBefore = before, StatusAfter = p.Status.ToString(),
        ValueAfter = JsonSerializer.Serialize(details, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Note = note
    });
    public async Task<IReadOnlyList<PriceTask>> TasksAsync(Actor actor, CancellationToken ct)
    {
        var assign = await CanAssignAsync(actor, ct);
        var role = actor.Role;
        // Mỗi nhánh chỉ trả bảng giá đang chờ đúng tài khoản này; trạng thái được suy ra từ dữ liệu, không lưu bảng việc riêng.
        var rows = await db.Database.SqlQuery<PriceTaskRow>($"""
            WITH b AS (
              SELECT p.price_list_id, p.price_list_code, p.status::text AS status, p.owner_id, p.effective_from, p.effective_to, p.updated_at, p.applied_at,
                     cu.customer_name
              FROM qtkd.price_list p JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id),
            r AS (SELECT price_list_id, party, sent_at FROM qtkd.price_delivery_receipt),
            t AS (
              SELECT b.*, 'ReadyToSubmit' AS kind, b.updated_at AS since, NULL::text AS detail FROM b
                WHERE {role} = 'SalesStaff' AND b.owner_id = {actor.Id} AND b.status = 'Draft' AND qtkd.price_customer_agreed(b.price_list_id)
              UNION ALL SELECT b.*, 'NeedsRevision', b.updated_at, NULL FROM b
                WHERE {role} = 'SalesStaff' AND b.owner_id = {actor.Id} AND b.status = 'RevisionRequested'
              UNION ALL SELECT b.*, 'Rejected', b.updated_at, NULL FROM b
                WHERE {role} = 'SalesStaff' AND b.owner_id = {actor.Id} AND b.status = 'Rejected'
              UNION ALL SELECT b.*, 'SendOfficial', b.updated_at,
                     'Còn thiếu: ' || concat_ws(', ', CASE WHEN NOT EXISTS (SELECT 1 FROM r WHERE r.price_list_id = b.price_list_id AND r.party = 'Customer') THEN 'khách hàng' END,
                                                      CASE WHEN NOT EXISTS (SELECT 1 FROM r WHERE r.price_list_id = b.price_list_id AND r.party = 'Accounting') THEN 'Phòng Kế toán' END) FROM b
                WHERE {role} = 'SalesStaff' AND b.owner_id = {actor.Id} AND b.status = 'Approved'
                  AND (SELECT count(DISTINCT r.party) FROM r WHERE r.price_list_id = b.price_list_id) < 2
              UNION ALL SELECT b.*, 'ReviewStep', s.assigned_at, 'Bước 1 · Trưởng phòng Kinh doanh' FROM b
                JOIN qtkd.approval_round ar ON ar.price_list_id = b.price_list_id AND ar.result = 'Running'
                JOIN qtkd.approval_step s ON s.approval_round_id = ar.approval_round_id AND s.step_order = 1 AND s.assignee_id = {actor.Id} AND s.step_status IN ('Pending', 'Reviewing')
                WHERE {role} = 'SalesManager'
              UNION ALL SELECT b.*, 'Approve', s.assigned_at, 'Bước 2 · Ban Giám đốc' FROM b
                JOIN qtkd.approval_round ar ON ar.price_list_id = b.price_list_id AND ar.result = 'Running'
                JOIN qtkd.approval_step s ON s.approval_round_id = ar.approval_round_id AND s.step_order = 2 AND s.assignee_id = {actor.Id} AND s.step_status IN ('Pending', 'Reviewing')
                WHERE {role} IN ('BoardMember', 'BoardChair')
              UNION ALL SELECT b.*, 'Assign', s1.decided_at, 'Bước 2 · Ban Giám đốc chưa có người duyệt' FROM b
                JOIN qtkd.approval_round ar ON ar.price_list_id = b.price_list_id AND ar.result = 'Running'
                JOIN qtkd.approval_step s1 ON s1.approval_round_id = ar.approval_round_id AND s1.step_order = 1 AND s1.decision = 'Approve'
                JOIN qtkd.approval_step s2 ON s2.approval_round_id = ar.approval_round_id AND s2.step_order = 2 AND s2.assignee_id IS NULL
                WHERE {assign} AND {role} IN ('BoardMember', 'BoardChair')
              UNION ALL SELECT b.*, 'AccountingNotice', r.sent_at, 'Đã gửi nội bộ cho Phòng Kế toán' FROM b JOIN r ON r.price_list_id = b.price_list_id AND r.party = 'Accounting'
                WHERE {role} = 'Accountant' AND b.status IN ('Approved', 'Effective') AND (b.applied_at IS NULL OR b.applied_at > now() - interval '14 days'))
            SELECT price_list_code AS "Code", customer_name AS "Customer", kind AS "Kind", status AS "Status", since AS "Since",
                   effective_from AS "EffectiveFrom", effective_to AS "EffectiveTo", detail AS "Detail"
            FROM t ORDER BY since DESC NULLS LAST LIMIT 100
            """).ToListAsync(ct);
        return rows.Select(x => new PriceTask(x.Code, x.Customer, x.Kind, x.Status, x.Since ?? DateTime.UtcNow, x.EffectiveFrom, x.EffectiveTo, x.Detail)).ToList();
    }
    private sealed record PriceTaskRow(string Code, string Customer, string Kind, string Status, DateTime? Since, DateOnly EffectiveFrom, DateOnly EffectiveTo, string? Detail);
    public async Task SaveAsync(CancellationToken ct) { await db.SaveChangesAsync(ct); }
}
