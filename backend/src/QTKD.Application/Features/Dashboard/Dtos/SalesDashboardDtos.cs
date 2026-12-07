namespace QTKD.Application.Features.Dashboard;

public sealed record SalesDashboardCounts(int Expiring, int NeedsRevision, int PriceTasks, int InReview, int Draft);

/// <summary>Một việc của nhân viên kinh doanh. Priority 1 (quá hạn/sắp đến hạn) đến 5 (việc chủ động). PrimaryAction/SecondaryAction là khóa thao tác, FE chọn nhãn và đường dẫn.</summary>
public sealed record WorkTaskItem(string RecordType, string RecordLabel, string Code, string Title, string Subject, string Kind,
    string StatusLabel, string StatusTone, string? StatusNote, string Task, string? PrimaryAction, string? SecondaryAction,
    DateTime Since, int WaitDays, int? DueInDays, int Priority, string? Assignment = null, string? Ref = null);

public sealed record WorkWaitingItem(string RecordType, string RecordLabel, string Code, string Title, string Subject, string Kind,
    string StatusLabel, string StatusTone, string? Step, string? Person, bool Unassigned, DateTime Since, int WaitDays, bool CanWithdraw, string? Ref = null);

public sealed record SalesContractItem(string Code, string Title, string Customer, decimal Value, string Status, DateTime UpdatedAt);

public sealed record SalesProgressStep(string Label, string State, string? Person, DateTime? At);

public sealed record SalesProgress(string Code, string Customer, IReadOnlyList<SalesProgressStep> Steps);

public sealed record SalesDashboard(DateTime GeneratedAt, SalesDashboardCounts Counts, IReadOnlyList<WorkTaskItem> Tasks, IReadOnlyList<WorkWaitingItem> Waiting,
    IReadOnlyList<SalesContractItem> Contracts, SalesProgress? Progress);

public sealed record SalesManagerCounts(int PendingAccept, int Reviewing, int PriceReview, int LaterStep, int SuspendedCustomers, int Expiring);

public sealed record SalesStatusCount(string Status, int Count);

public sealed record SalesSuspendedCustomer(string Code, string Name, string? Reason, DateTime? At);

public sealed record SalesManagerDashboard(DateTime GeneratedAt, SalesManagerCounts Counts, IReadOnlyList<WorkTaskItem> Tasks,
    IReadOnlyList<WorkWaitingItem> Waiting, IReadOnlyList<SalesStatusCount> ContractsByStatus, IReadOnlyList<SalesSuspendedCustomer> SuspendedCustomers);

public sealed record OperationsStaffCounts(int Areas, int ActiveAreas, int OpenPeriods, int IncompleteAreas);

public sealed record OperationsOutputItem(string AreaCode, string AreaName, string BillingPeriod, string Status, decimal Quantity, string Unit);

public sealed record OperationsStaffDashboard(DateTime GeneratedAt, OperationsStaffCounts Counts, IReadOnlyList<WorkTaskItem> Tasks,
    IReadOnlyList<WorkWaitingItem> Waiting, IReadOnlyList<OperationsOutputItem> Outputs);

public sealed record OperationsManagerCounts(int UnassignedAreas, int PendingLock, int SuspendedAreas);

public sealed record OperationsWorkloadItem(string Name, int Areas, int OpenPeriods);

public sealed record OperationsManagerDashboard(DateTime GeneratedAt, OperationsManagerCounts Counts, IReadOnlyList<WorkTaskItem> Tasks,
    IReadOnlyList<WorkWaitingItem> Waiting, IReadOnlyList<OperationsWorkloadItem> Workload);

public sealed record AccountingCounts(int PriceWarnings, int ToCreate, int NeedsFix, int ToSign, int ToIssue);

public sealed record AccountingStatement(Guid Id, string ContractCode, string Customer, string BillingPeriod, decimal Total, string Status, string? SigningStatus);

public sealed record AccountingDashboard(DateTime GeneratedAt, AccountingCounts Counts, IReadOnlyList<WorkTaskItem> Tasks, IReadOnlyList<WorkWaitingItem> Waiting,
    IReadOnlyList<AccountingStatement> Statements, SalesProgress? Progress);

public sealed record LegalCounts(int PendingAssign, int PendingAccept, int Reviewing, int ReviewedThisMonth, int ApprovedThisMonth, int NegativeThisMonth);

public sealed record LegalPendingDocument(Guid Id, string Code, string Customer, string DocumentType, decimal Value, bool Reviewing, DateTime AssignedAt);

public sealed record LegalConclusion(string Code, string Decision, string? Comment, DateTime At);

public sealed record LegalConclusionHistoryItem(string Code, string DocumentType, string Title, string CustomerName, decimal Value, string Status,
    string Decision, string? Comment, DateTime DecidedAt, int RoundNo, int StepOrder, int StepCount, DateTime SubmittedAt, string? SubmittedByName,
    DateOnly? StartDate, DateOnly? EndDate, IReadOnlyList<string> Areas, bool StillOpen);

public sealed record LegalDashboard(DateTime GeneratedAt, LegalCounts Counts, IReadOnlyList<WorkTaskItem> Tasks, IReadOnlyList<WorkWaitingItem> Waiting,
    IReadOnlyList<LegalPendingDocument> PendingDocuments, IReadOnlyList<LegalConclusion> Conclusions);

public sealed record BoardCounts(int PendingAssign, int ToSign, int PendingAccept, int Reviewing, int ApprovedThisMonth, int NegativeThisMonth);

public sealed record BoardPendingContract(Guid Id, string Code, string Customer, decimal Value, string? LegalDecision, string? LegalNote, bool Reviewing);

public sealed record BoardResult(string Code, string Customer, string Decision, string? Comment, DateTime At);

/// <summary>RecordCode là mã để mở hồ sơ; với bảng thanh toán là mã hợp đồng.</summary>
public sealed record BoardResultHistoryItem(string RecordType, string RecordLabel, string Code, string RecordCode, string Title, string Customer,
    string Status, string Decision, string? Comment, DateTime DecidedAt, int RoundNo, bool StillOpen);

public sealed record BoardDashboard(DateTime GeneratedAt, BoardCounts Counts, IReadOnlyList<WorkTaskItem> Tasks, IReadOnlyList<WorkWaitingItem> Waiting,
    IReadOnlyList<BoardPendingContract> PendingContracts, IReadOnlyList<BoardResult> Results, SalesProgress? Progress,
    IReadOnlyList<BoardUnassigned> Unassigned, IReadOnlyList<BoardOverview> Overview);

public sealed record BoardUnassigned(Guid Id, string Code, string Customer, string RecordType, string RecordLabel, decimal Value, DateTime Since);

public sealed record BoardOverview(string Group, string Key, int Count);
