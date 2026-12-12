namespace QTKD.Application.Features.Customers;

public sealed record BillingDossierCustomer(string Code, string Name, DateTime? SuspendedAt, string? Reason);

public sealed record BillingPlanItem(string Code, string Kind, string Department, string Option);

public sealed record BillingEvidence(Guid Id, string Name, long Size, DateTime UploadedAt);

public sealed record BillingLine(Guid Id, string? RecordCode, Guid ContractId, string ContractCode, string BillingPeriod, bool PeriodLocked,
    string ServiceName, string? Unit, decimal Quantity, DateTime? PerformedAt, string? AreaName, BillingEvidence[] Evidence,
    string? Mark, string? MarkNote, DateTime? MarkedAt);

/// <summary>A statement of the customer with the follow-up it needs: complete, approval, revision or replacement; none when closed.</summary>
public sealed record BillingStatement(Guid Id, string ContractCode, string BillingPeriod, decimal TotalAmount, string Status, DateTime CreatedAt,
    string? FollowUp);

public sealed record BillingDossier(Guid CustomerId, string Code, string Name, DateTime SuspendedAt, string? Reason, string? FollowUpPlan,
    BillingPlanItem[] Plan, BillingLine[] BeforeSuspension, BillingLine[] AfterSuspension, BillingStatement[] Statements);

public sealed record BillingLineMarkRequest(string? Mark, string? Note);
