using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.contract_item</summary>
public sealed class ContractItem
{
    public Guid ItemId { get; set; }
    public Guid ContractId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid? AreaId { get; set; }
    public string AreaNameSnapshot { get; set; } = "";
    public decimal? EstimatedQuantity { get; set; }
}
