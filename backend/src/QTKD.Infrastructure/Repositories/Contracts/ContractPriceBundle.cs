using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>The price lists submitted with a contract or an appendix follow it through its approval round.</summary>
internal static class ContractPriceBundle
{
    private static readonly PriceListStatus[] Open = [PriceListStatus.Draft, PriceListStatus.RevisionRequested];

    /// <summary>Lists reviewed with the document: those of the contract itself, or those drafted with the appendix.</summary>
    internal static IQueryable<PriceList> Of(QtkdDbContext db, Guid documentId) =>
        db.Set<PriceList>().Where(p => p.AppendixContractId == documentId || p.ContractId == documentId && p.AppendixContractId == null);

    /// <summary>Sum of unit price x estimated quantity x (1 + tax) over the items, using each item's line from the latest open price list; null when no open list prices an item.</summary>
    public static async Task<decimal?> ValueAsync(QtkdDbContext db, Guid contractId, CancellationToken ct)
    {
        var priced = await (from l in db.Set<PriceListLine>().AsNoTracking()
                            join p in db.Set<PriceList>().AsNoTracking() on l.PriceListId equals p.PriceListId
                            join i in db.Set<ContractItem>().AsNoTracking() on l.ContractItemId equals i.ItemId
                            where p.ContractId == contractId && p.AppendixContractId == null && Open.Contains(p.Status)
                            select new { l.ContractItemId, l.UnitPrice, l.TaxRate, i.EstimatedQuantity, p.EffectiveFrom, p.PriceListCode })
            .ToListAsync(ct);
        if (priced.Count == 0) return null;
        var total = priced.GroupBy(x => x.ContractItemId)
            .Select(g => g.OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.PriceListCode).First())
            .Sum(x => (x.EstimatedQuantity ?? 0m) * x.UnitPrice * (1 + x.TaxRate / 100m));
        return Math.Round(total, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Re-prices the contract of a price list from its open price lists; leaves the value alone when no open list prices an item.</summary>
    public static async Task RefreshValueAsync(QtkdDbContext db, Guid priceListId, CancellationToken ct)
    {
        var contractId = await db.Set<PriceList>().Where(p => p.PriceListId == priceListId).Select(p => p.ContractId).SingleAsync(ct);
        if (await ValueAsync(db, contractId, ct) is not decimal priced) return;
        await db.Contracts.Where(c => c.ContractId == contractId && c.DocumentType == ContractDocumentType.Contract)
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
