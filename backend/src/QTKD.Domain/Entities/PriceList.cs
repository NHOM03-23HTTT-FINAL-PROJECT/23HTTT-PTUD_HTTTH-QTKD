using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.price_list</summary>
public sealed class PriceList
{
    public Guid PriceListId { get; set; }
    public Guid ContractId { get; set; }
    public int Version { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly EffectiveTo { get; set; }
    public PriceListStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
}
