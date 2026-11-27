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
    Task<CustomerRecord?> Find(CustomerActor viewer, string code, bool forUpdate, CancellationToken ct);
    Task<CustomerRecord?> Find(CustomerActor viewer, Guid id, CancellationToken ct);
    Task<(CustomerRecord[] Items, int Total)> Search(CustomerActor viewer, string term, string status, string sort, int page, int size, CancellationToken ct);
    Task<CustomerAuditRecord[]> History(Guid customer, CancellationToken ct);
    Task<CustomerDecision[]> Decisions(Guid customer, CancellationToken ct);
    Task<CustomerRecentDecision[]> RecentDecisions(CustomerActor viewer, int size, CancellationToken ct);
    Task<CustomerInsert> Insert(CustomerActor actor, CustomerValues values, CancellationToken ct);
    Task Update(Guid customer, CustomerValues values, CancellationToken ct);
    /// <summary>Creates or overwrites the owner's Draft customer; a stale base version is rejected.</summary>
    Task<(string Code, int Version)> SaveDraft(CustomerActor owner, string? code, int? baseVersion, CustomerDraftValues values, CancellationToken ct);
    Task<CustomerDraftRecord?> FindDraft(Guid owner, CancellationToken ct);
    Task DeleteDraft(Guid owner, string code, CancellationToken ct);
    /// <summary>Turns the owner's Draft into a saved customer; a taken tax code is returned as the duplicate.</summary>
    Task<CustomerInsert> CompleteDraft(CustomerActor owner, string code, int baseVersion, CustomerValues values, CancellationToken ct);
    /// <summary>The user's unsaved edit forms of one customer as a JSON object keyed by form.</summary>
    Task<string> EditDrafts(Guid customer, Guid user, CancellationToken ct);
    Task SaveEditDraft(Guid customer, Guid user, string form, string payload, CancellationToken ct);
    Task ClearEditDraft(Guid customer, Guid user, string form, CancellationToken ct);
    Task<ContactPerson[]> Contacts(Guid customer, CancellationToken ct);
    Task SavePerson(Guid customer, Guid id, ContactValues values, bool insert, CancellationToken ct);
    Task RemovePerson(Guid customer, Guid id, CancellationToken ct);
    Task SetPrimary(Guid customer, Guid id, CancellationToken ct);
    Task TouchDirectory(Guid customer, CancellationToken ct);
    Task ChangeTax(Guid customer, string taxCode, CancellationToken ct);
    Task SetStatus(Guid customer, string status, CancellationToken ct);
    Task<Guid> AddDecision(Guid customer, Guid actor, string action, string reason, string? basis, string? plan, string metadata, CancellationToken ct);
    Task<CustomerSuspensionSnapshot> SuspensionSnapshot(Guid customer, Guid actor, bool forConfirmation, CancellationToken ct);
    /// <summary>Queues one message per department, keyed by department name or code.</summary>
    Task AddStatusNotifications(Guid decision, IReadOnlyDictionary<string, string> messages, CancellationToken ct);
    Task Audit(CustomerAuditEntry entry, CancellationToken ct);
    /// <summary>Coordination requests and replies, newest state per request; filtered by customer and/or department code.</summary>
    Task<CustomerCoordination[]> Coordinations(Guid? customer, string? department, CancellationToken ct);
    Task AddCoordination(Guid actor, CustomerCoordination value, bool isReply, CancellationToken ct);
    /// <summary>Department code and name of an active user who may act, of any department; null otherwise.</summary>
    Task<(string Department, string Name)?> ActiveDepartment(Guid user, CancellationToken ct);
}
