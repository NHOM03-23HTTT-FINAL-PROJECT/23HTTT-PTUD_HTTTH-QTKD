using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;

namespace QTKD.Infrastructure.Repositories;

public partial class ContractRepository
{
    private static readonly Expression<Func<Customer, ContractCustomer>> CustomerData = c => new ContractCustomer
    {
        Id = c.CustomerId,
        Code = c.CustomerCode,
        Name = c.CustomerName,
        TaxCode = c.TaxCode,
        Address = c.Address,
        Representative = c.LegalRepresentative,
        ContactName = c.ContactName,
        Phone = c.Phone,
        Email = c.Email,
        Active = c.Status == ActiveStatus.Active
    };

    private static readonly Expression<Func<Area, ContractArea>> AreaData = a => new ContractArea
    {
        Id = a.AreaId,
        ParentId = a.ParentAreaId,
        Code = a.AreaCode,
        Name = a.AreaName,
        Level = a.Level,
        Active = a.Status == AreaStatus.Active
    };

    private static readonly Expression<Func<Service, ContractCatalogService>> ServiceData = s => new ContractCatalogService
    {
        ServiceCode = s.ServiceCode,
        ServiceName = s.ServiceName,
        Unit = s.Unit,
        RequiresArea = s.RequiresArea
    };

    // Preserve the customer boundary when integrating main's EF contract repository.
    private IQueryable<Customer> AvailableCustomers(Actor actor) =>
        from c in db.Set<Customer>().AsNoTracking()
        join owner in Users on c.AccountManagerId equals owner.UserId
        from viewer in Users.Where(u => u.UserId == actor.Id && u.Status == QTKD.Domain.Identity.UserStatus.Active)
        join department in db.Set<Department>() on viewer.DepartmentId equals department.DepartmentId
        where department.Code == "KD" && owner.DepartmentId == viewer.DepartmentId && c.Status == ActiveStatus.Active
            && db.Set<RolePermission>().Any(p => p.Role == viewer.Role && p.PermissionCode == "customers.view")
        select c;

    public async Task<ContractCatalog> CatalogAsync(Actor actor, CancellationToken ct) => new()
    {
        Customers = await AvailableCustomers(actor).OrderBy(c => c.CustomerName).ThenBy(c => c.CustomerCode).Select(CustomerData).ToListAsync(ct),
        Areas = await Areas.OrderBy(a => a.HierarchyPath).Select(AreaData).ToListAsync(ct),
        Services = await Services.OrderBy(s => s.ServiceCode).Select(ServiceData).ToListAsync(ct)
    };

    public async Task<ContractFilters> FiltersAsync(Actor actor, CancellationToken ct)
    {
        var visible = Scoped(actor).Concat(Scoped(actor, ContractDocumentType.Appendix));
        return new ContractFilters
        {
            Areas = await Areas.Where(a => Items.Any(i => i.AreaId == a.AreaId && visible.Any(c => c.ContractId == i.ContractId)))
                .OrderBy(a => a.HierarchyPath).Select(AreaData).ToListAsync(ct),
            ContractTypes = await visible.Select(c => c.ContractType).Distinct().OrderBy(t => t).ToListAsync(ct)
        };
    }

