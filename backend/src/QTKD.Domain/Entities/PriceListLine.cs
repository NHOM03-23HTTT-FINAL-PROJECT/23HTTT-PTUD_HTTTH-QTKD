using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.price_list_line. ContractId, IsOpen and AppliedFrom/To are kept in sync with the price list by triggers.</summary>
public sealed class PriceListLine
{
    public Guid LineId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid ContractItemId { get; set; }
    public Guid ContractId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid? AreaId { get; set; }
    public decimal UnitPrice { get; set; }
    public string Unit { get; set; } = "";
    public decimal TaxRate { get; set; }
    public bool IsOpen { get; set; } = true;
    public DateOnly? AppliedFrom { get; set; }
    public DateOnly? AppliedTo { get; set; }
}
