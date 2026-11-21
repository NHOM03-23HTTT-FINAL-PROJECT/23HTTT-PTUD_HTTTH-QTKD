using QTKD.Domain.Customers;
using QTKD.Domain.Identity;

namespace QTKD.Application.Common.Interfaces;

public interface ICustomerTransaction : IAsyncDisposable
{
    Task Commit(CancellationToken ct);
}

public interface ICustomerRepository
{
    Task<ICustomerTransaction> Begin(CancellationToken ct, bool repeatableRead = false);
    Task<DateTime> Now(CancellationToken ct);
    Task<CustomerActor?> Actor(Guid id, CancellationToken ct);
    Task<CustomerActor?> AuthorizeMutation(Guid id, Guid session, string permission, bool exclusive, CancellationToken ct);
    Task<bool> SessionValid(Guid id, Guid session, CancellationToken ct);
    Task<bool> HasPermission(UserRole role, string permission, CancellationToken ct);
    Task LockRequest(Guid actor, string operation, string key, CancellationToken ct);
    Task<CustomerReceipt?> Receipt(Guid actor, string operation, string key, CancellationToken ct);
    Task SaveReceipt(Guid actor, string operation, string key, string hash, Guid customer, string response, CancellationToken ct);
    Task<CustomerRecord?> Find(Guid department, string code, bool forUpdate, CancellationToken ct);
    Task<CustomerRecord?> Find(Guid department, Guid id, CancellationToken ct);
    Task<(CustomerRecord[] Items, int Total)> Search(Guid department, string term, string status, string sort, int page, int size, CancellationToken ct);
    Task<CustomerAuditRecord[]> History(Guid customer, CancellationToken ct);
    Task<CustomerDecision[]> Decisions(Guid customer, CancellationToken ct);
    Task<CustomerRecentDecision[]> RecentDecisions(Guid department, int size, CancellationToken ct);
    Task<CustomerInsert> Insert(CustomerActor actor, CustomerValues values, CancellationToken ct);
    Task Update(Guid customer, CustomerValues values, CancellationToken ct);
    Task<ContactPerson[]> Contacts(Guid customer, CancellationToken ct);
    Task SavePerson(Guid customer, Guid id, ContactValues values, bool insert, CancellationToken ct);
    Task RemovePerson(Guid customer, Guid id, CancellationToken ct);
    Task SetPrimary(Guid customer, Guid id, CancellationToken ct);
    Task TouchDirectory(Guid customer, CancellationToken ct);
    Task ChangeTax(Guid customer, string taxCode, CancellationToken ct);
    Task SetStatus(Guid customer, string status, CancellationToken ct);
    Task<Guid> AddDecision(Guid customer, Guid actor, string action, string reason, string? basis, string? plan, string metadata, CancellationToken ct);
    Task<CustomerSuspensionSnapshot> SuspensionSnapshot(Guid customer, Guid actor, bool forConfirmation, CancellationToken ct);
    Task AddStatusNotifications(Guid decision, string[] departments, CancellationToken ct);
    Task Audit(CustomerAuditEntry entry, CancellationToken ct);
}
