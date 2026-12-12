namespace QTKD.Domain.Entities;

/// <summary>Accounting's check of a volume line performed after a customer was suspended, against the confirmed handling plan.</summary>
public class BillingLineMark
{
    public Guid MarkId { get; set; }
    public Guid CustomerId { get; set; }
    public int SuspensionNo { get; set; }
    public Guid VolumeLineId { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid MarkedBy { get; set; }
    public DateTime MarkedAt { get; set; }
}
