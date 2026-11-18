using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.volume_line</summary>
public sealed class VolumeLine
{
    public Guid VolumeLineId { get; set; }
    public Guid VolumePeriodId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid AreaId { get; set; }
    public decimal Quantity { get; set; }
}
