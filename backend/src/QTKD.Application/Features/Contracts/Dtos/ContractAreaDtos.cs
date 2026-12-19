namespace QTKD.Application.Features.Contracts;

/// <summary>Documents with services waiting for an area, and the active areas that offer each of those services.</summary>
public sealed record ContractAreaQueue(IReadOnlyList<ContractAreaDocument> Items, IReadOnlyList<ContractAreaOption> Areas);

public sealed record ContractAreaDocument(string Code, string DocumentType, string? ParentCode, string Title, string CustomerName,
    DateOnly EffectiveFrom, DateOnly EffectiveTo, string OwnerName, DateTime UpdatedAt, int Version, IReadOnlyList<ContractAreaItem> Services);

/// <summary>SuspendedArea: the assigned area that can no longer be used; null when none was assigned yet.</summary>
public sealed record ContractAreaItem(Guid ItemId, string ServiceCode, string ServiceName, string Unit, decimal? EstimatedQuantity, string? SuspendedArea);

public sealed record ContractAreaOption(string ServiceCode, string AreaCode, string AreaName);

public sealed class AssignContractAreas
{
    public int BaseVersion { get; set; }
    public ContractAreaAssignment[] Assignments { get; set; } = [];
}

public sealed class ContractAreaAssignment
{
    public Guid ItemId { get; set; }
    public string AreaCode { get; set; } = "";
}
