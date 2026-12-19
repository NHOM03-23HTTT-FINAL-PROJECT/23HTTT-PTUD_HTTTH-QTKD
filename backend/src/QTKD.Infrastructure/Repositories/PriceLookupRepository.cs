using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using Area = QTKD.Domain.Entities.Area;

namespace QTKD.Infrastructure.Repositories;

public sealed class PriceLookupRepository(QtkdDbContext db, TimeProvider clock) : IPriceLookupRepository
{
    private IQueryable<PriceList> Lists => db.Set<PriceList>().AsNoTracking();
    private IQueryable<PriceListLine> Lines => db.Set<PriceListLine>().AsNoTracking();
    private IQueryable<ContractItem> Items => db.Set<ContractItem>().AsNoTracking();
    private IQueryable<ApprovalRound> Rounds => db.Set<ApprovalRound>().AsNoTracking();
    private IQueryable<ApprovalStep> Steps => db.Set<ApprovalStep>().AsNoTracking();
    private static bool IsAccounting(Actor actor) => actor.Role is "Accountant" or "AccountingManager";

    private IQueryable<Contract> Contracts(Actor actor, string? customer, string? contract)
    {
        var source = IsAccounting(actor) ? db.Contracts.AsNoTracking() : ContractReadScope.Query(db, actor);
        source = source.Where(c => c.DocumentType == ContractDocumentType.Contract);
        if (customer?.Trim().ToLowerInvariant() is { Length: > 0 } customerCode)
            source = source.Where(c => db.Set<Customer>().Any(u => u.CustomerId == c.CustomerId && u.CustomerCode.ToLower() == customerCode));
        if (contract?.Trim().ToLowerInvariant() is { Length: > 0 } contractCode)
            source = source.Where(c => c.ContractCode.ToLower() == contractCode);
        return source;
    }

