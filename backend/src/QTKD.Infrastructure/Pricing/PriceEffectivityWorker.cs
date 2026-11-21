using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Application.Features.Prices;

namespace QTKD.Infrastructure.Pricing;

public sealed class PriceEffectivityOptions { public int IntervalSeconds { get; set; } = 60; }

public sealed class PriceEffectivityWorker(IServiceScopeFactory scopes, ILogger<PriceEffectivityWorker> logger, IOptions<PriceEffectivityOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(options.Value.IntervalSeconds, 1, 3600)));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IPriceRepository>().ProcessDue(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Price effectivity will retry after {Failure}", error.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
