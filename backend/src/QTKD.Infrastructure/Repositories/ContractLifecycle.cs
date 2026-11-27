using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Persistence.Schema;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractLifecycle(QtkdDbContext db, AppendixEffectivity effectivity, TimeProvider clock)
{
    public async Task Run(CancellationToken ct)
    {
        var ids = await db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract &&
            c.Status != ContractStatus.Cancelled && c.Status != ContractStatus.Expired).Select(c => c.ContractId).ToListAsync(ct);
        foreach (var id in ids)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var parent = db.Database.IsNpgsql()
                ? await db.Contracts.FromSqlInterpolated($"SELECT * FROM qtkd.contract WHERE contract_id = {id} FOR UPDATE").SingleAsync(ct)
                : await db.Contracts.SingleAsync(c => c.ContractId == id, ct);
            await db.Entry(parent).ReloadAsync(ct);
            var today = ContractCalendar.Today(clock);
            var effects = await effectivity.Effects(id, ct);
            var end = ContractEffectivity.End(parent.EndDate, effects, today);
            Transition(parent, parent.StartDate, end, today);
            var children = await db.Contracts.Where(c => c.ParentContractId == id && c.DocumentType == ContractDocumentType.Appendix).ToListAsync(ct);
            foreach (var child in children)
            {
                var effect = effects.SingleOrDefault(a => a.Id == child.ContractId);
                if (effect is not null) Transition(child, effect.From, effect.Until is DateOnly until && until < end ? until : end, today,
                    canActivate: parent.Status == ContractStatus.Active);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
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
