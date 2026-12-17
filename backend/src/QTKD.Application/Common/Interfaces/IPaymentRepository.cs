using System.Text.Json.Nodes;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Data access for payment statements and the contract, locked volume, reconciliation, approval and signing data they use.</summary>
public interface IPaymentRepository
{
    Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct);

    /// <summary>Null when no main contract has this id. With lockPeriod the volume period row is locked until the transaction ends.</summary>
    Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct);

    /// <summary>Sources of many contract periods with a fixed number of queries; keys without a main contract are left out.</summary>
    Task<IReadOnlyDictionary<(Guid ContractId, string Period), PaymentSource>> SourcesAsync(
        IReadOnlyCollection<(Guid ContractId, string Period)> keys, CancellationToken ct);

    Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(Actor actor, PaymentListQuery query, CancellationToken ct);

    /// <summary>With forUpdate the statement row is locked until the transaction ends.</summary>
    Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct);
    Task<bool> CanReadAsAccountant(string code, Guid accountantId, CancellationToken ct);

    Task<string> NextCodeAsync(int year, CancellationToken ct);

    /// <summary>Description and reason of the latest approved revision request, if any.</summary>
    Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct);

    /// <summary>Queues each notification unless one with the same key was already queued.</summary>
    Task NotifyOnceAsync(IReadOnlyCollection<PaymentNotice> notices, DateTime now, CancellationToken ct);

    void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines);

    void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after, string? valueBefore = null,
        string? valueAfter = null, string? note = null);

    /// <summary>Replaces every line of the statement.</summary>
    Task ReplaceLinesAsync(Guid statementId, IReadOnlyList<PaymentStatementLine> lines, CancellationToken ct);

    /// <summary>With forUpdate the row is tracked and locked until the transaction ends.</summary>
    Task<PaymentReconciliationRecord?> ReconciliationAsync(Guid statementId, bool forUpdate, CancellationToken ct);

    void AddReconciliation(Reconciliation reconciliation);

    void RemoveReconciliation(Reconciliation reconciliation);

    /// <summary>Current operational quantity and source document of each volume line.</summary>
    Task<IReadOnlyDictionary<Guid, PaymentOperationalLine>> OperationalAsync(IReadOnlyCollection<Guid> volumeLineIds, CancellationToken ct);

    /// <summary>Active operations staff assigned to the statement's areas, or the operations managers when nobody is assigned.</summary>
    Task<IReadOnlyList<Guid>> VolumeReviewersAsync(Guid statementId, DateTime now, CancellationToken ct);

    /// <summary>Assignee limits the queue to statements with a line in an area currently assigned to that user.</summary>
    Task<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)> VolumeQueueAsync(PaymentVolumeQuery query, Guid? assignee,
        DateTime now, CancellationToken ct);
    Task<bool> AssignedToStatementAsync(Guid userId, Guid statementId, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<PaymentCustomerContact>> ContactsAsync(Guid customerId, CancellationToken ct);

    /// <summary>Every send of the statement figures and every customer answer, oldest first.</summary>
    Task<PaymentCustomerActivity> CustomerActivityAsync(Guid statementId, CancellationToken ct) => Task.FromResult(PaymentCustomerActivity.Empty);

    /// <summary>The statement and sender behind an emailed answer link, or null.</summary>
    Task<PaymentCustomerLink?> CustomerLinkAsync(Guid sendId, CancellationToken ct) => Task.FromResult<PaymentCustomerLink?>(null);

    void AddCustomerSend(MailOutbox send) => throw new NotSupportedException();

    void AddCustomerResponse(CustomerResponse response) => throw new NotSupportedException();

    void Notify(Guid recipient, Guid statementId, string text, DateTime now);

    Task SaveAsync(CancellationToken ct);

    /// <summary>Runs the operation in one transaction; a second processing statement for the same contract and period becomes PAYMENT_DUPLICATE.</summary>
    Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct);

    /// <summary>Loads reconciliation, approval rounds/steps, pending change requests, signing session/evidence, adjustment links and outbox rows.</summary>
    Task<PaymentLifecycleData> LifecycleAsync(Guid statementId, bool lockRunningRound, CancellationToken ct) =>
        Task.FromResult(PaymentLifecycleData.Empty);

    /// <summary>Active manager of a department code ("KTOAN" or "BGD") who is not required to change password first.</summary>
    Task<PaymentDepartmentManager?> ActiveDepartmentManagerAsync(string departmentCode, CancellationToken ct) =>
        Task.FromResult<PaymentDepartmentManager?>(null);

    /// <summary>Active eligible Board approver of the exact requested role (BoardChair or BoardMember), excluding creator and submitter.</summary>
    Task<PaymentBoardApprover?> ActiveBoardApproverAsync(UserRole targetRole, Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct);

    /// <summary>True when at least one active KTOAN reviewer (excluding creator and submitter) has approvals.approve and payments.view.</summary>
    Task<bool> HasEligibleAccountingReviewerAsync(Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct);

    /// <summary>Approval tasks assigned to <paramref name="actorId"/> (done=false for pending, done=true for processed).</summary>
    Task<PaymentApprovalInboxPage> ApprovalInboxAsync(Guid actorId, bool done, CancellationToken ct) =>
        Task.FromResult(new PaymentApprovalInboxPage([], 0, 0));

    Task CaptureBoardSigningAsync(PaymentStatement statement, ApprovalRound round, ApprovalStep step,
        Actor signer, string canvas, DateTime now, CancellationToken ct) => throw new NotSupportedException();

    void AddApprovalRound(ApprovalRound round, IReadOnlyList<ApprovalStep> steps) => throw new NotSupportedException();

    void NotifyStatement(Guid recipientId, Guid statementId, string content, DateTime now, string? sourceEventKey = null) { }

    void AddIssueOutbox(MailOutbox mail) { }

    Task<MailOutbox?> LatestIssueOutboxAsync(Guid statementId, bool forUpdate, CancellationToken ct) =>
        Task.FromResult<MailOutbox?>(null);

    /// <summary>Looks up a specific attachment belonging to <paramref name="statementId"/> by its <paramref name="fileId"/>.</summary>
    Task<FileMetadata?> StatementFileAsync(Guid statementId, Guid fileId, CancellationToken ct) =>
        Task.FromResult<FileMetadata?>(null);

    /// <summary>Executes post-commit SMTP delivery on <paramref name="outboxId"/> in an isolated short transaction and records Sent/Failed state.</summary>
    async Task DeliverIssueOutboxAsync(Guid statementId, Guid outboxId, Func<MailOutbox, CancellationToken, Task> deliver, DateTime now, CancellationToken ct, Guid? retryActorId = null)
    {
        var outbox = await LatestIssueOutboxAsync(statementId, true, ct);
        if (outbox is null || outbox.Id != outboxId || outbox.State == "Sent") return;
        await deliver(outbox, ct);
        if (retryActorId is { } actorId)
        {
            AddHistory(
                statementId,
                actorId,
                "PAYMENT_ISSUE_DELIVERY_RETRY",
                PaymentStatus.Issued,
                PaymentStatus.Issued,
                $"Gửi lại bản phát hành tới {outbox.Recipient}: {outbox.State}",
                null,
                System.Text.Json.JsonSerializer.Serialize(new { outboxId = outbox.Id, state = outbox.State, attempts = outbox.Attempts }));
        }
        await SaveAsync(ct);
    }

    /// <summary>Idempotent execution scoped to (actorId, operation, key); replays stored JSON response when repeated with matching fingerprint.</summary>
    Task<JsonObject> IdempotentAsync(Actor actor, string operation, string key, object payload, Func<Task<JsonObject>> action, CancellationToken ct) =>
        WriteAsync(action, ct);
}

