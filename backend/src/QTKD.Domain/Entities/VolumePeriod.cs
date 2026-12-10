using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.volume_period</summary>
public sealed class VolumePeriod
{
    public Guid VolumePeriodId { get; set; }
    public Guid ContractId { get; set; }
    public string BillingPeriod { get; set; } = "";
    public VolumeStatus Status { get; set; }
    public Guid? LockedBy { get; set; }
    public DateTime? LockedAt { get; set; }
    public int Revision { get; set; }
    public int? SubmittedRevision { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? ReturnReason { get; set; }
    public Guid? ActiveUnlockId { get; set; }
}
