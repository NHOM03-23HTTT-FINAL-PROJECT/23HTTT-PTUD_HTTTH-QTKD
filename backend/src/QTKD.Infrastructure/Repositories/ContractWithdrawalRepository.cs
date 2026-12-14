using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractWithdrawalRepository(QtkdDbContext db, TimeProvider clock) : IContractWithdrawalRepository
{
    public async Task<IReadOnlyList<ChangeRequest>> RequestsAsync(Guid id, CancellationToken ct) =>
        await db.Set<ChangeRequest>().AsNoTracking().Where(r => r.ContractId == id && r.RequestType == ChangeRequestType.Withdrawal).OrderByDescending(r => r.RequestedAt).ToListAsync(ct);
    public async Task AddAsync(ChangeRequest request, CancellationToken ct) { db.Add(request); await db.SaveChangesAsync(ct); }
    public async Task DecideAsync(Guid id, Guid actor, bool approve, string? comment, CancellationToken ct)
    {
        var r = await db.Set<ChangeRequest>().SingleAsync(r => r.RequestId == id, ct);
        r.ApprovedBy = actor; r.Status = approve ? ChangeRequestStatus.Approved : ChangeRequestStatus.Rejected;
        r.ApproverComment = comment; r.DecidedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
    }
    public async Task ReturnDraftAsync(Guid contractId, Guid roundId, CancellationToken ct)
    {
        await db.Set<ApprovalStep>().Where(s => s.RoundId == roundId && s.Decision == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.StepStatus, ApprovalStepStatus.Skipped), ct);
        await db.Set<ApprovalRound>().Where(r => r.RoundId == roundId && r.Result == ApprovalResult.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Result, ApprovalResult.Withdrawn).SetProperty(x => x.EndedAt, clock.GetUtcNow().UtcDateTime)
                .SetProperty(x => x.EndReason, "RequesterWithdrawal"), ct);
        await db.Contracts.Where(c => c.ContractId == contractId).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, ContractStatus.Draft), ct);
        await ContractPriceBundle.FollowAsync(db, contractId, ContractStatus.Draft, clock.GetUtcNow().UtcDateTime, ct);
    }
}