public sealed record PaymentNotice(Guid Recipient, Guid ContractId, string Key, string Text);

public sealed record PaymentDepartmentManager(Guid Id, string Name, string DepartmentCode);

public sealed record PaymentBoardApprover(Guid Id, string Name, UserRole Role);

public sealed record PaymentSigningRecord(
    SigningSession Session,
    string CompanySignerName,
    string? CompanySignerEmail,
    SigningEvidence? Evidence,
    FileMetadata? SignedFile);

public sealed record PaymentLifecycleData(
    Reconciliation? Reconciliation,
    string? VolumeConfirmedByName,
    ChangeRequest? PendingChangeRequest,
    string? PendingChangeRequestedByName,
    IReadOnlyList<ApprovalRound> Rounds,
    IReadOnlyList<ApprovalStep> Steps,
    IReadOnlyDictionary<Guid, string> UserNames,
    PaymentStatementRef? OriginalStatement,
    IReadOnlyList<PaymentStatementRef> AdjustedByStatements,
    PaymentSigningRecord? LatestSigning,
    MailOutbox? LatestIssueDelivery,
    string? CustomerEmail,
    FileMetadata? IssuedFile = null)
{
    public static readonly PaymentLifecycleData Empty = new(
        null, null, null, null, [], [], new Dictionary<Guid, string>(), null, [], null, null, null, null);
}

