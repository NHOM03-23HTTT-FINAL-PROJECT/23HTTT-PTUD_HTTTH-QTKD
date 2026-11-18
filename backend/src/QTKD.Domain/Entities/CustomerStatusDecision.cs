using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.customer_status_decision</summary>
public sealed class CustomerStatusDecision
{
    public Guid DecisionId { get; set; }
    public Guid CustomerId { get; set; }
    public CustomerDecisionType DecisionType { get; set; }
    public string Reason { get; set; } = "";
    public string? Basis { get; set; }
    public string? FollowUpPlan { get; set; }
    public Guid ConfirmedBy { get; set; }
    public DateTime DecidedAt { get; set; }
    public string? ReviewMetadata { get; set; }
}
