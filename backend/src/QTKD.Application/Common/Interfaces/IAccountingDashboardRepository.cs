namespace QTKD.Application.Common.Interfaces;

public interface IAccountingDashboardRepository
{
    Task<IReadOnlyList<AccountingPeriodRow>> UnbilledPeriodsAsync(CancellationToken ct);
    Task<IReadOnlyList<AccountingStatementRow>> StatementsAsync(CancellationToken ct);
    Task<IReadOnlyList<AccountingChangeRow>> ChangeRequestsAsync(CancellationToken ct);
    Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid statementId, CancellationToken ct);
}

public sealed record AccountingPeriodRow(Guid PeriodId, string ContractCode, string Customer, string BillingPeriod, bool HasPrice, DateTime Since, Guid ContractId);

/// <summary>Step* là bước duyệt hiện tại của vòng đang chạy; SigningStatus là phiên ký gần nhất.</summary>
public sealed record AccountingStatementRow(Guid Id, string ContractCode, string Customer, string BillingPeriod, decimal Total, string Status,
    DateTime CreatedAt, DateTime? VolumeConfirmedAt, DateTime? SentToCustomerAt, string? CustomerResult, DateTime? ReconciledAt,
    string? StepName, Guid? StepAssigneeId, string? StepPerson, DateTime? StepSince, DateTime? RoundEndedAt,
    string? SigningStatus, DateTime? SigningSentAt, DateTime? SigningResultAt, Guid CreatedBy, string PaymentCode);

public sealed record AccountingChangeRow(Guid Id, string ContractCode, string Customer, string BillingPeriod, string Status, DateTime Since, Guid CreatedBy, string PaymentCode);

public sealed record AccountingStepRow(string Step, string State, string? Person, DateTime? At);
