namespace QTKD.Application.Common.Interfaces;

public sealed record HistoryCustomer(Guid Id, string Code, string Name, string Status);
/// <summary>From is inclusive and To exclusive, both UTC.</summary>
public sealed record CustomerHistoryFilter(DateTime? From, DateTime? To, Guid? ActorId, string[] Actions, int Page, int Size);
public sealed record CustomerHistoryRow(Guid Id, string Action, Guid? ActorId, string? ActorName, DateTime At,
    string? StatusBefore, string? StatusAfter, string? ValueBefore, string? ValueAfter, string? Note);

public interface ICustomerHistoryRepository
{
    /// <summary>The customer when the user may see its history: any customer for the system admin, otherwise the sales scope.</summary>
    Task<HistoryCustomer?> FindVisible(Guid userId, string code, CancellationToken ct);
    Task<(CustomerHistoryRow[] Items, int Total)> List(Guid customer, CustomerHistoryFilter filter, CancellationToken ct);
    Task<(Guid Id, string Name)[]> Actors(Guid customer, string[] actions, CancellationToken ct);
    Task<CustomerHistoryRow?> Find(Guid customer, Guid id, string[] actions, CancellationToken ct);
}
