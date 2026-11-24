using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-01 request. Dates are yyyy-MM-dd strings like the other contract requests.</summary>
public sealed class CreatePriceList
{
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

/// <summary>Autosave of a price list that may still be incomplete; every field is optional.</summary>
public sealed class AutosavePriceList
{
    public string? Code { get; set; }
    public int? BaseVersion { get; set; }
    public string? EffectiveFrom { get; set; }
    public string? EffectiveTo { get; set; }
    public List<PriceLineInput>? Lines { get; set; }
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

public sealed record PriceContractItem(Guid ItemId, Guid ServiceId, string ServiceCode, string ServiceName, string DefaultUnit,
    bool RequiresArea, Guid? AreaId, string? AreaCode, string? AreaName, bool AreaActive);

public sealed record PriceListLineView(Guid ServiceId, string ServiceName, Guid? AreaId, string? AreaName, string? Unit, decimal? UnitPrice, decimal TaxRate);

public sealed record PriceListView(Guid Id, string Code, string ContractCode, string ContractTitle, DateOnly ContractStart, DateOnly ContractEnd, string CustomerCode, string CustomerName, int VersionNo, PriceListStatus Status,
    DateOnly? EffectiveFrom, DateOnly? EffectiveTo, string CreatedByName, DateTime CreatedAt, IReadOnlyList<PriceListLineView> Lines,
    int Version = 1, DateTime? UpdatedAt = null, Guid? ParentId = null, Guid OwnerId = default, Guid? AppendixId = null,
    PriceListCancellation? Cancellation = null);

/// <param name="NoticeState">State of the customer notice; null when the customer never received the list.</param>
public sealed record PriceListCancellation(string By, DateTime At, string Reason, string? NoticeState = null);

public sealed record NewPriceLine(PriceContractItem Item, string Unit, decimal UnitPrice, decimal TaxRate);

/// <summary>A line of an autosaved price list; unit and price may still be empty.</summary>
public sealed record WorkingPriceLine(PriceContractItem Item, string? Unit, decimal? UnitPrice, decimal TaxRate);
