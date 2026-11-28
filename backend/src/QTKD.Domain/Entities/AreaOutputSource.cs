namespace QTKD.Domain.Entities;

/// <summary>One signed handover revision for a line of area output.</summary>
public sealed class AreaOutputSource
{
    public Guid SourceId { get; set; }
    public int Revision { get; set; }
    public string Reference { get; set; } = null!;
    public Guid ContractId { get; set; }
    public string BillingPeriod { get; set; } = null!;
    public Guid AreaId { get; set; }
    public string AreaCode { get; set; } = null!;
    public string AreaName { get; set; } = null!;
    public Guid ServiceId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = null!;
    public DateTime PerformedAt { get; set; }
    public Guid ConfirmedBy { get; set; }
    public DateTime ConfirmedAt { get; set; }
    public string EvidenceName { get; set; } = null!;
    public string EvidenceKey { get; set; } = null!;
    public long EvidenceSize { get; set; }
    public string? Reason { get; set; }
}
