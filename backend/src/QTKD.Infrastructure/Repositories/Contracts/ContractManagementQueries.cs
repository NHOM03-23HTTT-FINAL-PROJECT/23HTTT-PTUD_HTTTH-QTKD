using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using QTKD.Infrastructure.Persistence;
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
            ContractTypes = await visible.Select(c => c.ContractType).Distinct().OrderBy(t => t).ToListAsync(ct),
            Owners = (await Users.Where(u => visible.Any(c => c.OwnerId == u.UserId)).OrderBy(u => u.FullName)
                .Select(u => new { u.UserId, u.FullName }).ToListAsync(ct)).Select(u => new ContractOwner(u.UserId, u.FullName)).ToList()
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
            else if (query.Status == "expiring")
                source = source.Where(c => c.Status == ContractStatus.Active && c.DocumentType == ContractDocumentType.Contract);
            else if (query.Status == "needs-action")
                source = source.Where(c => c.Status == ContractStatus.Draft || c.Status == ContractStatus.RevisionRequested);
            else
            {
                var status = Enum.Parse<ContractStatus>(query.Status.Replace("-", ""), true);
                source = source.Where(c => c.Status == status);
            }
        }
        if (query.Statuses.Length > 0)
        {
            var selected = query.Statuses.Where(status => status is not ("in-progress" or "later-step" or "needs-action"))
                .Select(status => Enum.Parse<ContractStatus>(status.Replace("-", ""), true)).ToList();
            if (query.Statuses.Contains("in-progress")) selected.AddRange([ContractStatus.Submitted, ContractStatus.UnderReview]);
            if (query.Statuses.Contains("needs-action")) selected.AddRange([ContractStatus.Draft, ContractStatus.RevisionRequested]);
            var includesLaterSteps = query.Statuses.Contains("later-step");
            source = source.Where(c => selected.Contains(c.Status) || includesLaterSteps &&
                (c.Status == ContractStatus.Submitted || c.Status == ContractStatus.UnderReview) &&
                Rounds.Any(r => r.ContractId == c.ContractId && r.Result == ApprovalResult.Running &&
                    Steps.Any(step => step.RoundId == r.RoundId && step.StepOrder == 1 && step.StepStatus == ApprovalStepStatus.Completed)));
        }
        if (query.OwnerIds.Length > 0) source = source.Where(c => query.OwnerIds.Contains(c.OwnerId));
        if (query.ContractTypes.Length > 0) source = source.Where(c => query.ContractTypes.Contains(c.ContractType));
        if (query.AreaCodes.Length > 0) source = source.Where(c => Items.Any(i => i.ContractId == c.ContractId &&
            Areas.Any(a => a.AreaId == i.AreaId && query.AreaCodes.Contains(a.AreaCode))));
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
                                                db.Set<AuditLog>().Any(l => l.EntityType == "Contract" && l.EntityId == a.ContractId && l.Action == "CONTRACT_EXPIRED" && (l.StatusBefore == "Signed" || l.StatusBefore == "Active"))))
                                       select d.NewContractEndDate).Max() ?? originalEnd
                    let plannedEnd = db.Set<AppendixDetails>().Where(d => d.ContractId == c.ContractId).Select(d => d.NewContractEndDate).SingleOrDefault()
                    select new { Contract = c, End = c.DocumentType == ContractDocumentType.Appendix ?
                        db.Set<AppendixDetails>().Where(d => d.ContractId == c.ContractId).Select(d => d.ApplicableUntil).SingleOrDefault() ??
                            (plannedEnd != null && plannedEnd > extendedEnd ? plannedEnd.Value : extendedEnd) : extendedEnd };
        // Cùng ngưỡng 30 ngày với thẻ "Sắp hết hạn" trên trang làm việc của nhân viên kinh doanh.
        var expiring = query.Status == "expiring";
        if (expiring) timed = timed.Where(c => c.End >= today && c.End <= today.AddDays(ContractQuery.ExpiryThresholdDays));
        if (query.EffectiveFrom is DateOnly from) timed = timed.Where(c => c.End >= from);
        if (query.EffectiveTo is DateOnly to) timed = timed.Where(c => c.Contract.StartDate <= to);
        var renewable = from t in timed
                        select new
                        {
                            t.Contract,
                            t.End,
                            Renewal = !expiring ? null :
                                db.Set<AppendixDetails>().Any(d => d.NewContractEndDate > t.End && db.Contracts.Any(a =>
                                    a.ContractId == d.ContractId && a.ParentContractId == t.Contract.ContractId && a.Status != ContractStatus.Cancelled &&
                                    a.Status != ContractStatus.Rejected && a.Status != ContractStatus.Expired)) ? RenewalState.AppendixInProgress :
                                t.End > t.Contract.EndDate ? RenewalState.Renewed :
                                db.Set<ContractNonRenewal>().Any(n => n.ContractId == t.Contract.ContractId && n.SupersededAt == null) ? RenewalState.NotRenewed :
                                db.Set<RenewalProposal>().Any(p => p.ContractId == t.Contract.ContractId && p.Status == RenewalProposalStatus.Approved) ? RenewalState.Approved :
                                db.Set<RenewalProposal>().Any(p => p.ContractId == t.Contract.ContractId && RenewalProposalStatus.Open.Contains(p.Status)) ? RenewalState.Proposing :
                                RenewalState.None
                        };
        if (expiring && query.RenewalStatus == RenewalState.None)
            renewable = renewable.Where(t => RenewalState.WithoutAppendix.Contains(t.Renewal));
        else if (expiring && !string.IsNullOrEmpty(query.RenewalStatus)) renewable = renewable.Where(t => t.Renewal == query.RenewalStatus);
        if (expiring && query.RenewalStatuses.Length > 0)
        {
            var states = query.RenewalStatuses.Contains(RenewalState.None)
                ? query.RenewalStatuses.Concat(RenewalState.WithoutAppendix).Distinct().ToArray() : query.RenewalStatuses;
            renewable = renewable.Where(t => states.Contains(t.Renewal!));
        }
        var total = await renewable.CountAsync(ct);
        var results = from t in renewable
                          let c = t.Contract
                          join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                          join owner in Users on c.OwnerId equals owner.UserId
                          select new { t, c, customer, owner };
        var ordered = query.Sort switch
        {
            "code" => SortBy(results, row => row.c.ContractCode),
            "title" => SortBy(results, row => row.c.Title),
            "documentType" => SortBy(results, row => row.c.DocumentType),
            "customer" => SortBy(results, row => row.customer.CustomerName),
            "period" => SortBy(results, row => row.c.StartDate),
            "days" => SortBy(results, row => row.t.End),
            "status" => SortBy(results, row => row.c.Status),
            "renewal" => SortBy(results, row => row.t.Renewal),
            "owner" => SortBy(results, row => row.owner.FullName),
            _ => results.OrderBy(row => expiring ? row.t.End : today).ThenByDescending(row => row.c.UpdatedAt)
        };
        IOrderedQueryable<T> SortBy<T, TKey>(IQueryable<T> source, Expression<Func<T, TKey>> key) =>
            query.Descending ? source.OrderByDescending(key) : source.OrderBy(key);
        var window = ordered.ThenBy(row => row.c.ContractId).Skip((query.Page - 1) * query.Size).Take(query.Size);
        var page = await (from row in window
                          let t = row.t
                          let c = row.c
                          let customer = row.customer
                          let owner = row.owner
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
                                           select s.StepName).FirstOrDefault(),
                              RenewalStatus = t.Renewal
                          }).ToListAsync(ct);
        var ids = page.Select(c => c.Id).ToArray();
        var areas = await (from i in Items
                           join a in Areas on i.AreaId equals a.AreaId
                           where ids.Contains(i.ContractId)
                           select new { i.ContractId, a.AreaCode }).ToListAsync(ct);
        foreach (var item in page)
        {
            item.AreaCodes = areas.Where(a => a.ContractId == item.Id).Select(a => a.AreaCode).Distinct().ToArray();
            if (expiring) item.DaysRemaining = item.EffectiveTo.DayNumber - today.DayNumber;
        }
        return new ContractPage { Total = total, Items = page };
    }

    public async Task<ContractRecord?> LockAsync(Actor actor, string code, CancellationToken ct)
    {
        var id = await Scoped(actor).Where(c => c.ContractCode == code).Select(c => (Guid?)c.ContractId).SingleOrDefaultAsync(ct);
        if (id == null)
            return null;
        await db.Contracts.Where(c => c.ContractId == id.Value).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        return await FindAsync(actor, code, ct);
    }

    public async Task<ContractReferences> LockReferencesAsync(Actor actor, ContractDraft draft, CancellationToken ct)
    {
        await db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, shared: true, ct);
        var customerId = await AvailableCustomers(actor).Where(c => c.CustomerCode == draft.CustomerCode).Select(c => (Guid?)c.CustomerId).SingleOrDefaultAsync(ct);
        var customers = customerId is { } id
            ? await db.Set<Customer>().AsNoTracking().Where(c => c.CustomerId == id).Select(CustomerData).ForShare().ToListAsync(ct)
            : new List<ContractCustomer>();
        var result = new ContractReferences { Customer = customers.SingleOrDefault() };
        var services = new List<ContractCatalogService>();
        foreach (var item in draft.Services.OrderBy(s => s.ServiceCode, StringComparer.Ordinal))
        {
            var rows = await db.Set<Service>().AsNoTracking().Where(s => s.ServiceCode == item.ServiceCode).ForShare().ToListAsync(ct);
            services.AddRange(rows.Select(ServiceData.Compile()));
            if (string.IsNullOrWhiteSpace(item.AreaCode) || result.AreaChains.ContainsKey(item.AreaCode))
                continue;
            var areas = await AreaChains.LockAsync(db, item.AreaCode, ct);
            result.AreaChains[item.AreaCode] = areas.Select(AreaData.Compile()).ToArray();
        }
        result.Services = services;
        return result;
    }
}
