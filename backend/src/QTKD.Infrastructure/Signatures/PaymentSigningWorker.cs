using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Infrastructure.Signatures;

public sealed class PaymentSigningWorker(IServiceScopeFactory scopes, ISigningMailSender sender, IOptions<SigningMailOptions> options,
    TimeProvider clock, ILogger<PaymentSigningWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var repository = scope.ServiceProvider.GetRequiredService<IPaymentWorkflowRepository>();
                var now = clock.GetUtcNow().UtcDateTime;
                var expired = await repository.ExpiredSessions(now, stoppingToken);
                foreach (var id in expired)
                    await Process(id, expire: true, stoppingToken);
                if (options.Value.IsConfigured())
                {
                    var due = await repository.DueInvitations(now, stoppingToken);
                    foreach (var id in due)
                        await Process(id, expire: false, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { log.LogWarning("PAYMENT_SIGNING_WORKER_FAILED {ErrorType}", e.GetType().Name); }
        }
    }

    private async Task Process(Guid id, bool expire, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<PaymentSigningService>();
            if (expire) await service.Expire(id, ct);
            else
            {
                var mail = scope.ServiceProvider.GetRequiredService<IPriceMailSender>();
                await service.Deliver(id, async (recipient, subject, text, html, token) =>
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(20));
                    if (options.Value.PrintLinksToConsole)
                        await sender.Send(recipient, text, timeout.Token, subject);
                    else
                        await mail.Send(recipient, subject, text, html, "", [], timeout.Token);
                }, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) { log.LogWarning("PAYMENT_SIGNING_JOB_FAILED {SessionId} {ErrorType}", id, e.GetType().Name); }
    }
}
