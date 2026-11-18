using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Infrastructure.Signatures;

/// <summary>Sends price list emails through the same relay settings as the signing mail (SigningMail, else PasswordRecovery:Smtp).</summary>
public sealed class PriceMailSender(IOptions<SigningMailOptions> options, ILogger<PriceMailSender> log) : IPriceMailSender
{
    public async Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct)
    {
        var settings = options.Value;
        if (settings.PrintLinksToConsole)
        {
            log.LogWarning("DEV PRICE LIST MAIL (no email sent) to {Recipient}: {Subject}", recipient, subject);
            return;
        }
        if (!settings.IsConfigured()) throw new BusinessException("MAIL_NOT_CONFIGURED", 503);
        using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl };
        if (!string.IsNullOrEmpty(settings.Username)) client.Credentials = new NetworkCredential(settings.Username, settings.Password);
        using var message = new MailMessage(settings.From, recipient) { Subject = subject, IsBodyHtml = true, Body = htmlBody.Replace("{{REPLY_TO}}", settings.From) };
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(body, null, "text/plain"));
        message.Attachments.Add(new Attachment(new MemoryStream(attachment), attachmentName));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { await client.SendMailAsync(message, timeout.Token); }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(error, "PRICE_MAIL_FAILED {ExceptionType}", error.GetType().Name);
            throw;
        }
    }
}