    public async Task<ContractPage> ListAsync(Actor actor, ContractQuery query, CancellationToken ct)
    {
        var source = query.DocumentType == "all" ? Scoped(actor).Concat(Scoped(actor, ContractDocumentType.Appendix)) :
            Scoped(actor, query.DocumentType == "appendix" ? ContractDocumentType.Appendix : ContractDocumentType.Contract);
        if (!string.IsNullOrEmpty(query.CustomerCode))
            source = source.Where(c => db.Set<Customer>().Any(u => u.CustomerId == c.CustomerId && u.CustomerCode == query.CustomerCode));
        if (query.OwnerId is Guid ownerId) source = source.Where(c => c.OwnerId == ownerId);
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var pattern = "%" + query.Keyword.Trim() + "%";
            source = source.Where(c => EF.Functions.ILike(c.Title, pattern) || EF.Functions.ILike(c.ContractCode, pattern) ||
                db.Set<Customer>().Any(u => u.CustomerId == c.CustomerId && EF.Functions.ILike(u.CustomerName, pattern)));
        }
        if (!string.IsNullOrEmpty(query.Status))
        {
            if (query.Status == "in-progress")
                source = source.Where(c => c.Status == ContractStatus.Submitted || c.Status == ContractStatus.UnderReview);
            else if (query.Status == "later-step")
                // Sales review (step 1) is finished and the running round is waiting at Legal or Board.
                source = source.Where(c => (c.Status == ContractStatus.Submitted || c.Status == ContractStatus.UnderReview) &&
                    Rounds.Any(r => r.ContractId == c.ContractId && r.Result == ApprovalResult.Running &&
                        Steps.Any(s => s.RoundId == r.RoundId && s.StepOrder == 1 && s.StepStatus == ApprovalStepStatus.Completed)));
            else if (query.Status == "needs-action")
                source = source.Where(c => c.Status == ContractStatus.Draft || c.Status == ContractStatus.RevisionRequested);
            else
            {
                var status = Enum.Parse<ContractStatus>(query.Status.Replace("-", ""), true);
                source = source.Where(c => c.Status == status);
            }
        }
        if (!string.IsNullOrEmpty(query.ContractType))
            source = source.Where(c => c.ContractType == query.ContractType);
        if (!string.IsNullOrEmpty(query.AreaCode))
            source = source.Where(c => Items.Any(i => i.ContractId == c.ContractId && Areas.Any(a => a.AreaId == i.AreaId && a.AreaCode == query.AreaCode)));
        // "Theo dõi tiến độ" (SYS-CTR-11 A10): only records submitted at least once.
        if (query.View == "tracking")
            source = source.Where(c => Rounds.Any(r => r.ContractId == c.ContractId));

