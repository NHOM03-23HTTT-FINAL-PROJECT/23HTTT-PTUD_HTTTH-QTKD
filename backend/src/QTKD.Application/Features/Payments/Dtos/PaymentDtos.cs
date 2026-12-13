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
    decimal UnitPrice, decimal Amount, decimal TaxRate, decimal TaxAmount, bool Changed);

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
    PaymentReconciliationView Reconciliation,
    bool CanSendVolume,
    bool CanReconcile,
    bool CanEdit,
    int Version = 1,
    Guid? CreatedById = null,
    string? SubmissionNote = null,
    bool IsLocked = false,
    DateTime? IssuedAt = null,
    string? IssuedBy = null,
    PaymentStatementRef? OriginalStatement = null,
    IReadOnlyList<PaymentStatementRef>? AdjustedByStatements = null,
    PaymentApprovalReconciliationSummary? ApprovalReconciliation = null,
    PaymentPendingRequestView? PendingChangeRequest = null,
    PaymentApprovalProgress? Approval = null,
    PaymentIssuePreview? IssueCheck = null,
    PaymentDeliveryView? IssueDelivery = null);

/// <summary>Status is Pending, Confirmed, Discrepancy or Stale (the volume was relocked after the request).</summary>
public sealed record PaymentVolumeResult(string Status, string? RequestedBy, DateTime? RequestedAt, string? ActorName, DateTime? ActedAt,
    int Revision, string? Note, IReadOnlyList<Guid> DiscrepancyLineIds);

public sealed record PaymentReconciliationView(PaymentVolumeResult? Volume, DateTime? PriceConfirmedAt, bool PriceMismatch, DateTime? SentToCustomerAt,
    string? CustomerResult);

/// <summary>Difference is the operational quantity minus the charged quantity.</summary>
public sealed record PaymentVolumeLine(Guid LineId, string ServiceName, string? AreaCode, string Unit, decimal ChargedQuantity,
    decimal? LockedQuantity, decimal OperationalQuantity, string? Document, decimal Difference);

/// <summary>Blocker explains why the request cannot be answered now; CanAct is false when it is set or the request was answered.</summary>
public sealed record PaymentVolumeReview(string Code, string StatementStatus, string ContractCode, string CustomerName, string BillingPeriod,
    int VolumeRevision, PaymentVolumeResult Result, IReadOnlyList<PaymentVolumeLine> Lines, string? Blocker, bool CanAct);

/// <summary>Revision is the locked volume revision the user reviewed.</summary>
public sealed record PaymentVolumeConfirm(int Revision);

public sealed record PaymentVolumeReport(int Revision, string? Note, IReadOnlyList<Guid>? LineIds);

/// <summary>Tab: pending or done.</summary>
public sealed record PaymentVolumeQuery(string? Tab = null, string? Search = null, int Page = 1, int PageSize = 20);

public sealed record PaymentVolumeRow(string Code, string CustomerName, string ContractCode, string BillingPeriod, string? RequestedBy,
    DateTime? RequestedAt, string Status, int Revision, string? ActorName, DateTime? ActedAt);

public sealed record PaymentVolumePage(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Page, int PageSize, int Pending, int Done);

/// <summary>Tab: all, processing, approval or issued.</summary>
public sealed record PaymentListQuery(string? Search = null, string? Period = null, string? Status = null, string? Tab = null, int Page = 1, int PageSize = 20, string? ContractCode = null, string[]? Statuses = null, string? Sort = null, bool Descending = false);

public sealed record PaymentListRow(Guid Id, string Code, string CustomerName, string ContractCode, string BillingPeriod, decimal TotalAmount,
    int VolumeRevision, int? LatestVolumeRevision, string Status, DateTime UpdatedAt);

public sealed record PaymentTabCounts(int All, int Processing, int Approval, int Issued);

public sealed record PaymentPage(IReadOnlyList<PaymentListRow> Items, int Total, int Page, int PageSize, PaymentTabCounts Counts);

/// <summary>Matched is false when the statement price differs from the price list in effect for the period.</summary>
public sealed record PaymentPriceLine(Guid LineId, string ServiceName, string? AreaCode, string Unit, decimal Quantity, decimal UnitPrice,
    decimal? ListPrice, bool Matched);

/// <summary>Status is Unchecked, Matched or Mismatched.</summary>
public sealed record PaymentPriceResult(string Status, string? ActorName, DateTime? At, string? Note);

public sealed record PaymentCustomerContact(string Name, string Email, bool Primary);

/// <summary>Result is Agreed or Disagreed once the customer's answer is recorded.</summary>
public sealed record PaymentCustomerAnswer(DateTime? SentAt, string? ContactName, string? Email, string? Result, string? Feedback, string? RecordedBy,
    DateTime? RecordedAt, string? Channel = null);

/// <summary>One send or answer in the exchange with the customer; Outdated rows belong to figures that were since reconciled again.</summary>
public sealed record PaymentCustomerHistory(Guid Id, int Round, string Kind, string? Channel, DateTime At, string By, string? Recipient, string? Detail,
    bool Outdated, string? DocumentName);

public sealed record PaymentReconcileView(
    string Code,
    string Status,
    string ContractCode,
    string CustomerName,
    string BillingPeriod,
    string PriceList,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    PaymentVolumeResult? Volume,
    PaymentPriceResult Price,
    IReadOnlyList<PaymentPriceLine> Lines,
    PaymentCustomerAnswer Customer,
    IReadOnlyList<PaymentCustomerContact> Contacts,
    IReadOnlyList<string> Missing,
    string? Blocker,
    string? Note,
    string? ReconciledBy,
    DateTime? ReconciledAt,
    IReadOnlyList<PaymentCustomerHistory>? History = null,
    long? ContentStamp = null);

