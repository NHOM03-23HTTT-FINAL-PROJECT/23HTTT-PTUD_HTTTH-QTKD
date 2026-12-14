using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>
/// SYS-CTR-10 through EF Core on QtkdDbContext. Inside the write transaction the assigner and candidate checks lock
/// the rows they read (FOR SHARE); the contract document is read with ContractApprovalRepository
/// so the board returns the same shape as the review screens.
/// </summary>
public sealed class ApprovalAssignmentRepository(QtkdDbContext db, IHttpContextAccessor? http = null) : IApprovalAssignmentRepository
{
    private bool InTransaction => db.Database.CurrentTransaction is not null;

    // Inside the write transaction the reads below lock their rows (FOR SHARE): a concurrent revocation of the role,
    // permission or department waits for this transaction.
    private IQueryable<T> Shared<T>(IQueryable<T> query) => InTransaction ? query.ForShare() : query;

    public async Task<bool> IsAssignerAsync(Guid actorId, CancellationToken ct) =>
        (await Shared(from u in db.UserAccounts
                      join p in db.Set<RolePermission>() on u.Role equals p.Role
                      where p.PermissionCode == "approvals.assign" && u.UserId == actorId
                          && u.Status == UserStatus.Active && !u.MustChangePassword
                      select u.UserId).ToListAsync(ct)).Count > 0;

    public async Task<IReadOnlySet<string>> ManagedDepartmentsAsync(Guid actorId, CancellationToken ct) =>
        (await Shared(db.Set<Department>().AsNoTracking().Where(d => d.ManagerId == actorId).Select(d => d.Code)).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyDictionary<string, string>> RoleDepartmentsAsync(CancellationToken ct) =>
        (await db.Set<RoleDefinition>().AsNoTracking().Select(r => new { r.Code, r.DepartmentCode }).ToListAsync(ct))
            .ToDictionary(r => r.Code.ToString(), r => r.DepartmentCode);

    public async Task<IReadOnlyList<Guid>> RunningContractIdsAsync(CancellationToken ct) =>
        await db.Set<ApprovalRound>().AsNoTracking()
            .Where(r => (r.RecordType == DocumentRecordType.Contract || r.RecordType == DocumentRecordType.PriceList) && r.Result == ApprovalResult.Running)
            .OrderBy(r => r.SubmittedAt)
            .Select(r => r.ContractId ?? r.PriceListId!.Value)
            .ToListAsync(ct);

    public Task<AssignmentDocument?> LoadAsync(Guid contractId, CancellationToken ct) =>
        ContractApprovalRepository.LoadAsync(db, contractId, ct);

    public Task<IReadOnlyList<AssignmentDocument>> LoadManyAsync(IReadOnlyCollection<Guid> contractIds, CancellationToken ct) =>
        ContractApprovalRepository.LoadManyAsync(db, contractIds, ct);

    public async Task<IReadOnlyList<AssignmentCandidate>> FindCandidatesAsync(CandidateQuery query, CancellationToken ct)
    {
        // Unknown role names match nobody, as before.
        var roles = query.Roles.Select(r => Enum.TryParse<UserRole>(r, out var role) ? role : (UserRole?)null)
            .Where(r => r.HasValue).Select(r => r!.Value).ToArray();
        // The role title is read in a scalar subquery so role_definition is not locked.
        return await Shared(
            from u in db.UserAccounts
            join p in db.Set<RolePermission>() on u.Role equals p.Role
            join d in db.Set<Department>() on u.DepartmentId equals d.DepartmentId
            where p.PermissionCode == query.Permission && roles.Contains(u.Role)
                && u.Status == UserStatus.Active && !u.MustChangePassword
                && u.UserId != query.OwnerId && d.Code == query.DepartmentCode
                && (query.Candidate == null || u.UserId == query.Candidate)
            orderby u.FullName
            select new AssignmentCandidate(u.UserId, u.FullName,
                db.Set<RoleDefinition>().Where(r => r.Code == u.Role).Select(r => r.Name).Single(), d.DepartmentName))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AssignmentWorkload>> FindWorkloadAsync(WorkloadQuery query, CancellationToken ct)
    {
        var roles = query.Roles.Select(Enum.Parse<UserRole>).ToArray();
        return await (
            from user in db.UserAccounts.AsNoTracking()
            join department in db.Set<Department>().AsNoTracking() on user.DepartmentId equals department.DepartmentId
            join role in db.Set<RoleDefinition>().AsNoTracking() on user.Role equals role.Code
            where roles.Contains(user.Role) && department.Code == query.DepartmentCode
                && user.Status == UserStatus.Active && !user.MustChangePassword
            orderby user.FullName
            select new AssignmentWorkload(
                user.UserId,
                user.FullName,
                role.Name,
                db.Set<ApprovalStep>().Count(step => step.AssigneeId == user.UserId && step.StepStatus == ApprovalStepStatus.Pending),
                db.Set<ApprovalStep>().Count(step => step.AssigneeId == user.UserId && step.StepStatus == ApprovalStepStatus.Reviewing)))
            .ToListAsync(ct);
    }

    public async Task<T> InLockedContractAsync<T>(Guid contractId, Func<Task<T>> action, CancellationToken ct)
    {
        // A caller that already opened a transaction (rollback tests) keeps ownership of it.
        var owned = InTransaction ? null : await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (!await ContractApprovalRepository.LockContractAsync(db, contractId, ct))
                throw new BusinessException("NOT_FOUND", 404);

            var result = await action();
            if (owned is not null) await owned.CommitAsync(ct);
            return result;
        }
        finally
        {
            if (owned is not null) await owned.DisposeAsync();
        }
    }

    public async Task<bool> TryUpdateStepAsync(Guid stepId, Guid assigneeId, string status, CancellationToken ct)
    {
        var next = Enum.Parse<ApprovalStepStatus>(status);
        var now = DateTime.UtcNow;
        var assigned = next is ApprovalStepStatus.Pending or ApprovalStepStatus.Reviewing;
        var accepted = next == ApprovalStepStatus.Reviewing;
        return await db.Set<ApprovalStep>()
            .Where(s => s.StepId == stepId && s.Decision == null && s.AssigneeId == null && s.StepStatus == ApprovalStepStatus.NotStarted)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.AssigneeId, assigneeId)
                .SetProperty(s => s.StepStatus, next)
                .SetProperty(s => s.AssignedAt, s => assigned ? (DateTime?)now : s.AssignedAt)
                .SetProperty(s => s.AcceptedAt, s => accepted ? (DateTime?)now : s.AcceptedAt), ct) == 1;
    }

    public async Task NotifyAsync(Guid recipientId, Guid contractId, string content, CancellationToken ct)
    {
        db.Notifications.Add(new Notification
        {
            RecipientId = recipientId, RecordId = contractId, Content = content, SendStatus = SendStatus.Pending,
            RecordType = await db.Set<PriceList>().AnyAsync(p => p.PriceListId == contractId, ct) ? RecordType.PriceList : RecordType.Contract
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task AuditAsync(Guid contractId, string action, Guid actorId, string before, string after, CancellationToken ct)
    {
        db.Add(new AuditLog
        {
            EntityType = "ContractApprovalAssignment", EntityId = contractId, Action = action, ActorId = actorId,
            ValueBefore = before, ValueAfter = after, IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync(ct);
    }
}
