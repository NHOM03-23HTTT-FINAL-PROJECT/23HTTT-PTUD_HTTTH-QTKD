using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;

namespace QTKD.Infrastructure.Payments;

/// <summary>Sends queued payment statement emails to customers and retries failures with backoff.</summary>
public sealed class PaymentNoticeWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<PaymentNoticeWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await DeliverDue(scope.ServiceProvider.GetRequiredService<QtkdDbContext>(),
                    scope.ServiceProvider.GetRequiredService<IPriceMailSender>(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { log.LogWarning("PAYMENT_NOTICE_FAILED {ExceptionType}", e.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task DeliverDue(QtkdDbContext db, IPriceMailSender mail, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.Set<MailOutbox>().AsNoTracking()
            .Where(m => m.Purpose == PaymentCancellationRepository.CustomerNotice && (m.State == "Pending" || m.State == "Failed") && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt).Select(m => m.Id).Take(20).ToListAsync(ct);
        foreach (var id in due)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var entry = (await db.Set<MailOutbox>().Where(m => m.Id == id).ForUpdate().ToListAsync(ct)).Single();
            if (entry.State is not ("Pending" or "Failed") || entry.NextAttemptAt > now) continue;
            try
            {
                await mail.Send(entry.Recipient, entry.Subject!, entry.Body, WebUtility.HtmlEncode(entry.Body).Replace("\n", "<br>"), "", [], ct);
                entry.State = "Sent";
                entry.SentAt = clock.GetUtcNow().UtcDateTime;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                entry.State = "Failed";
                entry.NextAttemptAt = now.AddMinutes(Math.Min(60, 1 << Math.Min(entry.Attempts, 6)));
                log.LogWarning("Payment notice {Id} will retry after {Failure}", id, e.GetType().Name);
            }
            entry.Attempts++;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
    }
}
