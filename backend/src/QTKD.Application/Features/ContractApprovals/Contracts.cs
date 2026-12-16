namespace QTKD.Application.Features.ContractApprovals;

public sealed record ReviewActor(Guid Id, string Role, string Department, string Permission);
public sealed record ReviewStep(Guid Id, string Key, int Order, Guid? AssigneeId, string? AssigneeName,
    string State, string? Decision, int? ReviewedVersion, string? Comment, DateTime? DecidedAt,
    bool RequiresHandoff = false, DateTime? AssignedAt = null);
public sealed record ReviewDocument(Guid Id, string Title, string CustomerName, string OwnerName,
    string Department, decimal Value, string Status, int Version, Guid RoundId, int RoundNo,
    int SubmittedVersion, string RoundResult, DateTime SubmittedAt, IReadOnlyList<ReviewStep> Steps,
    string Content, string PaymentTerm, IReadOnlyList<ReviewAttachment> Attachments, string? PendingTask = null,
    string ContractType = "", DateOnly? StartDate = null, DateOnly? EndDate = null, IReadOnlyList<ReviewService>? Services = null,
    string Code = "", string? SubmittedByName = null, DateTime? UpdatedAt = null, string DocumentType = "contract",
    ReviewAppendix? Appendix = null, IReadOnlyList<ReviewPriceList>? PriceLists = null);
public sealed record ReviewService(string Name, string Area, string Unit);
public sealed record ReviewPriceList(string Code, int Version, DateOnly EffectiveFrom, DateOnly EffectiveTo, IReadOnlyList<ReviewPriceLine> Lines);
public sealed record ReviewPriceLine(string Service, string? Area, string Unit, decimal UnitPrice, decimal TaxRate);
/// <summary>Null when the parent contract or adjustment data cannot be loaded.</summary>
public sealed record ReviewAppendix(ReviewParent Parent, IReadOnlyList<string> AdjustmentTypes, DateOnly EffectiveFrom,
    DateOnly? ApplicableUntil, DateOnly? OriginalEndDate, DateOnly? NewContractEndDate, IReadOnlyList<ReviewServiceChange> ServiceChanges,
    string? TermsBefore, string? TermsAfter, string? OtherName, string? OtherBefore, string? OtherAfter, string Reason,
    IReadOnlyList<ReviewRelatedAppendix> Related);
public sealed record ReviewParent(Guid Id, string Code, string Title, string Status, DateOnly StartDate, DateOnly EndDate,
    decimal Value, string Content, IReadOnlyList<ReviewService> Services);
public sealed record ReviewServiceChange(string Operation, string Service, string? Area);
public sealed record ReviewRelatedAppendix(string Code, string Title, string Status, IReadOnlyList<string> AdjustmentTypes,
    DateOnly EffectiveFrom, DateOnly? AppliesUntil, bool Overlaps);
public sealed record ReviewCoordination(Guid Id, Guid DocumentId, Guid RoundId, string Department, string Content,
    string RequestedBy, DateTime RequestedAt, string? Reply = null, string? RepliedBy = null, DateTime? RepliedAt = null,
    string DocumentCode = "", DateOnly? ResponseDueDate = null, IReadOnlyList<string>? RelatedDocuments = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid? RequesterId { get; init; }
    public bool IsOutgoing { get; init; }
    public bool CanReply { get; init; }
    public bool IsClosed { get; init; }
}
public sealed record CoordinationRequest(ReviewRequest Expected, string Department, string Content, DateOnly? ResponseDueDate,
    IReadOnlyList<Guid>? AttachmentIds = null, bool IncludeDocumentSection = false);
public sealed record CoordinationReply(string Reply);
public sealed record ReviewAttachment(string Name, string Url, Guid? Id = null);
public sealed record ReviewRequest(Guid RoundId, Guid StepId, int ViewedVersion, string Step);
public sealed record DecisionRequest(Guid RoundId, Guid StepId, int ViewedVersion, string Step,
    string Decision, string Comment);
public sealed record ReviewOutcome(ReviewDocument Document, string? PendingTask = null);
public sealed record SignApprovalLink(string Url);
public sealed record ReviewCommand(Guid DocumentId, ReviewActor Actor, ReviewRequest Expected,
    string Action, string? Comment, string IdempotencyKey);

public sealed class ReviewFailure(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>
/// TV5 integration boundary; no state machine lives in the contract module.
/// Implementations must read the pinned round snapshot, filter inbox by actor/scope, and
/// revalidate role/permission/scope, assignee, order, source + reviewed versions and round status
/// inside the write transaction. Execute atomically persists the decision, source state,
/// append-only audit and durable pending deliveries. Idempotency keys are scoped by actor and
/// document; reuse with a different payload conflicts. RetryPending retries delivery only.
/// The contract module delegates all transitions to the shared WorkflowEngine through this adapter.
/// </summary>
public interface IContractApprovalEngine
{
    Task<IReadOnlyList<ReviewDocument>> Inbox(ReviewActor actor, string step, bool done, CancellationToken ct);
    Task<ReviewDocument?> Read(Guid documentId, ReviewActor actor, CancellationToken ct);
    Task<ReviewOutcome> Execute(ReviewCommand command, CancellationToken ct);
    Task<ReviewOutcome> RetryPending(Guid documentId, ReviewActor actor, string idempotencyKey, CancellationToken ct);
}

/// <summary>Extra rules a kind of document must satisfy before a reviewer may approve it.</summary>
public interface IApprovalGuard
{
    Task Check(ReviewDocument document, CancellationToken ct);
}

public sealed record ApprovalReceipt(string Fingerprint, ReviewOutcome Outcome);
public sealed record ApprovalMessage(Guid RecipientId, string Content);
public interface IApprovalTransaction
{
    ReviewDocument Document { get; }
    Guid OwnerId { get; }
    Task AssertActor(ReviewActor actor, CancellationToken ct);
    Task<IReadOnlyList<Guid>> AssignmentManagers(string step, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
    /// <summary>The active Board member of the role who receives a Board stage, with signing authority when the stage signs; null when there is none.</summary>
    Task<Guid?> BoardApprover(QTKD.Domain.Identity.UserRole role, bool mustSign, CancellationToken ct) => Task.FromResult<Guid?>(null);
    Task<ApprovalReceipt?> Receipt(Guid actorId, string key, CancellationToken ct);
    Task Save(ReviewCommand command, ReviewDocument next, string fingerprint, IReadOnlyList<ApprovalMessage> messages, CancellationToken ct);
}
public interface IApprovalStore
{
    Task<IReadOnlyList<ReviewDocument>> Inbox(ReviewActor actor, string step, bool done, CancellationToken ct);
    Task<ReviewDocument?> Read(Guid id, CancellationToken ct);
    Task<T> Locked<T>(Guid id, Func<IApprovalTransaction, Task<T>> action, CancellationToken ct);
    Task RetryNotifications(Guid id, CancellationToken ct);
}