public sealed record PaymentPriceMismatch(string? Note);

/// <summary>Channel is Email (default) or ExportFile; ExportFile needs the handover token of the downloaded file and its content stamp.</summary>
public sealed record PaymentSendToCustomer(string? Name, string? Email, string? Channel = null, string? Format = null, string? HandoverDate = null,
    string? HandoverToken = null, long? ContentStamp = null);

public sealed record PaymentCustomerResponse(string? Result, string? Feedback, string? ResponseDate = null);

public sealed record PublicPaymentLine(string ServiceName, string? AreaCode, string Unit, decimal Quantity, decimal UnitPrice, decimal Amount,
    decimal? TaxRate = null, decimal? TaxAmount = null);

public sealed record PublicPaymentAnswer(string? Result, string? Reason);

public sealed record PublicPaymentView(string Code, string CustomerName, string ContractCode, string BillingPeriod, IReadOnlyList<PublicPaymentLine> Lines,
    decimal Subtotal, decimal TaxAmount, decimal TotalAmount, string Recipient, DateTime ExpiresAt, string? Result, string? Reason,
    string? TaxCode = null, string? Address = null, string? Representative = null);

public sealed record PaymentReconcileComplete(string? Note);

/// <summary>Old values come from the statement, new ones from the current locked volume and price list; either side is null for an added or removed line.</summary>
public sealed record PaymentEditLine(Guid VolumeLineId, string ServiceName, string? AreaCode, string Unit, decimal? OldQuantity, decimal? NewQuantity,
    decimal? OldUnitPrice, decimal? NewUnitPrice, decimal? OldAmount, decimal? NewAmount, decimal? OldTaxRate, decimal? NewTaxRate,
    decimal? OldTaxAmount, decimal? NewTaxAmount, bool Changed);

/// <summary>NoAmountChange: the source changed without changing any line amount, tax or total. Token guards saving against newer data.</summary>
public sealed record PaymentEditView(
    string Code,
    string Status,
    string ContractCode,
    string CustomerName,
    string BillingPeriod,
    IReadOnlyList<string> Reasons,
    int VolumeRevision,
    int? NewVolumeRevision,
    string PriceList,
    string? NewPriceList,
    IReadOnlyList<PaymentEditLine> Lines,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal? NewSubtotal,
    decimal? NewTaxAmount,
    decimal? NewTotalAmount,
    bool HasChanges,
    bool NoAmountChange,
    string? Blocker,
    string Token);

public sealed record PaymentEditSave(string? Token);

public sealed record PaymentSourceKeep(string? Token, string? Basis);

/// <summary>Statement line with what the current locked volume would bill at the recorded unit price.</summary>
public sealed record PaymentRevisionLine(Guid VolumeLineId, string ServiceName, string? AreaCode, string Unit, decimal Quantity, decimal UnitPrice,
    decimal Amount, decimal? NewQuantity, decimal? NewAmount, bool Changed);

public sealed record PaymentRevisionItem(Guid Id, string Source, string? StatementStatus, IReadOnlyList<Guid> LineIds, string Description,
    string Reason, string Status, string RequestedBy, DateTime RequestedAt, string? DecidedBy, string? Comment, DateTime? DecidedAt,
    string? WithdrawnReason, DateTime? WithdrawnAt, string? FileName, bool CanWithdraw);

public sealed record PaymentRevisionStep(string StepName, string? Assignee);

public sealed record PaymentRevisionSigning(string Status, DateTime SentAt, string CustomerSignerName);

public sealed record PaymentAdjustmentItem(string Code, string Status, decimal TotalAmount, int VolumeRevision, DateTime CreatedAt);

/// <summary>BlockerKind: Editable (edit directly), Closed (rejected, cancelled or not the owner), Pending (a request awaits a decision),
/// Adjustment (an adjustment is in progress), Adjust (an approved request awaits its adjustment statement).</summary>
public sealed record PaymentRevisionView(
    string Code,
    string Status,
    string ContractCode,
    string CustomerName,
    string BillingPeriod,
    decimal TotalAmount,
    PaymentRevisionStep? Step,
    PaymentRevisionSigning? Signing,
    bool Signed,
    PaymentSourceChange? SourceChange,
    IReadOnlyList<PaymentRevisionLine> Lines,
    IReadOnlyList<PaymentRevisionItem> Requests,
    bool CanRequest,
    string? Blocker,
    string? BlockerKind,
    string? AdjustmentCode,
    bool CanAdjust,
    IReadOnlyList<PaymentAdjustmentItem> Adjustments);

public sealed class PaymentRevisionCreate
{
    public string? Source { get; set; }
    public List<Guid>? LineIds { get; set; }
    public string? Description { get; set; }
    public string? Reason { get; set; }
}

public sealed record PaymentRevisionWithdraw(string? Reason);

public sealed record PaymentRevisionDecision(bool Approve, string? Comment, bool ConfirmSigned);

public sealed record PendingRevisionItem(Guid RequestId, string Code, string ContractCode, string CustomerName, string BillingPeriod, string Status,
    decimal TotalAmount, string Source, string Reason, string RequestedBy, DateTime RequestedAt);
