using System.Text.Json;

namespace QTKD.Application.Features.Payments;

public sealed record PaymentStatementRef(Guid Id, string Code, string Status, DateTime? IssuedAt);

public sealed record PaymentApprovalReconciliationSummary(
    bool VolumeConfirmed,
    string? VolumeConfirmedBy,
    DateTime? VolumeConfirmedAt,
    bool PriceConfirmed,
    DateTime? PriceConfirmedAt,
    string? CustomerResult,
    string? CustomerFeedback,
    DateTime? SentToCustomerAt,
    DateTime? CompletedAt,
    bool IsValid);

public sealed record PaymentPendingRequestView(
    Guid RequestId,
    string RequestType,
    string Reason,
    string RequestedBy,
    DateTime RequestedAt);

public sealed record PaymentApprovalStepView(
    Guid Id,
    int Order,
    string Name,
    string State,
    Guid? AssigneeId,
    string? AssigneeName,
    string? AssignedByName,
    DateTime? AssignedAt,
    string? Decision,
    string? Comment,
    string? RevisionDetail,
    DateTime? DecidedAt);

public sealed record PaymentApprovalRoundView(
    Guid Id,
    int No,
    int RecordVersion,
    string Result,
    Guid SubmittedById,
    string SubmittedByName,
    DateTime SubmittedAt,
    string? SubmissionNote,
    DateTime? EndedAt,
    string? EndReason,
    JsonElement? Snapshot,
    IReadOnlyList<PaymentApprovalStepView> Steps);

public sealed record PaymentApprovalProgress(
    bool CanSubmit,
    bool CanDecide,
    bool CanApprove,
    Guid? CurrentRoundId,
    Guid? CurrentStepId,
    int? CurrentStepOrder,
    string? CurrentStepName,
    IReadOnlyList<PaymentIssue> SubmitBlockers,
    IReadOnlyList<PaymentIssue> DecisionWarnings,
    IReadOnlyList<PaymentApprovalRoundView> Rounds,
    bool CanAssign = false);

public sealed record PaymentDeliveryView(
    Guid? OutboxId,
    string State,
    string Recipient,
    int Attempts,
    DateTime? SentAt);

public sealed record PaymentSubmitPreview(
    int Version,
    int NextRoundNo,
    bool IsResubmit,
    int LineCount,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    bool CanSubmit,
    string? AccountingManagerName,
    string? BoardManagerName,
    IReadOnlyList<PaymentIssue> Blockers);

public sealed record PaymentSubmitRequest(int BaseVersion, string? Note = null);

public sealed record PaymentSubmitOutcome(PaymentDetail Statement, Guid RoundId, int RoundNo, bool Replayed = false);

public sealed record PaymentApprovalInboxItem(
    Guid StatementId,
    string Code,
    string CustomerName,
    string ContractCode,
    string BillingPeriod,
    decimal TotalAmount,
    string StatementStatus,
    Guid RoundId,
    int RoundNo,
    Guid StepId,
    int StepOrder,
    string StepName,
    string StepState,
    string? Decision,
    DateTime? AssignedAt,
    DateTime? DecidedAt,
    string SubmittedByName,
    DateTime SubmittedAt);

public sealed record PaymentApprovalInboxPage(
    IReadOnlyList<PaymentApprovalInboxItem> Items,
    int PendingCount,
    int ProcessedCount);

public sealed record PaymentDecisionRequest(
    Guid RoundId,
    Guid StepId,
    int BaseVersion,
    string Action,
    string Comment,
    string? RevisionDetail = null);

public sealed record PaymentDecisionOutcome(PaymentDetail Statement, Guid RoundId, Guid StepId, string Result, bool Replayed = false);

public sealed record PaymentSignatureCheckView(
    string Party,
    string Organization,
    string SignerName,
    string? SignerEmail,
    DateTime? SignedAt,
    bool Valid,
    string Detail);

public sealed record PaymentIssuePreview(
    int Version,
    bool CanIssue,
    bool FileLoadError,
    Guid? SessionId,
    string? SessionStatus,
    Guid? SignedFileId,
    string? SignedFileName,
    long? SignedFileSize,
    DateTime? SignedAt,
    int? ApprovedVersion,
    int? SignedVersion,
    bool MatchesApprovedVersion,
    IReadOnlyList<PaymentSignatureCheckView> Signatures,
    IReadOnlyList<PaymentIssue> Blockers,
    string? SignedFileSha256 = null,
    bool HasValidEvidence = false);

public sealed record PaymentIssueRequest(
    int BaseVersion,
    Guid SessionId,
    Guid? SignedFileId = null,
    string? SignedFileSha256 = null);

public sealed record PaymentIssueOutcome(PaymentDetail Statement, PaymentDeliveryView? Delivery, bool Replayed = false);
