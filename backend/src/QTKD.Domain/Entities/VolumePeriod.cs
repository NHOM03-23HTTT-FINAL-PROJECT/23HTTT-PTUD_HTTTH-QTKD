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
}
