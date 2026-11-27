using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.price_list. Mirrors contract naming: Version = content version, VersionNo = number in the parent chain.</summary>
public sealed class PriceList
{
    public Guid PriceListId { get; set; }
    public string PriceListCode { get; set; } = "";
    public Guid ContractId { get; set; }
    public int VersionNo { get; set; } = 1;
    public int Version { get; set; } = 1;
    public Guid? RecipientContactId { get; set; }
    public Guid? ParentPriceListId { get; set; }
    public string? AdjustmentReason { get; set; }
    public Guid? AppendixContractId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public PriceListStatus Status { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid OwnerId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? AppliedAt { get; set; }
    public DateOnly? AppliedFrom { get; set; }
    public DateOnly? AppliedTo { get; set; }
}
