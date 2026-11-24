using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.customer</summary>
public sealed class Customer
{
    public string CustomerCode { get; set; } = "";
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    // Tax code, address and representative are null only while IsDraft; drafts are hidden from every other query.
    public string TaxCode { get; set; } = "";
    public string Address { get; set; } = "";
    public string LegalRepresentative { get; set; } = "";
    public bool IsDraft { get; set; }
    /// <summary>Unsaved edit forms per user: { userId: { form: { baseVersion, savedAt, values } } }.</summary>
    public string EditDrafts { get; set; } = "{}";
    public string? ContactName { get; set; }
    public string? ContactTitle { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? CustomerGroup { get; set; }
    public string? InterestedServices { get; set; }
    public string[] ServiceGroups { get; set; } = [];
    public DateTime? CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? ProfileUpdatedAt { get; set; }
    public ActiveStatus Status { get; set; }
    public Guid AccountManagerId { get; set; }
    public int Version { get; set; }
    public DateTime? CustomerUpdatedAt { get; set; }
    public int FlowRevision { get; set; }
    // Most recent suspend/reactivate decision (customer_status_decision was folded in). Older ones live in audit_log.
    public Guid? StatusDecisionId { get; set; }
    public CustomerDecisionType? StatusDecisionType { get; set; }
    public string? StatusReason { get; set; }
    public string? StatusBasis { get; set; }
    public string? StatusFollowUpPlan { get; set; }
    public Guid? StatusConfirmedBy { get; set; }
    public DateTime? StatusDecidedAt { get; set; }
    public string? StatusReviewMetadata { get; set; }
}
