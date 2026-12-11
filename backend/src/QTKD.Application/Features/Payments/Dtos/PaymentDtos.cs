namespace QTKD.Application.Features.Payments;

public sealed record PaymentContractOption(Guid ContractId, string ContractCode, string ContractStatus, Guid CustomerId, string CustomerName,
    bool CustomerSuspended, IReadOnlyList<string> Periods);

public sealed record PaymentOptions(IReadOnlyList<PaymentContractOption> Contracts);

/// <summary>Billing period as yyyy-MM.</summary>
public sealed record PaymentCheckRequest(Guid ContractId, string BillingPeriod);

/// <summary>SourceToken is the token of the check the user reviewed; a different current token means the data changed.</summary>
public sealed record PaymentCreateRequest(Guid ContractId, string BillingPeriod, string SourceToken);

public sealed record PaymentIssue(string Code, string Message, IReadOnlyList<string>? Items = null);

public sealed record PaymentExistingRef(string Code, string Status);

public sealed record PaymentPreviewLine(Guid VolumeLineId, string ServiceName, string? AreaCode, string Unit, decimal Quantity, decimal? UnitPrice);

public sealed record PaymentPreview(int VolumeRevision, string? LockedBy, DateTime? LockedAt, string? PriceList,
    IReadOnlyList<PaymentPreviewLine> Lines, string SourceToken);

public sealed record PaymentCheckResult(bool CanCreate, IReadOnlyList<PaymentIssue> Issues, IReadOnlyList<PaymentIssue> Warnings,
    PaymentPreview? Preview, PaymentExistingRef? Existing);

public sealed record PaymentLineView(Guid LineId, Guid VolumeLineId, string ServiceName, string? AreaCode, string Unit, decimal Quantity,
    decimal UnitPrice, decimal Amount, bool Changed);

public sealed record PaymentCheckItem(string Code, string Message, bool Passed);

public sealed record PaymentSourceInfo(int VolumeRevision, string? LockedBy, DateTime? LockedAt, string PriceList, DateOnly PriceListFrom,
    string CustomerName, string TaxCode);

/// <summary>Set when the locked volume or the effective price changed after the statement was built.</summary>
public sealed record PaymentSourceChange(string Message, int? NewVolumeRevision, bool PeriodUnlocked);

public sealed record PaymentDetail(
    Guid Id,
    string Code,
    string Status,
    string ContractCode,
    string CustomerName,
    string BillingPeriod,
    string CreatedBy,
    DateTime CreatedAt,
    PaymentSourceInfo Source,
    IReadOnlyList<PaymentLineView> Lines,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    IReadOnlyList<PaymentCheckItem> Checks,
    PaymentSourceChange? SourceChange,
    IReadOnlyList<PaymentIssue> Warnings,
    int Version = 1,
    Guid? CreatedById = null,
    string? SubmissionNote = null,
    bool IsLocked = false,
    DateTime? IssuedAt = null,
    string? IssuedBy = null,
    PaymentStatementRef? OriginalStatement = null,
    IReadOnlyList<PaymentStatementRef>? AdjustedByStatements = null,
    PaymentReconciliationView? Reconciliation = null,
    PaymentPendingRequestView? PendingChangeRequest = null,
    PaymentApprovalProgress? Approval = null,
    PaymentIssuePreview? IssueCheck = null,
    PaymentDeliveryView? IssueDelivery = null);

/// <summary>Tab: all, processing, approval or issued.</summary>
public sealed record PaymentListQuery(string? Search = null, string? Period = null, string? Status = null, string? Tab = null, int Page = 1, int PageSize = 20);

public sealed record PaymentListRow(Guid Id, string Code, string CustomerName, string ContractCode, string BillingPeriod, decimal TotalAmount,
    int VolumeRevision, int? LatestVolumeRevision, string Status, DateTime UpdatedAt);

public sealed record PaymentTabCounts(int All, int Processing, int Approval, int Issued);

public sealed record PaymentPage(IReadOnlyList<PaymentListRow> Items, int Total, int Page, int PageSize, PaymentTabCounts Counts);
