using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;

namespace QTKD.Infrastructure.Repositories;

public partial class ContractRepository : ICustomerContractLookupRepository
{
    public const string SupplementRequested = "SUPPLEMENT_REQUESTED";

    private IQueryable<Customer> LookupCustomers(Actor actor)
    {
        var contracts = Scoped(actor);
        return db.Set<Customer>().AsNoTracking().Where(c => contracts.Any(k => k.CustomerId == c.CustomerId));
    }

    public async Task<(LookupCustomerRow[] Items, int Total)> CustomersAsync(Actor actor, string term, int page, int size, CancellationToken ct, string[]? statuses = null, string? sort = null, bool descending = false)
    {
        var contracts = Scoped(actor);
        var customers = LookupCustomers(actor);
        if (term.Length > 0)
        {
            var c = Expression.Parameter(typeof(Customer), "c");
            Expression Contains(Expression value) => Expression.Call(value, nameof(string.Contains), Type.EmptyTypes, Expression.Constant(term));
            var predicate = Expression.OrElse(Contains(Expression.Call(Expression.Property(c, nameof(Customer.CustomerCode)), nameof(string.ToLower), Type.EmptyTypes)),
                Expression.OrElse(Contains(Expression.Property(c, nameof(Customer.TaxCode))),
                    Contains(CustomerRepository.Folded(Expression.Property(c, nameof(Customer.CustomerName))))));
            customers = customers.Where(Expression.Lambda<Func<Customer, bool>>(predicate, c));
        }
        if (statuses is { Length: > 0 } selected && selected.Contains("active") != selected.Contains("suspended"))
        {
            var status = selected.Contains("active") ? ActiveStatus.Active : ActiveStatus.Suspended;
            customers = customers.Where(c => c.Status == status);
        }
        var total = await customers.CountAsync(ct);
        var ordered = sort switch
        {
            "code" => Order(c => c.CustomerCode),
            "name" => Order(c => c.CustomerName),
            "tax" => Order(c => c.TaxCode),
            "contracts" => Order(c => contracts.Count(k => k.CustomerId == c.CustomerId)),
            "status" => Order(c => c.Status),
            _ => customers.OrderBy(c => c.CustomerCode),
        };
        IOrderedQueryable<Customer> Order<T>(Expression<Func<Customer, T>> key) => descending ? customers.OrderByDescending(key) : customers.OrderBy(key);
        var items = await ordered.ThenBy(c => c.CustomerCode).Skip((page - 1) * size).Take(size)
            .Select(c => new LookupCustomerRow(c.CustomerCode, c.CustomerName, c.TaxCode,
                c.Status == ActiveStatus.Active ? "Active" : "Suspended", contracts.Count(k => k.CustomerId == c.CustomerId)))
            .ToArrayAsync(ct);
        return (items, total);
    }

    public Task<LookupCustomer?> CustomerAsync(Actor actor, string code, CancellationToken ct) =>
        LookupCustomers(actor).Where(c => c.CustomerCode == code)
            .Select(c => new LookupCustomer(c.CustomerId, c.CustomerCode, c.CustomerName, c.TaxCode, c.Address, c.LegalRepresentative,
                c.Status == ActiveStatus.Active ? "Active" : "Suspended",
                c.Status == ActiveStatus.Suspended && c.StatusDecisionType == CustomerDecisionType.Suspend ? c.StatusReason : null,
                c.Status == ActiveStatus.Suspended && c.StatusDecisionType == CustomerDecisionType.Suspend ? c.StatusDecidedAt : null))
            .SingleOrDefaultAsync(ct);

    public Task<LookupContractRow[]> ContractsAsync(Actor actor, Guid customer, ContractPeriodFilter filter, CancellationToken ct)
    {
        var contracts = Scoped(actor).Where(k => k.CustomerId == customer);
        if (filter.Status is { } status) contracts = contracts.Where(k => k.Status == status);
        if (filter.From is { } from) contracts = contracts.Where(k => k.EndDate >= from);
        if (filter.To is { } to) contracts = contracts.Where(k => k.StartDate <= to);
        return ContractRows(contracts.OrderByDescending(k => k.StartDate).ThenByDescending(k => k.ContractCode)).ToArrayAsync(ct);
    }

    public Task<LookupContractRow?> ContractAsync(Actor actor, Guid customer, string contractCode, CancellationToken ct) =>
        ContractRows(Scoped(actor).Where(k => k.CustomerId == customer && k.ContractCode == contractCode)).SingleOrDefaultAsync(ct);

    public async Task<LookupAppendixRow[]> AppendicesAsync(Guid contract, CancellationToken ct) =>
        await (from a in Appendices(contract)
               join d in db.Set<AppendixDetails>().AsNoTracking() on a.ContractId equals d.ContractId
               orderby d.EffectiveFrom descending, a.ContractCode descending
               select new LookupAppendixRow(a.ContractCode, a.Title, d.AdjustmentTypes, d.EffectiveFrom, d.ApplicableUntil, a.Status))
            .ToArrayAsync(ct);

    public Task<LookupDocument?> AppendixAsync(Guid contract, string appendixCode, CancellationToken ct) =>
        Appendices(contract).Where(a => a.ContractCode == appendixCode)
            .Select(a => new LookupDocument(a.ContractId, a.ContractCode, a.Title, a.OwnerId)).SingleOrDefaultAsync(ct);

    public Task<LookupDocument> DocumentAsync(Guid contract, CancellationToken ct) =>
        db.Contracts.AsNoTracking().Where(c => c.ContractId == contract)
            .Select(c => new LookupDocument(c.ContractId, c.ContractCode, c.Title, c.OwnerId)).SingleAsync(ct);

    public async Task<DateTime> AddSupplementRequestAsync(Actor actor, LookupDocument document, string content, CancellationToken ct)
    {
        var now = await db.ClockTimestampAsync(ct);
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Contract", EntityId = document.Id, Action = SupplementRequested, ActorId = actor.Id,
            ActedAt = now, ValueAfter = JsonSerializer.Serialize(new { document.Code, content }, Web), Note = content,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = document.OwnerId, RecordType = RecordType.Contract, RecordId = document.Id,
            Content = NotificationKinds.SupplementRequest(document.Code, actor.Name, content), IsRead = false,
            SendStatus = SendStatus.Pending, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        return now;
    }

    // Draft appendices are still the owner's work in progress.
    private IQueryable<Contract> Appendices(Guid contract) => db.Contracts.AsNoTracking()
        .Where(a => a.DocumentType == ContractDocumentType.Appendix && a.ParentContractId == contract && a.Status != ContractStatus.Draft);

    private IQueryable<LookupContractRow> ContractRows(IQueryable<Contract> contracts) =>
        contracts.Select(k => new LookupContractRow(k.ContractId, k.ContractCode, k.Title, k.StartDate, k.EndDate, k.Status,
            db.Contracts.Count(a => a.DocumentType == ContractDocumentType.Appendix && a.ParentContractId == k.ContractId
                && a.Status != ContractStatus.Draft)));
}