public sealed record PaymentSource(
    PaymentContract Contract,
    PaymentPeriod? Period,
    IReadOnlyList<PaymentSourceLine> Lines,
    bool HasEffectivePriceList,
    PaymentExisting? Processing,
    PaymentExisting? Issued);

public sealed record PaymentContract(Guid Id, string Code, ContractStatus Status, DateOnly Start, DateOnly EffectiveEnd,
    Guid OwnerId, PaymentCustomer Customer, decimal ContractValue);

public sealed record PaymentCustomer(Guid Id, string Name, string TaxCode, string Address, string Representative, ActiveStatus Status,
    DateTime? StatusDecidedAt);

/// <summary>LockedRevision is the latest locked version of the period.</summary>
public sealed record PaymentPeriod(Guid Id, VolumeStatus Status, int? LockedRevision, string? LockedByName, DateTime? LockedAt,
    Guid? ActiveUnlockId = null)
{
    public bool IsLockedForBilling => Status == VolumeStatus.Locked && ActiveUnlockId is null;
}

public sealed record PaymentSourceLine(Guid VolumeLineId, Guid ServiceId, string ServiceName, bool Mandatory, Guid? AreaId, string? AreaCode,
    string Unit, decimal Quantity, PaymentPrice? Price);

public sealed record PaymentPrice(Guid PriceListLineId, Guid PriceListId, string PriceListCode, int VersionNo, DateOnly EffectiveFrom,
    decimal UnitPrice, decimal TaxRate);

public sealed record PaymentExisting(Guid Id, string Code, PaymentStatus Status);

public sealed record PaymentStatementRecord(
    PaymentStatement Statement,
    string ContractCode,
    string CreatedByName,
    string PriceListCode,
    int PriceListVersionNo,
    DateOnly PriceListFrom,
    IReadOnlyList<PaymentStatementLineRecord> Lines,
    string? IssuedByName = null);

public sealed record PaymentStatementLineRecord(PaymentStatementLine Line, string ServiceName, string? AreaCode, string Unit, decimal TaxRate);

public sealed record PaymentCustomerSend(Guid Id, string Channel, string Recipient, string? Subject, string? Payload, DateTime At, string By, Guid SenderId);

public sealed record PaymentCustomerAnswerRow(Guid Id, Guid? SendId, CustomerResult Result, string DocumentName, string DocumentPath, string DocumentContentType,
    long DocumentSize, string Snapshot, DateTime At, string By);

public sealed record PaymentCustomerActivity(IReadOnlyList<PaymentCustomerSend> Sends, IReadOnlyList<PaymentCustomerAnswerRow> Responses)
{
    public static readonly PaymentCustomerActivity Empty = new([], []);
}

public sealed record PaymentCustomerLink(string Code, Guid SenderId);

public sealed record PaymentReconciliationRecord(Reconciliation Row, string? RequestedByName, string? ActorName, string? PriceByName = null,
    string? CustomerByName = null, string? ReconciledByName = null);

public sealed record PaymentOperationalLine(decimal Quantity, string? Document);