        var today = ContractCalendar.Today(clock ?? TimeProvider.System);
        var timed = from c in source
                    let originalEnd = c.ParentContractId == null ? c.EndDate : db.Contracts.Where(p => p.ContractId == c.ParentContractId).Select(p => p.EndDate).Single()
                    let extendedEnd = (from d in db.Set<AppendixDetails>()
                                       join a in db.Contracts on d.ContractId equals a.ContractId
                                       where a.ParentContractId == (c.ParentContractId ?? c.ContractId) && a.StartDate <= today &&
                                           (a.Status == ContractStatus.Signed || a.Status == ContractStatus.Active ||
                                            a.Status == ContractStatus.Expired && (db.Set<SigningSession>().Any(s => s.ContractId == a.ContractId && s.Status == SigningStatus.Succeeded) ||
                                                db.Set<AuditLog>().Any(l => l.EntityId == a.ContractId && l.Action == "CONTRACT_EXPIRED" && (l.StatusBefore == "Signed" || l.StatusBefore == "Active"))))
                                       select d.NewContractEndDate).Max() ?? originalEnd
                    let plannedEnd = db.Set<AppendixDetails>().Where(d => d.ContractId == c.ContractId).Select(d => d.NewContractEndDate).SingleOrDefault()
                    select new { Contract = c, End = c.DocumentType == ContractDocumentType.Appendix ?
                        db.Set<AppendixDetails>().Where(d => d.ContractId == c.ContractId).Select(d => d.ApplicableUntil).SingleOrDefault() ??
                            (plannedEnd != null && plannedEnd > extendedEnd ? plannedEnd.Value : extendedEnd) : extendedEnd };
        if (query.EffectiveFrom is DateOnly from) timed = timed.Where(c => c.End >= from);
        if (query.EffectiveTo is DateOnly to) timed = timed.Where(c => c.Contract.StartDate <= to);
        var total = await timed.CountAsync(ct);
        var page = await (from t in timed
                          let c = t.Contract
                          join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                          join owner in Users on c.OwnerId equals owner.UserId
                          orderby c.UpdatedAt descending, c.ContractId
                          select new ContractListItem
                          {
                              Id = c.ContractId,
                              DocumentType = c.DocumentType == ContractDocumentType.Appendix ? "appendix" : "contract",
                              ParentCode = db.Contracts.Where(p => p.ContractId == c.ParentContractId).Select(p => p.ContractCode).FirstOrDefault(),
                              OwnerId = c.OwnerId,
                              Code = c.ContractCode,
                              Title = c.Title,
                              ContractType = c.ContractType,
                              CustomerCode = customer.CustomerCode,
                              CustomerName = customer.CustomerName,
                              EffectiveFrom = c.StartDate,
                              EffectiveTo = t.End,
                              Value = c.ContractValue,
                              Status = c.Status.ToString(),
                              OwnerName = owner.FullName,
                              UpdatedAt = c.UpdatedAt,
                              StepLabel = (from r in Rounds
                                           where r.ContractId == c.ContractId && r.Result == ApprovalResult.Running
                                           from s in Steps
                                           where s.RoundId == r.RoundId && s.StepStatus != ApprovalStepStatus.Completed
                                           orderby s.StepOrder
                                           select s.StepName).FirstOrDefault()
                          }).Skip((query.Page - 1) * query.Size).Take(query.Size).ToListAsync(ct);
        var ids = page.Select(c => c.Id).ToArray();
        var areas = await (from i in Items
                           join a in Areas on i.AreaId equals a.AreaId
                           where ids.Contains(i.ContractId)
                           select new { i.ContractId, a.AreaCode }).ToListAsync(ct);
        foreach (var item in page)
            item.AreaCodes = areas.Where(a => a.ContractId == item.Id).Select(a => a.AreaCode).Distinct().ToArray();
        return new ContractPage { Total = total, Items = page };
    }

    public async Task<ContractRecord?> LockAsync(Actor actor, string code, CancellationToken ct)
    {
        var id = await Scoped(actor).Where(c => c.ContractCode == code).Select(c => (Guid?)c.ContractId).SingleOrDefaultAsync(ct);
        if (id == null)
            return null;
        await db.Contracts.FromSqlInterpolated($"SELECT * FROM qtkd.contract WHERE contract_id = {id.Value} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct);
        return await FindAsync(actor, code, ct);
    }

    public async Task<ContractReferences> LockReferencesAsync(Actor actor, ContractDraft draft, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(22023)", ct);
        var customerId = await AvailableCustomers(actor).Where(c => c.CustomerCode == draft.CustomerCode).Select(c => (Guid?)c.CustomerId).SingleOrDefaultAsync(ct);
        var customers = customerId is { } id
            ? await db.Set<Customer>().FromSqlInterpolated($"SELECT * FROM qtkd.customer WHERE customer_id = {id} FOR SHARE").AsNoTracking().Select(CustomerData).ToListAsync(ct)
            : new List<ContractCustomer>();
        var result = new ContractReferences { Customer = customers.SingleOrDefault() };
        var services = new List<ContractCatalogService>();
        foreach (var item in draft.Services.OrderBy(s => s.ServiceCode, StringComparer.Ordinal))
        {
            var rows = await db.Set<Service>().FromSqlInterpolated($"SELECT * FROM qtkd.service WHERE service_code = {item.ServiceCode} FOR SHARE")
                .AsNoTracking().ToListAsync(ct);
            services.AddRange(rows.Select(ServiceData.Compile()));
            if (string.IsNullOrWhiteSpace(item.AreaCode) || result.AreaChains.ContainsKey(item.AreaCode))
                continue;
            var areas = await db.Set<Area>().FromSqlInterpolated($"""
                WITH RECURSIVE chain AS (
                    SELECT area_id, parent_area_id FROM qtkd.area WHERE area_code = {item.AreaCode}
                    UNION
                    SELECT a.area_id, a.parent_area_id FROM qtkd.area a JOIN chain x ON a.area_id = x.parent_area_id
                )
                SELECT a.* FROM qtkd.area a JOIN chain x USING(area_id) ORDER BY a.area_id FOR SHARE OF a
                """).AsNoTracking().ToListAsync(ct);
            result.AreaChains[item.AreaCode] = areas.Select(AreaData.Compile()).ToArray();
        }
        result.Services = services;
        return result;
    }
}
