using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Common.Interfaces;

public sealed record DossierCustomer(Guid Id, string Code, string Name, string Status, int SuspensionNo, DateTime? SuspendedAt,
    string? Reason, string? FollowUpPlan, string? ReviewMetadata);

public sealed record DossierFile(Guid Id, string Name, long Size, DateTime UploadedAt);

/// <summary>A confirmed volume line of one of the customer's contracts, with the statuses of the statements it appears on.</summary>
public sealed record DossierLine(Guid Id, string? RecordCode, Guid ContractId, string ContractCode, Guid PeriodId, string BillingPeriod,
    VolumeStatus PeriodStatus, string ServiceName, string? Unit, decimal Quantity, DateTime? PerformedAt, DateTime? RecordedAt,
    string? AreaName, PaymentStatus[] StatementStatuses, DossierFile[] Files, string? Mark, string? MarkNote, DateTime? MarkedAt);

public sealed record DossierStatement(Guid Id, string ContractCode, string BillingPeriod, decimal TotalAmount, PaymentStatus Status, DateTime CreatedAt);

public sealed record DossierCustomerRow(string Code, string Name, DateTime? SuspendedAt, string? Reason);

public interface IBillingDossierRepository
{
    Task<DossierCustomerRow[]> SuspendedAsync(CancellationToken ct);
    Task<DossierCustomer?> CustomerAsync(string code, CancellationToken ct);

    /// <summary>Confirmed lines of the customer's contracts in confirmed or locked periods; marks are those of the given suspension.</summary>
    Task<DossierLine[]> LinesAsync(Guid customer, int suspensionNo, CancellationToken ct);
    /// <summary>Statements of the customer's contracts within the actor's payment access scope.</summary>
    Task<DossierStatement[]> StatementsAsync(Actor actor, Guid customer, CancellationToken ct);

    /// <summary>Records or replaces the mark of a line for the suspension and audits it.</summary>
    Task MarkAsync(Actor actor, Guid customer, int suspensionNo, Guid line, string mark, string? note, CancellationToken ct);
}
