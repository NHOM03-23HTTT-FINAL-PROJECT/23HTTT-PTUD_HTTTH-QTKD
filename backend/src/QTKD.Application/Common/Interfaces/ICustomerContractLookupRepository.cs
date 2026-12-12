using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Common.Interfaces;

public sealed record LookupCustomerRow(string Code, string Name, string TaxCode, string Status, int Contracts);
public sealed record LookupCustomer(Guid Id, string Code, string Name, string TaxCode, string Address, string Representative,
    string Status, string? StatusReason, DateTime? StatusSince);
public sealed record LookupContractRow(Guid Id, string Code, string Title, DateOnly Start, DateOnly End, ContractStatus Status, int Appendices);
public sealed record LookupAppendixRow(string Code, string Title, string AdjustmentTypes, DateOnly EffectiveFrom,
    DateOnly? ApplicableUntil, ContractStatus Status);
/// <summary>The contract, or one of its appendices, a supplement request is about.</summary>
public sealed record LookupDocument(Guid Id, string Code, string Title, Guid OwnerId);
public sealed record ContractPeriodFilter(ContractStatus? Status, DateOnly? From, DateOnly? To);

/// <summary>Customers, contracts and appendices reached through the actor's contract scope.</summary>
public interface ICustomerContractLookupRepository
{
    Task<(LookupCustomerRow[] Items, int Total)> CustomersAsync(Actor actor, string term, int page, int size, CancellationToken ct, string[]? statuses = null, string? sort = null, bool descending = false);
    Task<LookupCustomer?> CustomerAsync(Actor actor, string code, CancellationToken ct);
    Task<LookupContractRow[]> ContractsAsync(Actor actor, Guid customer, ContractPeriodFilter filter, CancellationToken ct);
    Task<LookupContractRow?> ContractAsync(Actor actor, Guid customer, string contractCode, CancellationToken ct);
    Task<LookupAppendixRow[]> AppendicesAsync(Guid contract, CancellationToken ct);
    Task<LookupDocument?> AppendixAsync(Guid contract, string appendixCode, CancellationToken ct);
    Task<LookupDocument> DocumentAsync(Guid contract, CancellationToken ct);
    /// <summary>Stores the request and notifies the document owner in one save.</summary>
    Task<DateTime> AddSupplementRequestAsync(Actor actor, LookupDocument document, string content, CancellationToken ct);
}
