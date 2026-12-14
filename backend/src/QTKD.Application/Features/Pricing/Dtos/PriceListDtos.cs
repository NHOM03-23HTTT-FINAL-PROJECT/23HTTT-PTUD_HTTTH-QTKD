using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-01 request. Dates are yyyy-MM-dd strings like the other contract requests.</summary>
public sealed class CreatePriceList
{
    public bool PreserveFormDraft { get; set; }
    public string EffectiveFrom { get; set; } = "";
    public string EffectiveTo { get; set; } = "";
    public List<PriceLineInput> Lines { get; set; } = [];
}

public sealed class CreateAppendixPriceList
{
    public string SourceCode { get; set; } = "";
    public string EffectiveFrom { get; set; } = "";
    public string EffectiveTo { get; set; } = "";
    public List<PriceLineInput> Lines { get; set; } = [];
}

public sealed class UpdatePriceList
{
    public int BaseVersion { get; set; }
    public string EffectiveFrom { get; set; } = "";
    public string EffectiveTo { get; set; } = "";
    public List<PriceLineInput> Lines { get; set; } = [];
    public string? Reason { get; set; }
}

public sealed class CancelPriceList
{
    public int BaseVersion { get; set; }
    public string? Reason { get; set; }
}

public sealed class PriceLineInput
{
    public Guid ServiceId { get; set; }
    public Guid? AreaId { get; set; }
    public string Unit { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; }
}

public sealed record PriceContract(Guid Id, string Code, string Title, Guid CustomerId, string CustomerCode, string CustomerName,
    bool CustomerSuspended, string Status, DateOnly StartDate, DateOnly EndDate);

/// <summary>A service/area pair an appendix adds or removes, with the catalog data needed to price it.</summary>
public sealed record PriceAppendixChange(string Operation, Guid ServiceId, string ServiceName, string Unit, Guid? AreaId, string? AreaName);

/// <summary>An appendix a price list can be drafted with.</summary>
public sealed record PriceAppendix(Guid Id, string Code, string Title, string Status, Guid OwnerId, Guid ParentId, string ParentCode,
    DateOnly EffectiveFrom, DateOnly? ApplicableUntil, string Reason, IReadOnlyList<PriceAppendixChange> Changes);

public sealed record PriceContractItem(Guid ItemId, Guid ServiceId, string ServiceCode, string ServiceName, string DefaultUnit,
    bool RequiresArea, Guid? AreaId, string? AreaCode, string? AreaName, bool AreaActive);

public sealed record PriceListLineView(Guid ServiceId, string ServiceName, Guid? AreaId, string? AreaName, string Unit, decimal UnitPrice, decimal TaxRate);

public sealed record PriceListView(Guid Id, string Code, string ContractCode, string ContractTitle, DateOnly ContractStart, DateOnly ContractEnd, string CustomerCode, string CustomerName, int VersionNo, PriceListStatus Status,
    DateOnly EffectiveFrom, DateOnly EffectiveTo, string CreatedByName, DateTime CreatedAt, IReadOnlyList<PriceListLineView> Lines,
    int Version = 1, DateTime? UpdatedAt = null, Guid? ParentId = null, Guid OwnerId = default, Guid? AppendixId = null,
    PriceListCancellation? Cancellation = null, bool WithContract = false, string? AppendixCode = null);

/// <param name="NoticeState">State of the customer notice; null when the customer never received the list.</param>
public sealed record PriceListCancellation(string By, DateTime At, string Reason, string? NoticeState = null);

public sealed record NewPriceLine(PriceContractItem Item, string Unit, decimal UnitPrice, decimal TaxRate);
