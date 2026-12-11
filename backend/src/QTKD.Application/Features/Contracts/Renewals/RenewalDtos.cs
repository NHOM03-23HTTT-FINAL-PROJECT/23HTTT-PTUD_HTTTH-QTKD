namespace QTKD.Application.Features.Contracts.Renewals;

public sealed record RenewalContract(
    Guid Id, string Code, string Title, string CustomerCode, string CustomerName, Guid OwnerId, string OwnerName,
    Guid? DepartmentId, string Status, DateOnly StartDate, DateOnly OriginalEnd, DateOnly CurrentEnd);

public sealed record RenewalStatusFacts(bool PendingExtension, bool Extended, RenewalAppendix? Appendix);

public sealed record RenewalAppendix(Guid Id, string Code, Guid ParentId, string Status, bool Extension, DateOnly? NewEnd);

public sealed record NoticeRecipient(Guid UserId, string Name, string Group);

public sealed record EndNoticeItem(DateTime SentAt, bool Delivered, string? SentBy, IReadOnlyList<string> Recipients);

public sealed record RenewalHistoryItem(string Action, string? ActorName, DateTime At, string? Note);

public sealed record PendingRenewalItem(string Code, string ContractCode, string CustomerName, string OwnerName, string Status,
    DateOnly NewEndDate, bool OverdueDebt, DateTime? SubmittedAt);

public sealed record RenewalFileItem(Guid Id, string Name, long Size);

public sealed record RenewalProposalInput(
    DateOnly? NewEndDate, bool AdjustPrice, bool AdjustTerms, string? AdjustmentNote, DateOnly? DiscussedOn,
    string? ContactName, string? DiscussionNote, bool? OverdueDebt, string? DebtNote, bool Submit, int? Version, Guid[]? RemoveFiles);

public sealed record RenewalUpload(Stream Content, string FileName, long Length);

public sealed record RenewalVersionRequest(int Version, string? Reason);

public sealed record RenewalDecisionRequest(int Version, string? Decision, string? Comment, DateOnly? PaymentDueDate);

public sealed record RenewalAppendixRequest(int Version, string? AppendixCode);

public sealed record NonRenewalRequest(string? Reason, DateOnly? NoticeDate, string? Note);

public sealed record RenewalSummary(string Code, string Status);

public sealed record NonRenewalItem(string Reason, DateOnly? NoticeDate, string? Note, string? RecordedBy, DateTime RecordedAt);

public sealed record ContractRenewalView(
    string ContractCode, string ContractStatus, string? RenewalStatus, DateOnly CurrentEnd, int? DaysLeft,
    RenewalSummary? OpenProposal, NonRenewalItem? NonRenewal, IReadOnlyList<EndNoticeItem> Notices,
    IReadOnlyList<string> NoticeGroups, RenewalAppendix? Appendix,
    bool CanPropose, bool CanRecordNonRenewal, bool CanResendNotice);

public sealed record RenewalProposalView(
    string Code, string Status, int Version,
    string ContractCode, string ContractTitle, string CustomerName, string OwnerName, string ContractStatus,
    DateOnly StartDate, DateOnly CurrentEnd, int DaysLeft,
    DateOnly NewEndDate, bool AdjustPrice, bool AdjustTerms, string? AdjustmentNote,
    DateOnly DiscussedOn, string ContactName, string DiscussionNote, bool OverdueDebt, string? DebtNote,
    DateOnly? PaymentDueDate, string? DecidedBy, DateTime? DecidedAt, string? DecisionComment, string? CloseReason,
    string? AppendixCode, DateTime? SubmittedAt, IReadOnlyList<RenewalFileItem> Files, IReadOnlyList<RenewalHistoryItem> History,
    RenewalActions Actions);

public sealed record RenewalActions(bool Edit, bool Submit, bool Cancel, bool Decide, bool CreateAppendix);
