using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Repositories.Contracts;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractLifecycle(QtkdDbContext db, AppendixEffectivity effectivity, ContractRenewalRepository renewals, TimeProvider clock)
{
    public async Task Run(CancellationToken ct)
    {
        var ids = await db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract &&
            c.Status != ContractStatus.Cancelled && c.Status != ContractStatus.Expired && c.Status != ContractStatus.Terminated)
            .Select(c => c.ContractId).ToListAsync(ct);
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var parent = await db.Contracts.Where(c => c.ContractId == id).ForUpdate().SingleAsync(ct);
            await db.Entry(parent).ReloadAsync(ct);
            var today = ContractCalendar.Today(clock);
            var agreement = await (from exit in db.Set<ContractExitCase>()
                                   join document in db.Contracts on exit.DocumentId equals (Guid?)document.ContractId
                                   where exit.ContractId == id && exit.Kind == "cancellation" &&
                                       document.DocumentType == ContractDocumentType.CancellationAgreement &&
                                       document.Status == ContractStatus.Signed && document.StartDate <= today
                                   orderby document.StartDate
                                   select document).FirstOrDefaultAsync(ct);
            if (agreement is not null)
            {
                var signer = await db.Set<SigningSession>().Where(session => session.ContractId == agreement.ContractId && session.Status == SigningStatus.Succeeded)
                    .OrderByDescending(session => session.CompanySignedAt).Select(session => (Guid?)session.CompanySignerId).FirstOrDefaultAsync(ct);
                if (signer is Guid signerId) await CancelByAgreement(agreement, signerId, clock.GetUtcNow().UtcDateTime, ct);
            }
            var effects = await effectivity.Effects(id, ct);
            var terminated = await effectivity.TerminatedOn(id, ct) is not null;
            var end = await effectivity.End(id, parent.EndDate, effects, today, ct);
            var before = parent.Status;
            Transition(parent, parent.StartDate, end, today, terminated: terminated);
            if (parent.Status == ContractStatus.Terminated) await ExpirePriceLists(id, end, ct);
            if (before != ContractStatus.Expired && parent.Status == ContractStatus.Expired) await Expired(parent, effects, end, ct);
            var children = await db.Contracts.Where(c => c.ParentContractId == id && c.DocumentType == ContractDocumentType.Appendix).ToListAsync(ct);
            foreach (var child in children)
            {
                var effect = effects.SingleOrDefault(a => a.Id == child.ContractId);
                var was = child.Status;
                if (effect is not null) Transition(child, effect.From, effect.Until is DateOnly until && until < end ? until : end, today,
                    canActivate: parent.Status == ContractStatus.Active);
                if (was != ContractStatus.Active && child.Status == ContractStatus.Active) await Renewed(child, ct);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Ends the price lists of a contract that ended early.</summary>
    internal async Task CancelByAgreement(Contract agreement, Guid signerId, DateTime now, CancellationToken ct)
    {
        if (agreement.StartDate > ContractCalendar.Today(clock)) return;
        var parent = await db.Contracts.SingleAsync(contract => contract.ContractId == agreement.ParentContractId, ct);
        if (parent.Status == ContractStatus.Cancelled) return;
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Contract", EntityId = parent.ContractId, ActorId = signerId,
            Action = "CONTRACT_CANCELLED", ActedAt = now,
            StatusBefore = parent.Status.ToString(), StatusAfter = nameof(ContractStatus.Cancelled),
            ValueAfter = JsonSerializer.Serialize(new { agreement = agreement.ContractCode, effectiveOn = agreement.StartDate })
        });
        parent.Status = ContractStatus.Cancelled;
        parent.CancelledBy = signerId;
        parent.CancelledAt = now;
        parent.CancellationReason = $"Hủy ngang theo thỏa thuận {agreement.ContractCode}.";
        parent.UpdatedAt = now;
        await ExpirePriceLists(parent.ContractId, agreement.StartDate, ct);
    }

    internal async Task ExpirePriceLists(Guid contractId, DateOnly end, CancellationToken ct)
    {
        var lists = await db.Set<PriceList>().Where(p => p.ContractId == contractId &&
            (p.Status == PriceListStatus.Approved || p.Status == PriceListStatus.Effective)).ToListAsync(ct);
        foreach (var list in lists)
        {
            list.Status = PriceListStatus.Expired;
            if (list.AppliedTo > end && end >= list.AppliedFrom) list.AppliedTo = end;
            list.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        }
    }

    /// <summary>Tells the owner and Sales manager, sends the end notice once and closes any open renewal proposal.</summary>
    private async Task Expired(Contract parent, IReadOnlyList<AppendixEffect> effects, DateOnly end, CancellationToken ct)
    {
        var contract = await renewals.ContractAsync(parent.ContractId, false, ct);
        if (contract is null) return;
        var pending = effects.Where(a => a.NewEnd > end && a.Reserves && !a.IsSigned).Select(a => a.Code).FirstOrDefault();
        var message = NotificationKinds.ContractExpired(parent.ContractCode, end.AddDays(1).ToString("dd/MM/yyyy"), pending);
        renewals.Notify(parent.OwnerId, parent.ContractId, message);
        if (await renewals.SalesManagerAsync(parent.OwningDepartmentId, ct) is Guid manager && manager != parent.OwnerId)
            renewals.Notify(manager, parent.ContractId, message);
        if (!(await renewals.NoticesAsync(parent.ContractId, ct)).Any(n => n.Delivered))
            await renewals.AddEndNoticeAsync(contract, null, ct);
        if (await renewals.OpenProposalAsync(parent.ContractId, ct) is { } open)
        {
            var status = open.Status;
            open.Status = RenewalProposalStatus.Closed;
            open.CloseReason = "Hợp đồng đã hết hiệu lực.";
            open.UpdatedAt = clock.GetUtcNow().UtcDateTime;
            open.Version++;
            renewals.Audit(null, "RenewalProposal", open.ProposalId, "RENEWAL_CLOSED", status, open.Status, null, open.CloseReason);
        }
    }

    private async Task Renewed(Contract appendix, CancellationToken ct)
    {
        var proposal = await db.Set<RenewalProposal>().SingleOrDefaultAsync(p => p.AppendixId == appendix.ContractId && p.Status == RenewalProposalStatus.Approved, ct);
        if (proposal is null) return;
        proposal.Status = RenewalProposalStatus.Renewed;
        proposal.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        proposal.Version++;
        renewals.Audit(null, "RenewalProposal", proposal.ProposalId, "RENEWAL_RENEWED", RenewalProposalStatus.Approved, proposal.Status,
            new { appendixCode = appendix.ContractCode });
    }

    private void Transition(Contract document, DateOnly from, DateOnly end, DateOnly today, bool canActivate = true, bool terminated = false)
    {
        if (document.Status is not (ContractStatus.Approved or ContractStatus.Signing or ContractStatus.Signed or ContractStatus.Active)) return;
        var next = (terminated ? today >= end : today > end) ? terminated ? ContractStatus.Terminated : ContractStatus.Expired
            : canActivate && document.Status == ContractStatus.Signed && from <= today ? ContractStatus.Active : document.Status;
        if (next == document.Status) return;
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Contract", EntityId = document.ContractId,
            Action = next switch { ContractStatus.Active => "CONTRACT_ACTIVATED", ContractStatus.Terminated => "CONTRACT_TERMINATED", _ => "CONTRACT_EXPIRED" },
            ActedAt = clock.GetUtcNow().UtcDateTime, StatusBefore = document.Status.ToString(), StatusAfter = next.ToString(),
            ValueAfter = JsonSerializer.Serialize(new { date = today, effectiveEnd = end }), Note = "Scheduled lifecycle transition"
        });
        document.Status = next;
        document.UpdatedAt = clock.GetUtcNow().UtcDateTime;
    }
}

public sealed class ContractLifecycleWorker(IServiceScopeFactory scopes, ILogger<ContractLifecycleWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ContractLifecycle>().Run(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error) { logger.LogWarning("CONTRACT_LIFECYCLE_FAILED {ExceptionType}", error.GetType().Name); }
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
