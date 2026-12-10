namespace QTKD.Application.Features.Customers;

public sealed record ContractCustomerItem(string Code, string Name, string TaxCode, string Status, int Contracts);
public sealed record ContractCustomerPage(ContractCustomerItem[] Items, int Total, int Page, int Size);
public sealed record ContractCustomerView(string Code, string Name, string TaxCode, string Address, string Representative,
    string Status, string? SuspensionReason, DateTime? SuspendedAt);
public sealed record CustomerContractItem(string Code, string Title, DateOnly Start, DateOnly End, string Status, int Appendices);
/// <summary>Status is a contract status name; from and to are yyyy-MM-dd and select contracts whose term overlaps them.</summary>
public sealed class CustomerContractQuery
{
    public string? Status { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
}
public sealed record CustomerContractList(CustomerContractItem[] Items);
public sealed record CustomerAppendixItem(string Code, string Title, string[] AdjustmentTypes, DateOnly EffectiveFrom,
    DateOnly? ApplicableUntil, string Status);
public sealed record CustomerAppendixList(string ContractCode, CustomerAppendixItem[] Items);
public sealed record SupplementRequest(string? ContractCode, string? AppendixCode, string? Content);
public sealed record SupplementRequestResult(string DocumentCode, DateTime RequestedAt);
