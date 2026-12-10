using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.reconciliation</summary>
public sealed class Reconciliation
{
    public Guid ReconciliationId { get; set; }
    public Guid StatementId { get; set; }
    public Guid? VolumeConfirmedBy { get; set; }
    public DateTime? VolumeConfirmedAt { get; set; }
    public string? DiscrepancyNote { get; set; }
    public DateTime? SentToCustomerAt { get; set; }
    public CustomerResult? CustomerResult { get; set; }
    public string? CustomerFeedback { get; set; }
    public Guid? ReconciledBy { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? PriceConfirmedAt { get; set; }
    public string? PriceMismatchNote { get; set; }
    /// <summary>Pending, Confirmed or Discrepancy.</summary>
    public string? VolumeStatus { get; set; }
    public Guid? VolumeRequestedBy { get; set; }
    public DateTime? VolumeRequestedAt { get; set; }
    /// <summary>Locked volume revision the request was sent for.</summary>
    public int? VolumeRevision { get; set; }
    public List<Guid> DiscrepancyLineIds { get; set; } = [];
    /// <summary>Who confirmed the prices or recorded a price mismatch.</summary>
    public Guid? PriceCheckedBy { get; set; }
    public DateTime? PriceMismatchAt { get; set; }
    public string? CustomerContactName { get; set; }
    public string? CustomerEmail { get; set; }
    public Guid? CustomerResultBy { get; set; }
    public DateTime? CustomerResultAt { get; set; }
    public string? ReconcileNote { get; set; }
}
