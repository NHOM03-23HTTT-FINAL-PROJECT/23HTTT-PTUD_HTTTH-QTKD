using System.Text.Json;
using System.Text.Json.Serialization;

namespace QTKD.Application.Features.Outputs;

public sealed record OutputUnlockForm(Guid BaseVersionId, Guid[]? LineIds, string? Discrepancy, string? Reason,
    string? Basis, string? Scope, string? Impact, string? ImpactToken);
public sealed record OutputUnlockSelection(Guid BaseVersionId, Guid[]? LineIds);
public sealed record OutputUnlockDecision(bool? Approve, string? Note);
public sealed record OutputLockedVersion(Guid Id, int Revision, DateTime LockedAt, string LockedBy)
{
    public bool IsRelock { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RelockRequestCode { get; init; }
}
public sealed record OutputPaymentReference(Guid Id, Guid? VersionId, int? Revision, string Status, Guid[] LineIds);
public sealed record OutputPaymentImpact(string Token, OutputPaymentReference[] Payments, bool HasUnknownVersion);
public sealed record OutputUnlockSummary(Guid Id, Guid PeriodId, string Code, string Contract, string Period, string Status,
    Guid BaseVersionId, Guid? ResultVersionId, string SubmittedBy, DateTime SubmittedAt, string? DecidedBy, DateTime? DecidedAt,
    string? DecisionNote, string? OpenedBy, DateTime? OpenedAt)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OutputUnlockQueueInfo? Queue { get; init; }
}
public sealed record OutputUnlockQueueInfo(string Customer, string Scope, int LineCount, OutputUnlockQueuePayment[] Payments);
public sealed record OutputUnlockQueuePayment(Guid Id, string Status);
public sealed record OutputUnlockDetail(OutputUnlockSummary Request, string Discrepancy, string Reason, string Basis, string Scope,
    string Impact, OutputLockedVersion BaseVersion, OutputListItem[] Lines, OutputFile[] Evidence, OutputPaymentReference[] Payments);
public sealed record OutputUnlockPreview(OutputLockedVersion BaseVersion, OutputListItem[] Lines);
public sealed record OutputRelockPreview(int Revision, OutputListItem[] Before, OutputListItem[] After, OutputLockBlocker[] Blockers);
public sealed record OutputLockBlocker(Guid LineId, string Reason);
public sealed record OutputHistoryIndex(string Status, Guid? LatestVersionId, IReadOnlyList<OutputLockedVersion> Versions);
public sealed record OutputVersionChange(Guid LineId, int Version, JsonElement? Before, JsonElement After, string? Reason,
    string ChangedBy, DateTime ChangedAt, Guid AttachmentId, Guid? UnlockId);
public sealed record OutputVersionDetail(OutputLockedVersion? Version, OutputListItem[] Lines, OutputVersionChange[] Changes,
    OutputUnlockSummary[] Requests, OutputPaymentReference[] Payments, bool PaymentsRestricted);
public sealed record OutputHistoryPayment(OutputPaymentReference Payment, int CurrentRevision);
public sealed record OutputHoldForm(string? Reason, string? ReportedBy, Guid? EvidenceId);
public sealed record OutputHoldConclusion(string? Conclusion, string? Basis, bool Adjusted);
