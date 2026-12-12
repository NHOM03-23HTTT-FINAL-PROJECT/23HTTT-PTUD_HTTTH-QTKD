using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Application.Common.Interfaces;

namespace QTKD.Infrastructure.Signatures;

public sealed class SigningMailOptions
{
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string From { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    // Assigned by the API only after checking its host environment; never enabled in production.
    public bool PrintLinksToConsole { get; set; }

    public bool IsConfigured() => PrintLinksToConsole || (Enabled && !string.IsNullOrWhiteSpace(Host) && Port is > 0 and <= 65535 &&
        MailAddress.TryCreate(From, out _) && (string.IsNullOrEmpty(Username) == string.IsNullOrEmpty(Password)));
}

public interface ISigningMailSender
{
    Task Send(string recipient, string body, CancellationToken ct, string? subject = null);
}

/// <summary>Explicit local development delivery. Does not connect to SMTP or send any email.</summary>
public sealed class DevelopmentSigningMailSender(ILogger<DevelopmentSigningMailSender> log) : ISigningMailSender
{
    public Task Send(string recipient, string body, CancellationToken ct, string? subject = null)
    {
        ct.ThrowIfCancellationRequested();
        var url = body.Split('\n').Select(line => line.Trim()).SingleOrDefault(line =>
            Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https");
        if (url is null) throw new InvalidOperationException("SIGNING_LINK_MISSING");
        // Printing these bearer URLs is explicitly enabled for local testing, never normal SMTP logging.
        log.LogWarning("DEV WHITEBOARD URL (no email sent): {SigningUrl}", url);
        return Task.CompletedTask;
    }
}

public sealed class SmtpSigningMailSender(IOptions<SigningMailOptions> options) : ISigningMailSender
{
    public async Task Send(string recipient, string body, CancellationToken ct, string? subject = null)
    {
        var settings = options.Value;
        if (!settings.IsConfigured())
            throw new InvalidOperationException("SIGNING_MAIL_NOT_CONFIGURED");
        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl };
        if (!string.IsNullOrEmpty(settings.Username)) client.Credentials = new NetworkCredential(settings.Username, settings.Password);
        using var message = new MailMessage(settings.From, recipient)
        {
            Subject = subject ?? "QTKD – Mời ký hợp đồng/phụ lục (mô phỏng)", Body = body
        };
        await client.SendMailAsync(message, ct);
    }
}

public sealed class SigningMailWorker(IServiceScopeFactory scopes, ISigningMailSender sender,
    IOptions<SigningMailOptions> options, TimeProvider clock, ILogger<SigningMailWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.Value.Enabled)
                {
                    IReadOnlyList<Guid> ids;
                    await using (var scope = scopes.CreateAsyncScope())
                        ids = await scope.ServiceProvider.GetRequiredService<ISigningRepository>().DueMailAsync(clock.GetUtcNow().UtcDateTime, stoppingToken);
                    foreach (var id in ids)
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        async Task Send(string recipient, string body, CancellationToken ct)
                        {
                            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            timeout.CancelAfter(TimeSpan.FromSeconds(20));
                            await sender.Send(recipient, body, timeout.Token);
                        }
                        await scope.ServiceProvider.GetRequiredService<ISigningRepository>().DeliverAsync(id, Send, clock.GetUtcNow().UtcDateTime, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { log.LogWarning("SIGNING_MAIL_WORKER_FAILED {ExceptionType}", error.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
