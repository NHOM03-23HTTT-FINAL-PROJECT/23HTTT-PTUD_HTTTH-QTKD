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
            c.Status != ContractStatus.Cancelled && c.Status != ContractStatus.Expired).Select(c => c.ContractId).ToListAsync(ct);
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var parent = await db.Contracts.Where(c => c.ContractId == id).ForUpdate().SingleAsync(ct);
            await db.Entry(parent).ReloadAsync(ct);
            var today = ContractCalendar.Today(clock);
            var effects = await effectivity.Effects(id, ct);
            var end = ContractEffectivity.End(parent.EndDate, effects, today);
            var before = parent.Status;
            Transition(parent, parent.StartDate, end, today);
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

    private void Transition(Contract document, DateOnly from, DateOnly end, DateOnly today, bool canActivate = true)
    {
        if (document.Status is not (ContractStatus.Approved or ContractStatus.Signing or ContractStatus.Signed or ContractStatus.Active)) return;
        var next = today > end ? ContractStatus.Expired : canActivate && document.Status == ContractStatus.Signed && from <= today ? ContractStatus.Active : document.Status;
        if (next == document.Status) return;
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Contract", EntityId = document.ContractId,
            Action = next == ContractStatus.Active ? "CONTRACT_ACTIVATED" : "CONTRACT_EXPIRED",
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
