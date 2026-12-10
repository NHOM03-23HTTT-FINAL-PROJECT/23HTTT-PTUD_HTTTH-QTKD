using System.Text.Json;

namespace QTKD.Application.Features.Customers;

/// <summary>Raw query of the customer history. Dates are yyyy-MM-dd in Vietnam time, both inclusive.</summary>
public sealed class CustomerHistoryQuery
{
    public string? From { get; init; }
    public string? To { get; init; }
    public Guid? ActorId { get; init; }
    public string? Action { get; init; }
    public int? Page { get; init; }
    public int? Size { get; init; }
}

public sealed record CustomerHistoryEntry(Guid Id, string Action, string Label, Guid? ActorId, string By, DateTime At,
    string? StatusBefore, string? StatusAfter, string? Reason, CustomerChange[]? Changes);
public sealed record CustomerHistoryActor(Guid Id, string Name);
public sealed record CustomerHistoryPage(string CustomerCode, string CustomerName, string CustomerStatus,
    CustomerHistoryEntry[] Items, int Total, int Page, int Size, CustomerHistoryActor[] Actors);
public sealed record CustomerHistoryDetail(CustomerHistoryEntry Entry, JsonElement? Before, JsonElement? After);
