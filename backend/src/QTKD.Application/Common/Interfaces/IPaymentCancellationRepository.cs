using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Common.Interfaces;

public sealed record PaymentStatementFilter(PaymentStatus? Status, string Term, string? Period, int Page, int Size, PaymentStatus[]? Statuses = null, string? Sort = null, bool Descending = false,
    Guid? Accountant = null);

public sealed record PaymentStatementRow(Guid Id, string ContractCode, string CustomerName, string BillingPeriod, decimal TotalAmount,
    PaymentStatus Status, DateTime CreatedAt, DateTime? IssuedAt, bool PendingCancellation, bool PendingRevision, DateTime? SentToCustomerAt);

public sealed record CancellationRequestRow(Guid Id, string Reason, ChangeRequestStatus Status, string RequestedBy, DateTime RequestedAt,
    string? DecidedBy, string? Comment, DateTime? DecidedAt);

public sealed record PendingCancellationRow(Guid RequestId, PaymentStatementRow Statement, string Reason, string RequestedBy, DateTime RequestedAt);

public sealed record RunningStepRow(string StepName, string? Assignee, ApprovalStepStatus Status);

public sealed record RunningSigningRow(SigningStatus Status, DateTime SentAt, string CustomerSignerName, DateTime? CompanySignedAt);

public interface IPaymentCancellationRepository
{
    Task<(PaymentStatementRow[] Items, int Total)> SearchAsync(PaymentStatementFilter filter, CancellationToken ct);
    Task<PaymentStatementRow?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>True when the accountant created the statement or holds a step of its latest approval round.</summary>
    Task<bool> InScopeAsync(Guid accountantId, Guid id, CancellationToken ct);

    /// <summary>True when the user's role currently holds the permission; grants can be revoked independently of the role.</summary>
    Task<bool> HasPermissionAsync(Guid user, string permission, CancellationToken ct);
    Task<CancellationRequestRow[]> RequestsAsync(Guid id, CancellationToken ct);
    Task<PendingCancellationRow[]> PendingAsync(CancellationToken ct);
    Task<RunningStepRow?> RunningStepAsync(Guid id, CancellationToken ct);
    Task<RunningSigningRow?> RunningSigningAsync(Guid id, CancellationToken ct);

    /// <summary>True while the statement has a pending cancellation request; approving, signing and issuing must wait for the decision.</summary>
    Task<bool> HasPendingCancellationAsync(Guid id, CancellationToken ct);

    /// <summary>Records a pending request and queues the board notification; null when the state changed or another request is pending.
    /// With <paramref name="scopedAccountant"/> the accountant's scope is checked again under the row lock.</summary>
    Task<Guid?> RequestAsync(Actor actor, Guid id, PaymentStatus[] from, string code, string reason, CancellationToken ct, Guid? scopedAccountant = null);

    /// <summary>Decides a pending request; approving also ends the running approval round and signing session and cancels the statement.
    /// False when the request is no longer pending or the statement left the given states.</summary>
    Task<bool> DecideAsync(Actor actor, Guid id, Guid request, PaymentStatus[] from, bool approve, string code, string comment, CancellationToken ct);
}
