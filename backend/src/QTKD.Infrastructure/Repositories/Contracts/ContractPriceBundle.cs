using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>The price lists submitted with a contract or an appendix follow it through its approval round.</summary>
internal static class ContractPriceBundle
{
    private static readonly PriceListStatus[] Open = [PriceListStatus.Draft, PriceListStatus.RevisionRequested];

    /// <summary>Lists reviewed with the document: those of the contract itself, or those drafted with the appendix.</summary>
    internal static IQueryable<PriceList> Of(QtkdDbContext db, Guid documentId) =>
        db.Set<PriceList>().Where(p => p.AppendixContractId == documentId || p.ContractId == documentId && p.AppendixContractId == null);

    /// <summary>Sum of unit price x estimated quantity x (1 + tax) over the items, using the latest open line that prices the item (its own area first); null when no open list prices an item.</summary>
    public static async Task<decimal?> ValueAsync(QtkdDbContext db, Guid contractId, CancellationToken ct)
    {
        var priced = await (from l in db.Set<PriceListLine>().AsNoTracking()
                            join p in db.Set<PriceList>().AsNoTracking() on l.PriceListId equals p.PriceListId
                            join i in db.Set<ContractItem>().AsNoTracking() on new { p.ContractId, l.ServiceId } equals new { i.ContractId, i.ServiceId }
                            where p.ContractId == contractId && p.AppendixContractId == null && Open.Contains(p.Status) &&
                                (l.AreaId == null || l.AreaId == i.AreaId)
                            select new { i.ItemId, OwnArea = l.AreaId == i.AreaId, l.UnitPrice, l.TaxRate, i.EstimatedQuantity, p.EffectiveFrom, p.PriceListCode })
            .ToListAsync(ct);
        if (priced.Count == 0) return null;
        var total = priced.GroupBy(x => x.ItemId)
            .Select(g => g.OrderByDescending(x => x.OwnArea).ThenByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.PriceListCode).First())
            .Sum(x => (x.EstimatedQuantity ?? 0m) * x.UnitPrice * (1 + x.TaxRate / 100m));
        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Re-prices the contract of a price list from its open price lists; leaves the value alone when no open list prices an item or the contract is no longer editable.</summary>
    public static async Task RefreshValueAsync(QtkdDbContext db, Guid priceListId, CancellationToken ct)
    {
        var contractId = await db.Set<PriceList>().Where(p => p.PriceListId == priceListId).Select(p => p.ContractId).SingleAsync(ct);
        if (await ValueAsync(db, contractId, ct) is not decimal priced) return;
        await db.Contracts.Where(c => c.ContractId == contractId && c.DocumentType == ContractDocumentType.Contract &&
                (c.Status == ContractStatus.Draft || c.Status == ContractStatus.RevisionRequested))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ContractValue, priced), ct);
    }

    /// <summary>Moves the contract's open price lists to Submitted and returns their pinned content for the round snapshot.</summary>
    public static async Task<JsonArray> SubmitAsync(QtkdDbContext db, Guid contractId, CancellationToken ct)
    {
        var lists = await Of(db, contractId).AsNoTracking().Where(p => Open.Contains(p.Status))
            .OrderBy(p => p.PriceListCode).ToListAsync(ct);
        var ids = lists.Select(p => p.PriceListId).ToList();
        var lines = await (from l in db.Set<PriceListLine>().AsNoTracking().Where(l => ids.Contains(l.PriceListId))
                           join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                           join a in db.Set<Area>().AsNoTracking() on l.AreaId equals (Guid?)a.AreaId into areas
                           from a in areas.DefaultIfEmpty()
                           orderby s.ServiceName
                           select new { Line = l, s.ServiceName, AreaName = a == null ? null : a.AreaName }).ToListAsync(ct);
        await db.Set<PriceList>().Where(p => ids.Contains(p.PriceListId))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PriceListStatus.Submitted), ct);
        return new JsonArray(lists.Select(p => (JsonNode)new JsonObject
        {
            ["id"] = p.PriceListId.ToString(),
            ["code"] = p.PriceListCode,
            ["version"] = p.Version,
            ["effectiveFrom"] = p.EffectiveFrom.ToString("yyyy-MM-dd"),
            ["effectiveTo"] = p.EffectiveTo.ToString("yyyy-MM-dd"),
            ["lines"] = new JsonArray(lines.Where(l => l.Line.PriceListId == p.PriceListId).Select(l => (JsonNode)new JsonObject
            {
                ["contractItemId"] = l.Line.ContractItemId.ToString(),
                ["serviceId"] = l.Line.ServiceId.ToString(),
                ["areaId"] = l.Line.AreaId?.ToString(),
                ["service"] = l.ServiceName,
                ["area"] = l.AreaName,
                ["unit"] = l.Line.Unit,
                ["unitPrice"] = l.Line.UnitPrice,
                ["taxRate"] = l.Line.TaxRate
            }).ToArray())
        }).ToArray());
    }

    /// <summary>Pinned content of the lists signed with the document, shown on the signing page and in the signed file.</summary>
    public static async Task<object[]> SignedContentAsync(QtkdDbContext db, Guid documentId, CancellationToken ct)
    {
        var lists = await Of(db, documentId).AsNoTracking()
            .Where(p => p.Status == PriceListStatus.Submitted || p.Status == PriceListStatus.UnderReview || p.Status == PriceListStatus.Approved)
            .OrderBy(p => p.PriceListCode).ToListAsync(ct);
        var ids = lists.Select(p => p.PriceListId).ToList();
        var lines = await (from l in db.Set<PriceListLine>().AsNoTracking().Where(l => ids.Contains(l.PriceListId))
                           join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                           join a in db.Set<Area>().AsNoTracking() on l.AreaId equals (Guid?)a.AreaId into areas
                           from a in areas.DefaultIfEmpty()
                           orderby s.ServiceName
                           select new { l.PriceListId, Service = s.ServiceName, Area = a == null ? null : a.AreaName, l.Unit, l.UnitPrice, l.TaxRate })
            .ToListAsync(ct);
        return lists.Select(p => (object)new
        {
            Code = p.PriceListCode, p.VersionNo, p.EffectiveFrom, p.EffectiveTo,
            Lines = lines.Where(l => l.PriceListId == p.PriceListId).Select(l => new { l.Service, l.Area, l.Unit, l.UnitPrice, l.TaxRate }).ToArray()
        }).ToArray();
    }

    /// <summary>
    /// The customer read the approved lists on the signing page, so their signature is the official customer delivery;
    /// the chief accountant is notified at the same time. Both receipts let the lists take effect on their start date.
    /// Returns whether any list reached the chief accountant.
    /// </summary>
    public static async Task<bool> DeliverSignedAsync(QtkdDbContext db, Guid documentId, string documentCode, Guid sessionId,
        string customerEmail, Guid sender, DateTime now, CancellationToken ct)
    {
        var lists = await Of(db, documentId).AsNoTracking().Where(p => p.Status == PriceListStatus.Approved).ToListAsync(ct);
        if (lists.Count == 0) return false;
        var chiefs = await db.Set<UserAccount>().AsNoTracking()
            .Where(u => u.Role == UserRole.AccountingManager && u.Status == UserStatus.Active).Select(u => u.UserId).ToListAsync(ct);
        var notified = false;
        foreach (var list in lists)
        {
            var sent = db.Set<MailOutbox>().Where(m => m.PriceListId == list.PriceListId && m.ContentVersion == list.Version &&
                m.Purpose == "PriceListOfficial" && m.State == "Sent");
            var subject = $"Bảng giá đã duyệt {list.PriceListCode} · phiên bản {list.VersionNo}";
            var body = $"{subject}. Áp dụng từ {list.EffectiveFrom:dd/MM/yyyy} đến {list.EffectiveTo:dd/MM/yyyy}.";
            MailOutbox Receipt(string party, string recipient, string channel, string text) => new()
            {
                Id = Guid.NewGuid(), RecordType = DocumentRecordType.PriceList, PriceListId = list.PriceListId, Purpose = "PriceListOfficial",
                Party = party, Channel = channel, Recipient = recipient, ContentVersion = list.Version, Subject = subject, Body = text,
                CreatedBy = sender, CreatedAt = now, NextAttemptAt = now, Attempts = 1, State = "Sent", SentAt = now
            };
            // The customer signs through a bearer link: the log is not attributed to an internal user.
            void Log(string party, int recipients) => db.Add(new AuditLog
            {
                EntityType = "PriceList", EntityId = list.PriceListId, Action = "PRICE_OFFICIAL_SENT", ActedAt = now,
                ValueAfter = JsonSerializer.Serialize(new { party, document = documentCode, sessionId, list.Version, recipients, trigger = "customer-signed" })
            });
            if (!await sent.AnyAsync(m => m.Party == "customer", ct))
            {
                db.Add(Receipt("customer", customerEmail, "Email", body + " Khách hàng đã xem và ký cùng văn bản trên trang ký."));
                Log("customer", 1);
            }
            if (chiefs.Count == 0 || await sent.AnyAsync(m => m.Party == "accounting", ct)) continue;
            db.Add(Receipt("accounting", "TP_KTOAN", "Internal", body));
            Log("accounting", chiefs.Count);
            notified = true;
            var content = NotificationKinds.PriceListOfficialMessage(list.PriceListCode, list.VersionNo, documentCode, list.EffectiveFrom, list.EffectiveTo);
            foreach (var chief in chiefs)
                db.Notifications.Add(new Notification
                {
                    NotificationId = Guid.NewGuid(), RecipientId = chief, RecordType = RecordType.PriceList, RecordId = list.PriceListId,
                    Content = content, IsRead = false, SendStatus = SendStatus.Sent, CreatedAt = now,
                    SourceEventKey = $"price:official:{list.PriceListId}:{list.Version}"
                });
        }
        return notified;
    }

    /// <summary>Applies the contract's new approval status to its submitted price lists, in the order the database allows.</summary>
    public static async Task FollowAsync(QtkdDbContext db, Guid contractId, ContractStatus contract, DateTime now, CancellationToken ct)
    {
        var lists = Of(db, contractId);
        if (contract == ContractStatus.Draft)
        {
            await lists.Where(p => p.Status == PriceListStatus.Submitted)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PriceListStatus.Draft), ct);
            return;
        }

        PriceListStatus? final = contract switch
        {
            ContractStatus.Approved => PriceListStatus.Approved,
            ContractStatus.RevisionRequested => PriceListStatus.RevisionRequested,
            ContractStatus.Rejected => PriceListStatus.Rejected,
            _ => null
        };
        await lists.Where(p => p.Status == PriceListStatus.Submitted)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PriceListStatus.UnderReview), ct);
        if (final is not PriceListStatus target) return;
        await lists.Where(p => p.Status == PriceListStatus.UnderReview)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, target)
                .SetProperty(p => p.ApprovedAt, p => target == PriceListStatus.Approved ? now : p.ApprovedAt), ct);
    }
}
