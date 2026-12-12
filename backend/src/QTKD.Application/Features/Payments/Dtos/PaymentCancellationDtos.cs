namespace QTKD.Application.Features.Payments;

public sealed record PaymentStatementQuery(string? Q, string? Status, string? Period, int? Page, int? Size, string[]? Statuses = null, string? Sort = null, bool Descending = false);

public sealed record PaymentStatementItem(Guid Id, string Code, string ContractCode, string CustomerName, string BillingPeriod, decimal TotalAmount,
    string Status, DateTime CreatedAt, DateTime? IssuedAt, bool PendingCancellation);

public sealed record PaymentStatementPage(PaymentStatementItem[] Items, int Total, int Page, int Size);

public sealed record CancellationRequestItem(Guid Id, string Reason, string Status, string RequestedBy, DateTime RequestedAt,
    string? DecidedBy, string? Comment, DateTime? DecidedAt);

public sealed record RunningStepItem(string StepName, string? Assignee, string Status);

public sealed record RunningSigningItem(string Status, DateTime SentAt, string CustomerSignerName, DateTime? CompanySignedAt);

/// <summary>A statement with its cancellation requests, where it stands in approval or signing, and what the current user may do.</summary>
public sealed record PaymentStatementDetail(PaymentStatementItem Statement, CancellationRequestItem[] Requests, RunningStepItem? RunningStep,
    RunningSigningItem? RunningSigning, DateTime? SentToCustomerAt, bool CanRequestCancellation, bool CanDecide);

public sealed record PendingCancellationItem(Guid RequestId, PaymentStatementItem Statement, string Reason, string RequestedBy, DateTime RequestedAt);

public sealed record CancelStatementRequest(string? Reason);

public sealed record CancellationDecisionRequest(bool Approve, string? Comment);

public sealed record CancellationRequestCreated(Guid RequestId);
