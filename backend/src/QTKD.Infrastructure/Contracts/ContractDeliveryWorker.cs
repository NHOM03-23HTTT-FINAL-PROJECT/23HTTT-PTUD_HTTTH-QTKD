using System.Net;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Identity;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Contracts;

/// <summary>Retries the existing contract_delivery outbox without changing the cancellation transaction.</summary>
public sealed class ContractDeliveryWorker(IServiceScopeFactory scopes, IOptions<PasswordRecoveryMailOptions> options,
    TimeProvider clock, ILogger<ContractDeliveryWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.Value.Enabled && options.Value.IsValid())
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
                    var candidates = await db.Set<ContractDelivery>().AsNoTracking().Where(d =>
                        (d.Status == "Pending" || d.Status == "Failed") && d.Attempts < 5 && d.Destination != "")
                        .OrderBy(d => d.CreatedAt).Take(10).ToListAsync(stoppingToken);
                    foreach (var candidate in candidates.Where(d => d.CreatedAt.AddSeconds(10 * Math.Pow(2, d.Attempts)) <= clock.GetUtcNow().UtcDateTime))
                        await Deliver(db, candidate.DeliveryId, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { log.LogWarning("CONTRACT_DELIVERY_FAILED {ExceptionType}", e.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
    private async Task Deliver(QtkdDbContext db, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = (await db.Set<ContractDelivery>().Where(d => d.DeliveryId == id).ForUpdate().ToListAsync(ct)).Single();
        if (row.Status == "Sent" || row.Attempts >= 5) return;
        row.Attempts++;
        try
        {
            using var payload = JsonDocument.Parse(row.Payload);
            var root = payload.RootElement;
            var code = root.GetProperty("contractCode").GetString();
            var result = root.GetProperty("result").GetString() == "approved" ? "được chấp thuận" : "không được chấp thuận";
            using var client = new SmtpClient(options.Value.Host, options.Value.Port) { EnableSsl = true };
            if (!string.IsNullOrEmpty(options.Value.Username)) client.Credentials = new NetworkCredential(options.Value.Username, options.Value.Password);
            using var mail = new MailMessage(options.Value.From, row.Destination) { Subject = $"QTKD – Kết quả đề nghị hủy {code}",
                Body = $"Đề nghị hủy hồ sơ {code} {result}.\n{root.GetProperty("reason").GetString()}" };
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(20));
            await client.SendMailAsync(mail, timeout.Token);
            row.Status = "Sent"; row.DeliveredAt = clock.GetUtcNow().UtcDateTime;
        }
        catch (Exception e) when (e is SmtpException or FormatException or JsonException or OperationCanceledException)
        {
            if (ct.IsCancellationRequested) throw;
            row.Status = "Failed";
            log.LogWarning("CONTRACT_DELIVERY_RETRY {DeliveryId}", id);
        }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
