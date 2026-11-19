using Microsoft.EntityFrameworkCore;
using QTKD.Infrastructure.Persistence;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public partial class ContractRepository
{
    public Task<bool> CanCancelAsync(Actor actor, bool decision, CancellationToken ct) => Users.AnyAsync(u => u.UserId == actor.Id &&
        u.Status == UserStatus.Active && !u.MustChangePassword && u.Role.ToString() == actor.Role &&
        u.DepartmentId == actor.DepartmentId && db.Set<RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)) &&
        db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == (decision ? "approvals.approve" : "contracts.create")), ct);
    public async Task CancelRunningSigningAsync(Guid id, Guid actorId, string reason, CancellationToken ct)
    {
        var sessions = await db.Set<SigningSession>().Where(s => s.ContractId == id &&
            (s.Status == SigningStatus.PendingSend || s.Status == SigningStatus.Signing)).ToListAsync(ct);
        foreach (var session in sessions)
        {
            if (session.CompanySignedAt != null || session.CustomerSignedAt != null) throw new BusinessException("STATUS");
            session.Status = SigningStatus.Cancelled; session.Reason = reason; session.ResultAt = DateTime.UtcNow;
            foreach (var mail in await db.Set<MailOutbox>().Where(m => m.SigningSessionId == session.SigningSessionId && m.State != "Sent").ToListAsync(ct)) mail.State = "Cancelled";
            db.Add(new AuditLog { EntityType = "ContractSigning", EntityId = id, Action = "SIGNING_CANCELLED", ActorId = actorId,
                ValueAfter = System.Text.Json.JsonSerializer.Serialize(new { sessionId = session.SigningSessionId, reason }), Note = reason });
        }
        await SaveManagement(ct);
    }
    public Task<bool> HasSignedAsync(Guid id, CancellationToken ct) =>
        db.Set<SigningSession>().AnyAsync(s => s.ContractId == id &&
            (s.Status == SigningStatus.Succeeded || s.CompanySignedAt != null || s.CustomerSignedAt != null), ct);

    public async Task<bool> HasRunningSigningAsync(Guid id, CancellationToken ct) =>
        (await db.Set<SigningSession>().AsNoTracking()
            .Where(s => s.ContractId == id && (s.Status == SigningStatus.Signing || s.Status == SigningStatus.PendingSend))
            .Select(s => s.SigningSessionId).ForUpdate().ToListAsync(ct)).Count > 0;

    public async Task<CancellationApprovers> ApproversAsync(Guid departmentId, CancellationToken ct) => new()
    {
        Sales = await (from d in db.Set<Department>()
                       join u in Users on d.ManagerId equals u.UserId
                       where d.DepartmentId == departmentId && u.DepartmentId == d.DepartmentId && u.Role == UserRole.SalesManager && u.Status == UserStatus.Active && !u.MustChangePassword &&
                           db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve")
                       select (Guid?)u.UserId).FirstOrDefaultAsync(ct),
        Board = await (from u in Users
                       where (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) && u.Status == UserStatus.Active && !u.MustChangePassword &&
                           db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve") &&
                           db.Set<RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)) &&
                           db.Set<Department>().Any(d => d.ManagerId == u.UserId && d.DepartmentId == u.DepartmentId)
                       orderby u.UserId
                       select (Guid?)u.UserId).FirstOrDefaultAsync(ct)
    };

    public async Task AddCancellationAsync(ContractRecord current, Actor actor, string party, string reason, Guid sales, Guid? board, CancellationToken ct)
    {
        db.Add(new ContractCancellationRequest
        {
            ContractId = current.Id,
            RequestedBy = actor.Id,
            Party = party,
            Reason = reason,
            OriginalStatus = Enum.Parse<ContractStatus>(current.Status),
            ContractVersion = current.Version,
            SalesAssigneeId = sales,
            BoardAssigneeId = board,
            Status = "pending-sales",
            Version = 1
        });
        await SaveManagement(ct);
    }

    public async Task<CancellationState?> LockCancellationAsync(Guid contractId, Guid requestId, CancellationToken ct)
    {
        var rows = await db.Set<ContractCancellationRequest>().AsNoTracking()
            .Where(r => r.ContractId == contractId && r.RequestId == requestId).ForUpdate().ToListAsync(ct);
        var r = rows.SingleOrDefault();
        return r == null ? null : new CancellationState
        {
            Id = r.RequestId,
            Status = r.Status,
            OriginalStatus = r.OriginalStatus.ToString(),
            Reason = r.Reason,
            ContractVersion = r.ContractVersion,
            Version = r.Version,
            SalesAssigneeId = r.SalesAssigneeId,
            BoardAssigneeId = r.BoardAssigneeId
        };
    }

    public async Task DecideCancellationAsync(Guid requestId, bool sales, bool approved, string reason, string status, CancellationToken ct)
    {
        var entity = await db.Set<ContractCancellationRequest>().SingleAsync(r => r.RequestId == requestId, ct);
        await db.Entry(entity).ReloadAsync(ct);
        entity.Status = status;
        entity.Version++;
        if (sales)
        {
            entity.SalesApproved = approved;
            entity.SalesReason = reason;
            entity.SalesDecidedAt = DateTime.UtcNow;
        }
        else
        {
            entity.BoardApproved = approved;
            entity.BoardReason = reason;
            entity.BoardDecidedAt = DateTime.UtcNow;
        }
        await SaveManagement(ct);
    }

    public async Task StopApprovalRoundsAsync(Guid contractId, string code, CancellationToken ct)
    {
        var running = await Rounds.Where(r => r.ContractId == contractId && r.Result == ApprovalResult.Running).Select(r => r.RoundId).ToListAsync(ct);
        var recipients = await (from s in Steps
                                join r in Rounds on s.RoundId equals r.RoundId
                                where running.Contains(r.RoundId) && (s.StepStatus == ApprovalStepStatus.Pending || s.StepStatus == ApprovalStepStatus.Reviewing) && s.AssigneeId != null
                                select s.AssigneeId!.Value).Distinct().ToListAsync(ct);
        await db.Set<ApprovalStep>().Where(s => running.Contains(s.RoundId) && s.Decision == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.StepStatus, ApprovalStepStatus.Skipped), ct);
        await db.Set<ApprovalRound>().Where(r => running.Contains(r.RoundId))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Result, ApprovalResult.Withdrawn).SetProperty(r => r.EndedAt, DateTime.UtcNow).SetProperty(r => r.EndReason, "DocumentCancelled"), ct);
        var cancelledBy = await db.Contracts.Where(c => c.ContractId == contractId).Select(c => c.CancelledBy).SingleAsync(ct);
        await db.Set<ChangeRequest>().Where(r => r.ContractId == contractId && r.RequestType == ChangeRequestType.Withdrawal && r.Status == ChangeRequestStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ChangeRequestStatus.Rejected).SetProperty(r => r.ApprovedBy, cancelledBy)
                .SetProperty(r => r.DecidedAt, DateTime.UtcNow).SetProperty(r => r.ApproverComment, "Yêu cầu rút kết thúc vì hồ sơ đã được hủy."), ct);
        foreach (var recipient in recipients)
            await NotifyAsync(recipient, contractId, $"Hồ sơ {code} đã hủy. Dừng rà soát và phê duyệt.", ct);
    }

    public async Task QueueDeliveryAsync(Guid contractId, Guid requestId, string destination, string payload, CancellationToken ct)
    {
        db.Add(new ContractDelivery
        {
            ContractId = contractId,
            RequestId = requestId,
            Destination = destination,
            Payload = payload,
            Status = destination.Length == 0 ? "Failed" : "Pending"
        });
        await SaveManagement(ct);
    }
}
