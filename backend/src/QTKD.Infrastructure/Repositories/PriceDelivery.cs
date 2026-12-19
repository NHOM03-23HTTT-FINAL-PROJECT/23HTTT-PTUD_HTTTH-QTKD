using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QTKD.Application.Features.Prices;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class PriceRepository
{
    public async Task<OfficialDispatch> PrepareDispatch(PriceRow row, Actor actor, string party, string contentKey, string? message, CancellationToken ct)
    {
        var document = await documents.GetAsync(actor, row.Code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (contentKey != document.Version.ToString(CultureInfo.InvariantCulture)) throw new BusinessException("PRICE_CHANGED", 409);
        var logs = db.Set<MailOutbox>();
        var prior = logs.Where(m => m.PriceListId == row.Id && m.ContentVersion == document.Version && m.Purpose == "PriceListOfficial" && m.Party == party);
        if (await prior.AnyAsync(m => m.State == "Sent", ct)) return new();
        if (await prior.AnyAsync(m => m.State == "Pending" || m.State == "Blocked", ct)) return new(Error: "PRICE_DELIVERY_UNCONFIRMED");
        if (row.Status != "Approved") throw new BusinessException("PRICE_NOT_APPROVED", 409, new { status = row.Status });

        var title = $"Bảng giá đã duyệt {document.Code} · phiên bản {document.VersionNo}";
        var body = message ?? await DefaultNotice(row, document, title, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var entry = new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.PriceList, PriceListId = row.Id,
            Purpose = "PriceListOfficial", Party = party, ContentVersion = document.Version, Body = body, Subject = title,
            CreatedBy = actor.Id, CreatedAt = now, NextAttemptAt = now, Attempts = 1, State = "Sent", SentAt = now };
        if (party == "accounting")
        {
            var eventKey = $"price:official:{row.Id}:{document.Version}";
            body += "\n" + string.Join("\n", document.Lines.Select(l =>
                $"{l.ServiceName}{(l.AreaName == null ? "" : $" · {l.AreaName}")} · {l.UnitPrice:#,##0.##} / {l.Unit} · VAT {l.TaxRate:0.##}%"));
            entry.Body = body;
            var count = await db.Database.SqlQuery<int>($"SELECT qtkd.price_accounting_notice({row.Id},{eventKey},{body}) AS \"Value\"").SingleAsync(ct);
            entry.Recipient = "KTOAN"; entry.Channel = "Internal";
            entry.Payload = JsonSerializer.Serialize(new { document.Code, document.Version, document.Lines });
            if (count == 0)
            {
                entry.State = "Failed";
                entry.SentAt = null;
                logs.Add(entry);
                await db.SaveChangesAsync(ct);
                return new(Error: "ACCOUNTING_UNAVAILABLE");
            }
        }
        else
        {
            var contact = await OfficialContact(row, ct) ?? throw new BusinessException("PRICE_RESELECT_CONTACT", 409);
            entry.Recipient = contact.Email;
            entry.SourceId = contact.Id;
            entry.State = "Pending";
            entry.SentAt = null;
        }
        logs.Add(entry);
        await db.SaveChangesAsync(ct);
        return new(party == "customer" ? entry.Id : null);
    }

    private async Task<string> DefaultNotice(PriceRow row, PriceListView document, string title, CancellationToken ct)
    {
        var body = $"{title}. Áp dụng từ {document.EffectiveFrom:dd/MM/yyyy} đến {document.EffectiveTo:dd/MM/yyyy}.";
        if (row.SourceId is not Guid parent) return body;
        var oldCode = await Lists.Where(p => p.PriceListId == parent).Select(p => p.PriceListCode).SingleAsync(ct);
        return body + $" Bảng giá {oldCode} thôi áp dụng từ {document.EffectiveFrom:dd/MM/yyyy}.";
    }

    private async Task<CustomerContactPerson?> OfficialContact(PriceRow row, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.customer WHERE customer_id={row.CustomerId} FOR SHARE", ct);
        return await db.Set<CustomerContactPerson>().AsNoTracking().SingleOrDefaultAsync(c => c.CustomerId == row.CustomerId &&
            c.RemovedAt == null && c.Email != "" && (row.RecipientContactId != null ? c.Id == row.RecipientContactId : c.IsPrimary), ct);
    }

    public async Task<string?> DeliverReserved(PriceRow row, Actor actor, Guid attempt, CancellationToken ct)
    {
        var entry = await db.Set<MailOutbox>().SingleAsync(m => m.Id == attempt && m.PriceListId == row.Id && m.State == "Pending", ct);
        var document = await documents.GetAsync(actor, row.Code, ct);
        var contact = await OfficialContact(row, ct);
        string? error = null;
        if (document?.Version != entry.ContentVersion || row.Status != "Approved") error = "PRICE_CHANGED";
        else if (contact == null || entry.SourceId != contact.Id || !string.Equals(entry.Recipient, contact.Email, StringComparison.OrdinalIgnoreCase))
            error = "PRICE_RESELECT_CONTACT";
        if (error != null) entry.State = "Cancelled";
        else
        {
            var file = PriceDocx.Build(document!, clock.GetUtcNow().UtcDateTime.ToString("u"), official: true);
            try
            {
                await mail.Send(entry.Recipient, entry.Subject!, entry.Body, WebUtility.HtmlEncode(entry.Body), document!.Code + ".docx", file, ct);
                entry.State = "Sent";
                entry.SentAt = clock.GetUtcNow().UtcDateTime;
                logger.LogInformation("Official price email accepted for {PriceId}, receipt {ReceiptId}", row.Id, attempt);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Loss of the final SMTP reply needs reconciliation. Only a definite rejection permits another send.
                var rejected = ex is BusinessException { Code: "MAIL_NOT_CONFIGURED" } || ex is SmtpException smtp &&
                    ((int)smtp.StatusCode >= 400 || smtp.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused
                        or SocketError.HostNotFound or SocketError.HostUnreachable or SocketError.NetworkUnreachable });
                entry.State = rejected ? "Failed" : "Blocked";
                error = rejected ? "PRICE_DELIVERY_FAILED" : "PRICE_DELIVERY_UNCONFIRMED";
                logger.LogWarning("Official price email {ReceiptId} for {PriceId}: {State} ({Type})", attempt, row.Id, entry.State, ex.GetType().Name);
            }
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Official price email receipt {ReceiptId} for {PriceId} could not be saved ({Type}); reconciliation required",
                attempt, row.Id, ex.GetBaseException().GetType().Name);
            throw new BusinessException("PRICE_DELIVERY_UNCONFIRMED", 409);
        }
        return error;
    }

    public async Task ApplyAfterDelivery(Guid id, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT qtkd.apply_price_version({id},(clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date)", ct);
        }
        catch (Exception ex) when ((ex is Npgsql.NpgsqlException or TimeoutException) && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Price application deferred for {PriceId}; committed delivery receipts retained ({Type})", id, ex.GetType().Name);
            throw new BusinessException("PRICE_APPLICATION_PENDING", 503);
        }
    }

    private async Task DeliverStatusNotices(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await db.Set<MailOutbox>().AsNoTracking().Where(m => (m.Purpose == "PriceListEffective" ||
                m.Purpose == "PriceListSuperseded" || m.Purpose == "PriceListExpired" || m.Purpose == PriceListRepository.CancellationNotice) && (m.State == "Pending" || m.State == "Failed")
                && m.NextAttemptAt <= now).OrderBy(m => m.NextAttemptAt).Select(m => m.Id).Take(40).ToListAsync(ct);
        foreach (var id in due)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var entry = (await db.Set<MailOutbox>().Where(m => m.Id == id).ForUpdate().ToListAsync(ct)).Single();
            if (entry.State == "Sent" || entry.NextAttemptAt > now) continue;
            var owner = await (from list in Lists join contract in db.Contracts on list.ContractId equals contract.ContractId
                               where list.PriceListId == entry.PriceListId select contract.CustomerId).SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.customer WHERE customer_id={owner} FOR SHARE", ct);
            var people = db.Set<CustomerContactPerson>().Where(c => c.CustomerId == owner && c.RemovedAt == null && c.Email != "");
            var contact = await people.Where(c => c.Id == entry.SourceId || c.IsPrimary)
                .OrderByDescending(c => c.Id == entry.SourceId).FirstOrDefaultAsync(ct);
            try
            {
                if (contact == null) throw new BusinessException("PRICE_RESELECT_CONTACT", 409);
                entry.Recipient = contact.Email; entry.SourceId = contact.Id;
                await mail.Send(entry.Recipient, entry.Subject!, entry.Body, WebUtility.HtmlEncode(entry.Body), "", [], ct);
                entry.State = "Sent"; entry.SentAt = clock.GetUtcNow().UtcDateTime;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                entry.State = "Failed";
                entry.NextAttemptAt = now.AddMinutes(Math.Min(60, 1 << Math.Min(entry.Attempts, 6)));
                logger.LogWarning("Price status notice {Id} will retry after {Failure}", id, e.GetType().Name);
            }
            entry.Attempts++;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
    }
}
