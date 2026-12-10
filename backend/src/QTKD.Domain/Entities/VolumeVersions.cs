namespace QTKD.Domain.Entities;

public sealed class VolumeLineVersion
{
    public Guid VolumeLineId { get; set; }
    public int Version { get; set; }
    public string? BeforeData { get; set; }
    public string AfterData { get; set; } = "";
    public string? Reason { get; set; }
    public Guid AttachmentId { get; set; }
    public Guid ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
    public Guid? UnlockId { get; set; }
}

public sealed class VolumePeriodVersion
{
    public Guid VolumePeriodVersionId { get; set; }
    public Guid VolumePeriodId { get; set; }
    public int Revision { get; set; }
    public string Snapshot { get; set; } = "";
    public Guid LockedBy { get; set; }
    public DateTime LockedAt { get; set; }
}
