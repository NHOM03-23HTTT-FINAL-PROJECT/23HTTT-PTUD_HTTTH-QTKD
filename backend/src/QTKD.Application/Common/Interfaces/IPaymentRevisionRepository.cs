using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Common.Interfaces;

public sealed record PaymentRevisionRow(Guid Id, string Source, PaymentStatus? StatementStatus, IReadOnlyList<Guid> LineIds, string Description,
    string Reason, ChangeRequestStatus Status, Guid RequestedById, string RequestedBy, DateTime RequestedAt, string? DecidedBy, string? Comment,
    DateTime? DecidedAt, string? WithdrawnReason, DateTime? WithdrawnAt, FileMetadata? File);

public sealed record NewPaymentRevision(string Source, IReadOnlyList<Guid> LineIds, string Description, string Reason, string? FileName,
    string? FileContentType, StagedContractFile? File);

public sealed record PendingRevisionRow(Guid RequestId, string Code, string ContractCode, string CustomerName, string BillingPeriod,
    PaymentStatus Status, decimal TotalAmount, string Source, string Reason, string RequestedBy, DateTime RequestedAt);

public sealed record PaymentAdjustmentRow(string Code, PaymentStatus Status, decimal TotalAmount, int VolumeRevision, DateTime CreatedAt);

/// <summary>SignedConfirm: the statement was signed after the request and the approval needs confirming; Closed: the statement was
/// rejected or cancelled, so the request was closed without a decision.</summary>
public enum RevisionDecisionOutcome { Done, Decided, SignedConfirm, Closed }

public interface IPaymentRevisionRepository
{
    Task<IReadOnlyList<PendingRevisionRow>> PendingAsync(CancellationToken ct);

    Task<IReadOnlyList<PaymentRevisionRow>> RequestsAsync(Guid statementId, CancellationToken ct);

    /// <summary>Code of an adjustment statement of this statement that is still being processed.</summary>
    Task<string?> AdjustmentInProgressAsync(Guid statementId, CancellationToken ct);

    /// <summary>Adjustment statements made from this statement, newest first.</summary>
    Task<IReadOnlyList<PaymentAdjustmentRow>> AdjustmentsAsync(Guid statementId, CancellationToken ct);

    /// <summary>Records a pending request with its evidence and queues the notifications; null when the statement left the given states,
    /// another revision or cancellation request is pending, or an adjustment statement is in progress.</summary>
    Task<Guid?> RequestAsync(Actor actor, Guid statementId, PaymentStatus[] from, string code, NewPaymentRevision request, CancellationToken ct);

    /// <summary>False when the request is no longer pending.</summary>
    Task<bool> WithdrawAsync(Actor actor, Guid statementId, Guid requestId, string code, string reason, CancellationToken ct);

    Task<RevisionDecisionOutcome> DecideAsync(Actor actor, Guid statementId, Guid requestId, string code, bool approve, string comment,
        bool confirmSigned, CancellationToken ct);
}
