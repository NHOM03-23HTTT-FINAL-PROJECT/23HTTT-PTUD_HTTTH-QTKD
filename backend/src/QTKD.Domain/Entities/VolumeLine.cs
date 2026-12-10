using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.volume_line</summary>
public sealed class VolumeLine
{
    public Guid VolumeLineId { get; set; }
    public Guid VolumePeriodId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid? AreaId { get; set; }
    public decimal Quantity { get; set; }
    public string? RecordCode { get; set; }
    public string PublicCode { get; set; } = null!;
    public string? Unit { get; set; }
    public DateTime? PerformedAt { get; set; }
    public string? SourceKind { get; set; }
    public string? SourceKey { get; set; }
    public Guid? AreaSourceId { get; set; }
    public int? AreaSourceRevision { get; set; }
    public Guid? RecordedBy { get; set; }
    public DateTime? RecordedAt { get; set; }
    public string? ConfirmationStatus { get; set; }
    public Guid? ConfirmedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public int? Version { get; set; }
    public string? AreaCodeSnapshot { get; set; }
    public string? AreaNameSnapshot { get; set; }
}
