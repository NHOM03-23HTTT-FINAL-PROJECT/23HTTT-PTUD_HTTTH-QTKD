using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.price_list_line</summary>
public sealed class PriceListLine
{
    public Guid LineId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid AreaId { get; set; }
    public decimal UnitPrice { get; set; }
    public string Unit { get; set; } = "";
}
