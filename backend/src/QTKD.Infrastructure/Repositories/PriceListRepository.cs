using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using UserAccount = QTKD.Domain.Identity.UserAccount;

namespace QTKD.Infrastructure.Repositories;

/// <summary>SYS-PRC-01 data access. Contract scope mirrors the appendix repository: staff see their own contracts, managers their department's.</summary>
public sealed class PriceListRepository(QtkdDbContext db, TimeProvider clock) : IPriceListRepository
{
    private static readonly PriceListStatus[] Ended = [PriceListStatus.Cancelled, PriceListStatus.Superseded, PriceListStatus.Expired];

    private IQueryable<Contract> Scoped(Actor actor)
    {
        var source = db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract);
        return actor.Role switch
        {
            "SalesStaff" => source.Where(c => c.OwnerId == actor.Id),
            "SalesManager" when actor.ManagedDepartmentId is Guid department => source.Where(c => c.OwningDepartmentId == department),
            _ => source.Where(c => false)
        };
    }

    public async Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct) =>
        await (from c in Scoped(actor).Where(c => c.ContractCode == contractCode)
               join u in db.Set<Customer>().AsNoTracking() on c.CustomerId equals u.CustomerId
               select new PriceContract(c.ContractId, c.ContractCode, c.Title, u.CustomerId, u.CustomerCode, u.CustomerName,
                   u.Status == ActiveStatus.Suspended, c.Status.ToString(), c.StartDate, c.EndDate))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct) =>
        await (from i in db.Set<ContractItem>().AsNoTracking().Where(i => i.ContractId == contractId)
               join s in db.Set<Service>().AsNoTracking() on i.ServiceId equals s.ServiceId
               join a in db.Set<Area>().AsNoTracking() on i.AreaId equals a.AreaId into areas
               from a in areas.DefaultIfEmpty()
               orderby s.ServiceName, a.AreaName
               select new PriceContractItem(i.ItemId, s.ServiceId, s.ServiceCode, s.ServiceName, s.Unit, s.RequiresArea,
                   i.AreaId, a.AreaCode, a.AreaName, a == null || a.Status == ActiveStatus.Active))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct)
    {
        var ids = await db.Set<PriceList>().AsNoTracking()
            .Where(p => p.ContractId == contractId && !Ended.Contains(p.Status)).Select(p => p.PriceListId).ToListAsync(ct);
        return await Load(db.Set<PriceList>().AsNoTracking().Where(p => ids.Contains(p.PriceListId)), ct);
    }

    public async Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct)
    {
        var contracts = Scoped(actor);
        var query = db.Set<PriceList>().AsNoTracking().Where(p => p.PriceListCode == code && contracts.Any(c => c.ContractId == p.ContractId));
        return (await Load(query, ct)).SingleOrDefault();
    }

    private async Task<IReadOnlyList<PriceListView>> Load(IQueryable<PriceList> lists, CancellationToken ct)
    {
        var heads = await (from p in lists
                           join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
                           join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId
                           join u in db.Set<UserAccount>().AsNoTracking() on p.CreatedBy equals u.UserId
                           orderby p.CreatedAt
                           select new { p.PriceListId, p.PriceListCode, c.ContractCode, ContractTitle = c.Title, ContractStart = c.StartDate, ContractEnd = c.EndDate, cu.CustomerCode, cu.CustomerName, p.VersionNo, p.Status,
                               p.EffectiveFrom, p.EffectiveTo, u.FullName, p.CreatedAt }).ToListAsync(ct);
        var ids = heads.Select(h => h.PriceListId).ToList();
        var lines = await (from l in db.Set<PriceListLine>().AsNoTracking().Where(l => ids.Contains(l.PriceListId))
                           join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                           join a in db.Set<Area>().AsNoTracking() on l.AreaId equals a.AreaId into areas
                           from a in areas.DefaultIfEmpty()
                           orderby s.ServiceName, a.AreaName
                           select new { l.PriceListId, View = new PriceListLineView(l.ServiceId, s.ServiceName, l.AreaId, a.AreaName, l.Unit, l.UnitPrice, l.TaxRate) })
            .ToListAsync(ct);
        return heads.Select(h => new PriceListView(h.PriceListId, h.PriceListCode, h.ContractCode, h.ContractTitle, h.ContractStart, h.ContractEnd, h.CustomerCode, h.CustomerName, h.VersionNo, h.Status,
            h.EffectiveFrom, h.EffectiveTo, h.FullName, h.CreatedAt, lines.Where(l => l.PriceListId == h.PriceListId).Select(l => l.View).ToList())).ToList();
    }

    public async Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        Func<Task> validate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Same lock key family as the database overlap guard, so concurrent drafts for one contract are serialized.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"price-draft:" + contractId}, 0))", ct);
        await validate();
        var code = (await db.Database.SqlQuery<string>(
            $"SELECT 'BG-' || lpad(nextval('qtkd.price_list_code_seq')::text, 6, '0') AS \"Value\"").ToListAsync(ct)).Single();
        var now = clock.GetUtcNow().UtcDateTime;
        var list = new PriceList
        {
            PriceListId = Guid.NewGuid(), PriceListCode = code, ContractId = contractId, VersionNo = 1, Version = 1,
            EffectiveFrom = from, EffectiveTo = to, Status = PriceListStatus.Draft,
            CreatedBy = actor.Id, OwnerId = actor.Id, CreatedAt = now, UpdatedAt = now
        };
        db.Add(list);
        foreach (var l in lines)
            db.Add(new PriceListLine
            {
                LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractItemId = l.Item.ItemId, ContractId = contractId,
                ServiceId = l.Item.ServiceId, AreaId = l.Item.AreaId, Unit = l.Unit, UnitPrice = l.UnitPrice, TaxRate = l.TaxRate
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return code;
    }
}
