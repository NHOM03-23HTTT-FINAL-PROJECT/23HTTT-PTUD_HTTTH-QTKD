using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Prices;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class PriceRepository
{
    /// <summary>Overwrites the autosaved Draft version (creating it on the first save); no audit entry until it is completed.</summary>
    public async Task<Guid> SaveRevisionDraft(PriceRow source, PriceRow? working, RevisionDraftValues values, Guid actor, CancellationToken ct)
    {
        var version = working is null
            ? db.Add(new PriceList
            {
                PriceListId = Guid.NewGuid(), PriceListCode = await PriceListRepository.NextCode(db, ct), ContractId = source.ContractId,
                ParentPriceListId = source.Id, OwnerId = actor, CreatedBy = actor, Status = PriceListStatus.Draft, VersionNo = source.Version + 1
            }).Entity
            : await Lists.SingleAsync(p => p.PriceListId == working.Id, ct);
        version.EffectiveFrom = values.From;
        version.EffectiveTo = values.To;
        version.AppendixContractId = values.AppendixId;
        version.AdjustmentReason = null;

        var origin = working?.Id ?? source.Id;
        foreach (var line in await Lines.Where(l => l.PriceListId == origin).ToListAsync(ct))
        {
            var target = working is null ? db.Add(new PriceListLine
            {
                PriceListId = version.PriceListId, ContractItemId = line.ContractItemId, ContractId = line.ContractId,
                TaxRate = line.TaxRate, ServiceId = line.ServiceId, AreaId = line.AreaId, Unit = line.Unit
            }).Entity : line;
            target.UnitPrice = values.Rates.FirstOrDefault(r => r.ServiceId == line.ServiceId && r.AreaId == line.AreaId).Price;
        }
        await db.SaveChangesAsync(ct);
        return version.PriceListId;
    }

    public async Task<RevisionDraftView> RevisionDraft(PriceRow working, CancellationToken ct)
    {
        var p = await Lists.AsNoTracking().SingleAsync(x => x.PriceListId == working.Id, ct);
        var rates = await Lines.AsNoTracking().Where(l => l.PriceListId == working.Id)
            .Select(l => new { l.ServiceId, l.AreaId, l.UnitPrice }).ToListAsync(ct);
        var key = await db.Database.SqlQuery<string>($"SELECT qtkd.price_content_key({working.Id}) AS \"Value\"").SingleAsync(ct);
        return new(p.PriceListCode, key, p.AdjustmentReason, p.EffectiveFrom, p.EffectiveTo, p.AppendixContractId,
            rates.Select(r => new DraftRate(r.ServiceId, r.AreaId, r.UnitPrice?.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray(),
            p.UpdatedAt);
    }

    public async Task DeleteRevisionDraft(PriceRow working, CancellationToken ct)
    {
        if (await db.Set<MailOutbox>().AnyAsync(m => m.PriceListId == working.Id, ct) ||
            await db.Set<ApprovalRound>().AnyAsync(r => r.PriceListId == working.Id, ct))
            throw new BusinessException("PRICE_NOT_EDITABLE", 409);
        await Lines.Where(l => l.PriceListId == working.Id).ExecuteDeleteAsync(ct);
        await Lists.Where(p => p.PriceListId == working.Id && p.Status == PriceListStatus.Draft).ExecuteDeleteAsync(ct);
    }
}
