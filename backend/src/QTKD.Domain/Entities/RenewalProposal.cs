namespace QTKD.Domain.Entities;

/// <summary>qtkd.renewal_proposal</summary>
public sealed class RenewalProposal
{
    public Guid ProposalId { get; set; }
    public string ProposalCode { get; set; } = "";
    public Guid ContractId { get; set; }
    public Guid ProposedBy { get; set; }
    public string Status { get; set; } = RenewalProposalStatus.Draft;
    public DateOnly NewEndDate { get; set; }
    public bool AdjustPrice { get; set; }
    public bool AdjustTerms { get; set; }
    public string? AdjustmentNote { get; set; }
    public DateOnly DiscussedOn { get; set; }
    public string ContactName { get; set; } = "";
    public string DiscussionNote { get; set; } = "";
    public bool OverdueDebt { get; set; }
    public string? DebtNote { get; set; }
    public DateOnly? PaymentDueDate { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionComment { get; set; }
    public string? CloseReason { get; set; }
    public Guid? AppendixId { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int Version { get; set; }
}

public static class RenewalProposalStatus
{
    public const string Draft = "Draft";
    public const string PendingDecision = "PendingDecision";
    public const string AwaitingPayment = "AwaitingPayment";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Closed = "Closed";
    public const string Renewed = "Renewed";

    /// <summary>Statuses that block another proposal on the same contract.</summary>
    public static readonly string[] Open = [Draft, PendingDecision, AwaitingPayment, Approved];
}

/// <summary>qtkd.contract_non_renewal: one record per decision not to renew; a later submitted proposal supersedes it.</summary>
public sealed class ContractNonRenewal
{
    public Guid NonRenewalId { get; set; }
    public Guid ContractId { get; set; }
    public string Reason { get; set; } = "";
    public DateOnly? NoticeDate { get; set; }
    public string? Note { get; set; }
    public Guid? ProposalId { get; set; }
    public Guid RecordedBy { get; set; }
    public DateTime RecordedAt { get; set; }
    public DateTime? SupersededAt { get; set; }
}

public static class NonRenewalReason
{
    public const string CustomerDeclined = "CustomerDeclined";
    public const string Other = "Other";
    public const string ManagerRejected = "ManagerRejected";
}
