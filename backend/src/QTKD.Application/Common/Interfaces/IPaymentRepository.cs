using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Data access for payment statements and the contract, locked volume and price data they are built from.</summary>
public interface IPaymentRepository
{
    Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct);

    /// <summary>Null when no main contract has this id. With lockPeriod the volume period row is locked until the transaction ends.</summary>
    Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct);

    Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(PaymentListQuery query, CancellationToken ct);

    /// <summary>With forUpdate the statement row is locked until the transaction ends.</summary>
    Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct);

    Task<string> NextCodeAsync(int year, CancellationToken ct);

    /// <summary>Description and reason of the latest approved revision request, if any.</summary>
    Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct);

    /// <summary>Queues a notification unless one with the same key was already queued.</summary>
    Task NotifyOnceAsync(Guid recipient, Guid contractId, string key, string text, DateTime now, CancellationToken ct);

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

    void Notify(Guid recipient, Guid statementId, string text, DateTime now);

    Task SaveAsync(CancellationToken ct);

    /// <summary>Runs the operation in one transaction; a second processing statement for the same contract and period becomes PAYMENT_DUPLICATE.</summary>
    Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct);
}

public sealed record PaymentSource(
    PaymentContract Contract,
    PaymentPeriod? Period,
    IReadOnlyList<PaymentSourceLine> Lines,
    bool HasEffectivePriceList,
    PaymentExisting? Processing,
    PaymentExisting? Issued);

public sealed record PaymentContract(Guid Id, string Code, ContractStatus Status, DateOnly Start, DateOnly EffectiveEnd,
    Guid OwnerId, PaymentCustomer Customer);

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
    IReadOnlyList<PaymentStatementLineRecord> Lines);

public sealed record PaymentStatementLineRecord(PaymentStatementLine Line, string ServiceName, string? AreaCode, string Unit, decimal TaxRate);

public sealed record PaymentReconciliationRecord(Reconciliation Row, string? RequestedByName, string? ActorName, string? PriceByName = null,
    string? CustomerByName = null, string? ReconciledByName = null);

public sealed record PaymentOperationalLine(decimal Quantity, string? Document);