    private IQueryable<PriceList> Visible(Actor actor, IQueryable<Contract> contracts)
    {
        var prices = Lists.Where(p => contracts.Any(c => c.ContractId == p.ContractId));
        if (IsAccounting(actor))
            return prices.Where(p => p.AppliedFrom != null && p.AppliedTo != null);
        if (actor.Role is "BoardMember" or "BoardChair")
        {
            var chair = actor.Role == "BoardChair" && actor.ManagedDepartmentId != null;
            return prices.Where(p => p.AppliedFrom != null && p.AppliedTo != null ||
                Rounds.Any(r => r.PriceListId == p.PriceListId && (Steps.Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id) ||
                    chair && r.Result == ApprovalResult.Running &&
                    Steps.Any(s => s.RoundId == r.RoundId && s.StepOrder == 1 && s.Decision == ApprovalDecision.Approve))));
        }
        return actor.IsSalesStaff ? prices.Where(p => p.OwnerId == actor.Id) : prices;
    }

    private IQueryable<PriceList> Group(IQueryable<PriceList> source, string? group) => group is null ? source :
        source.Where(p => Lines.Any(l => l.PriceListId == p.PriceListId) && !Items.Any(i => i.ContractId == p.ContractId &&
            !Lines.Any(l => l.PriceListId == p.PriceListId && l.ContractItemId == i.ItemId)));

    public async Task<PriceLookupOptions> Options(Actor actor, CancellationToken ct)
    {
        var contracts = Contracts(actor, null, null);
        if (IsAccounting(actor))
            contracts = contracts.Where(c => Lists.Any(p => p.ContractId == c.ContractId && p.AppliedFrom != null && p.AppliedTo != null));
        var items = Items.Where(i => contracts.Any(c => c.ContractId == i.ContractId));
        var services = await db.Set<Service>().AsNoTracking().Where(s => items.Any(i => i.ServiceId == s.ServiceId))
            .OrderBy(s => s.ServiceName).Select(s => new PriceLookupOption(s.ServiceId, s.ServiceName)).ToListAsync(ct);
        var areas = await db.Set<Area>().AsNoTracking().Where(a => items.Any(i => i.AreaId == a.AreaId))
            .OrderBy(a => a.AreaName).Select(a => new PriceLookupOption(a.AreaId, a.AreaName)).ToListAsync(ct);
        return new(services, areas);
    }

    public async Task<PriceLookupPage> List(Actor actor, PriceLookupFilter filter, CancellationToken ct)
    {
        var query = Group(Visible(actor, Contracts(actor, filter.Customer, filter.Contract)), filter.ServiceGroup);
        if (filter.ServiceId.HasValue || filter.AreaId.HasValue)
            query = query.Where(p => Lines.Any(l => l.PriceListId == p.PriceListId &&
                (filter.ServiceId == null || l.ServiceId == filter.ServiceId) && (filter.AreaId == null || l.AreaId == filter.AreaId)));
        if (filter.Status is { } status) query = query.Where(p => p.Status == status);
        if (filter.Search?.Trim().ToLower() is { Length: > 0 } term)
            query = query.Where(p => p.PriceListCode.ToLower().Contains(term) || db.Contracts.Any(c => c.ContractId == p.ContractId &&
                (c.ContractCode.ToLower().Contains(term) || db.Set<Customer>().Any(u => u.CustomerId == c.CustomerId &&
                    (u.CustomerCode.ToLower().Contains(term) || u.CustomerName.ToLower().Contains(term))))));
        if (filter.Statuses is { Length: > 0 } statuses) query = query.Where(p => statuses.Contains(p.Status));
        if (filter.ServiceIds is { Length: > 0 } serviceIds)
            query = query.Where(p => Lines.Any(l => l.PriceListId == p.PriceListId && serviceIds.Contains(l.ServiceId)));
        if (filter.AreaIds is { Length: > 0 } areaIds)
            query = query.Where(p => Lines.Any(l => l.PriceListId == p.PriceListId && l.AreaId != null && areaIds.Contains(l.AreaId.Value)));
        if (filter.From is { } start) query = query.Where(p => (p.AppliedTo ?? p.EffectiveTo) >= start);
        if (filter.To is { } end) query = query.Where(p => (p.AppliedFrom ?? p.EffectiveFrom) <= end);
        var count = await query.CountAsync(ct);
        var page = query.OrderByDescending(p => p.AppliedFrom ?? p.EffectiveFrom).ThenBy(p => p.PriceListId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize);
        return new(await Load(page, ct), count, filter.Page, filter.PageSize);
    }

    public async Task<PriceCoverageData> Coverage(Actor actor, PriceLookupFilter filter, DateOnly start, DateOnly end, CancellationToken ct)
    {
        var contracts = Contracts(actor, filter.Customer, filter.Contract);
        // Accounting can see only contract scope that has already become available through pricing.
        if (IsAccounting(actor))
            contracts = contracts.Where(c => Lists.Any(p => p.ContractId == c.ContractId && p.AppliedFrom != null && p.AppliedTo != null));
        var prices = Group(Visible(actor, contracts), filter.ServiceGroup);
        if (filter.Status is { } status) prices = prices.Where(p => p.Status == status);
        var scopes = await (from item in Items
                            join c in contracts on item.ContractId equals c.ContractId
                            join s in db.Set<Service>() on item.ServiceId equals s.ServiceId
                            join a in db.Set<Area>() on item.AreaId equals (Guid?)a.AreaId into areas
                            from a in areas.DefaultIfEmpty()
                            where (filter.ServiceId == null || item.ServiceId == filter.ServiceId) &&
                                (filter.AreaId == null || item.AreaId == filter.AreaId)
                            select new { c.ContractId, c.ContractCode, s.ServiceId, s.ServiceName, item.AreaId, a.AreaName })
            .Distinct().OrderBy(x => x.ContractCode).ThenBy(x => x.ServiceName).ThenBy(x => x.AreaName).ToListAsync(ct);
        var applied = await (from l in Lines
                             join p in prices on l.PriceListId equals p.PriceListId
                             join c in contracts on p.ContractId equals c.ContractId
                             join s in db.Set<Service>() on l.ServiceId equals s.ServiceId
                             join a in db.Set<Area>() on l.AreaId equals (Guid?)a.AreaId into areas
                             from a in areas.DefaultIfEmpty()
                             where (l.AppliedFrom ?? p.AppliedFrom) != null && (l.AppliedTo ?? p.AppliedTo) != null &&
                                 (l.AppliedTo ?? p.AppliedTo) >= start && (l.AppliedFrom ?? p.AppliedFrom) <= end &&
                                 (filter.ServiceId == null || l.ServiceId == filter.ServiceId) && (filter.AreaId == null || l.AreaId == filter.AreaId)
                             select new ApplicablePrice(new PriceScope(c.ContractId, c.ContractCode, s.ServiceId, s.ServiceName, l.AreaId, a.AreaName),
                                 p.PriceListCode, p.VersionNo, l.UnitPrice, l.TaxRate, l.Unit, (l.AppliedFrom ?? p.AppliedFrom)!.Value, (l.AppliedTo ?? p.AppliedTo)!.Value))
            .ToListAsync(ct);
        return new(scopes.Select(s => new PriceScope(s.ContractId, s.ContractCode, s.ServiceId, s.ServiceName, s.AreaId, s.AreaName))
            .Union(applied.Select(x => x.Scope)).ToArray(), applied);
    }

    public async Task<PriceVersionHistory> History(Actor actor, string code, CancellationToken ct)
    {
        var normalized = code.ToUpperInvariant();
        var scoped = Visible(actor, Contracts(actor, null, null));
        var start = (await Load(scoped.Where(p => p.PriceListCode == normalized), ct)).SingleOrDefault() ??
            throw new BusinessException("NOT_FOUND", 404);
        var contract = await Lists.Where(q => q.PriceListId == start.Id).Select(q => q.ContractId).SingleAsync(ct);
        var headers = await Lists.Where(p => p.ContractId == contract)
            .Select(p => new { p.PriceListId, p.ParentPriceListId }).ToDictionaryAsync(p => p.PriceListId, ct);
        var byParent = headers.Values.Where(p => p.ParentPriceListId.HasValue).ToLookup(p => p.ParentPriceListId!.Value);
        var ids = new HashSet<Guid>();
        var pending = new Queue<Guid>([start.Id]);
        while (pending.TryDequeue(out var id))
        {
            if (!ids.Add(id)) continue;
            if (headers.GetValueOrDefault(id)?.ParentPriceListId is Guid parent && headers.ContainsKey(parent)) pending.Enqueue(parent);
            foreach (var child in byParent[id]) pending.Enqueue(child.PriceListId);
        }
        var versions = await Load(scoped.Where(p => ids.Contains(p.PriceListId)).OrderBy(p => p.VersionNo).ThenBy(p => p.PriceListId), ct);
        var audit = await (from e in db.Set<AuditLog>().AsNoTracking()
                           join u in db.UserAccounts on e.ActorId equals (Guid?)u.UserId into employees
                           from u in employees.DefaultIfEmpty()
                           where e.EntityId == start.Id && (e.EntityType == "PriceList" || e.EntityType == "PriceListApproval")
                           select new PriceHistoryEvent(e.ActedAt, e.Action, u.FullName, e.StatusBefore, e.StatusAfter, e.Note)).ToListAsync(ct);
        var delivery = await (from m in db.Set<MailOutbox>().AsNoTracking()
                              join u in db.UserAccounts on m.CreatedBy equals (Guid?)u.UserId into employees
                              from u in employees.DefaultIfEmpty()
                              where m.PriceListId == start.Id
                              select new PriceHistoryEvent(m.SentAt ?? m.CreatedAt, m.Purpose, u.FullName, null, m.State, null)).ToListAsync(ct);
        var responses = await (from r in db.Set<CustomerResponse>().AsNoTracking()
                               join u in db.UserAccounts on r.RecordedBy equals u.UserId
                               where r.PriceListId == start.Id
                               select new PriceHistoryEvent(r.RecordedAt, "PRICE_CUSTOMER_RESPONSE", u.FullName, null, r.Result.ToString(), null))
            .ToListAsync(ct);
        var permitted = await db.Set<RolePermission>().AnyAsync(p => p.PermissionCode == "payments.view" &&
            db.UserAccounts.Any(u => u.UserId == actor.Id && u.Role == p.Role), ct);
        var linked = permitted
            ? await PaymentWorkflowRepository.Visible(db, actor, clock.GetUtcNow().UtcDateTime).Where(p => p.PriceListId == start.Id)
                .OrderByDescending(p => p.CreatedAt).Select(p => new { p.StatementId, p.Code, p.BillingPeriod, p.Status }).ToListAsync(ct)
            : [];
        return new(start, versions, audit.Concat(delivery).Concat(responses).OrderByDescending(e => e.At).ToArray(),
            linked.Select(p => new PricePaymentReference(p.StatementId, p.Code, p.BillingPeriod, p.Status)).ToArray());
    }

    private async Task<IReadOnlyList<PriceLookupSummary>> Load(IQueryable<PriceList> query, CancellationToken ct)
    {
        // Materialize the ordered heads first so page order is preserved across the line lookup.
        var headers = await query.ToListAsync(ct);
        var ids = headers.Select(p => p.PriceListId).ToArray();
        var contracts = headers.Select(p => p.ContractId).Distinct().ToArray();
        var accounts = await (from c in db.Contracts.AsNoTracking()
                              join u in db.Set<Customer>() on c.CustomerId equals u.CustomerId
                              where contracts.Contains(c.ContractId) select new { c.ContractId, c.ContractCode, u.CustomerCode })
            .ToDictionaryAsync(c => c.ContractId, ct);
        var lines = (await (from l in Lines
                           join s in db.Set<Service>() on l.ServiceId equals s.ServiceId
                           join a in db.Set<Area>() on l.AreaId equals (Guid?)a.AreaId into areas
                           from a in areas.DefaultIfEmpty()
                           where ids.Contains(l.PriceListId)
                           orderby s.ServiceName, a.AreaName, l.LineId
                           select new { l.PriceListId, Line = new PriceLookupLine(l.ServiceId, s.ServiceName,
                               l.AreaId, a.AreaName, l.Unit, l.UnitPrice, l.TaxRate, l.AppliedFrom, l.AppliedTo) }).ToListAsync(ct))
            .ToLookup(l => l.PriceListId, l => l.Line);
        return headers.Select(p =>
        {
            var account = accounts[p.ContractId];
            return new PriceLookupSummary(p.PriceListId, p.PriceListCode, account.CustomerCode, account.ContractCode,
                p.VersionNo, p.Status, p.EffectiveFrom, p.EffectiveTo, p.AppliedFrom, p.AppliedTo, p.ParentPriceListId, lines[p.PriceListId].Select(l => l with { AppliedFrom = l.AppliedFrom ?? p.AppliedFrom,
                    AppliedTo = l.AppliedTo ?? p.AppliedTo }).ToArray());
        }).ToArray();
    }
}
