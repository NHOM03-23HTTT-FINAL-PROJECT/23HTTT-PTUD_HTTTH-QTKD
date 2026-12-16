using System.Text.Json.Serialization;
using QTKD.Domain.Entities;

namespace QTKD.Application.Features.Outputs;

public sealed record OutputDraft(Guid ServiceId, Guid? AreaId, decimal? Quantity, string? Unit, DateTimeOffset PerformedAt, string? SourceKey);
public sealed record OutputEntry(Guid ContractId, string? BillingPeriod, OutputDraft[]? Lines);
public sealed record OutputAdjustment(Guid ServiceId, Guid? AreaId, decimal? Quantity, string? Unit, DateTimeOffset PerformedAt, int Version, string? Reason);
public sealed record OutputReview(int Revision, string? Reason);
public sealed record AreaOutputHandover(Guid ContractId, Guid ServiceId, decimal? Quantity, string? Unit,
    DateTimeOffset PerformedAt, string? Reference, string? AreaCode, string? AreaName, bool Confirmed, int? Revision, string? Reason);
public sealed record AreaSourceReceipt(int Revision, int? OutputVersion);
public sealed record AreaSourceItem(Guid Id, int Revision, string Reference, Guid ContractId, string ContractCode,
    string Customer, string BillingPeriod, Guid AreaId, string AreaCode, string AreaName, Guid ServiceId, string Service,
    decimal Quantity, string Unit, DateTime PerformedAt, string ConfirmedBy, DateTime ConfirmedAt, string EvidenceName,
    Guid? OutputId, int? OutputVersion, int? ReceivedRevision, bool Locked,
    decimal? ExpectedQuantity = null, decimal? HandedOverQuantity = null);
public sealed record AreaHandoverService(Guid Id, string Label, string Unit, IReadOnlyList<Guid> ContractIds);
public sealed record AreaHandoverOptions(IReadOnlyList<OutputContract> Contracts, IReadOnlyList<AreaHandoverService> Services,
    IReadOnlyList<AreaHandoverProgress>? Progress = null);
/// <summary>Expected quantity of a contract line at the area; null when the contract does not state one.</summary>
public sealed record AreaHandoverEstimate(Guid ContractId, Guid ServiceId, decimal? Quantity);
public sealed record AreaHandoverProgress(Guid ContractId, Guid ServiceId, decimal? Expected, decimal HandedOver);
public sealed record OutputFilter(Guid? CustomerId, Guid? ContractId, Guid? ServiceId, Guid? AreaId, DateOnly? From, DateOnly? To, string? Status, int Page = 1, string? Code = null, Guid[]? CustomerIds = null, Guid[]? ContractIds = null, Guid[]? ServiceIds = null, Guid[]? AreaIds = null, string[]? Statuses = null, string? Sort = null, bool Descending = false);
public sealed record OutputUpload(Stream Content, string Name, long Length);
public sealed record OutputChoice(Guid Id, string Label, string? Unit = null, bool RequiresArea = false);
public sealed record OutputContract(Guid Id, string Code, Guid CustomerId, string Customer, DateTime? SignedAt = null);
public sealed record OutputOptions(IReadOnlyList<OutputContract> Contracts, IReadOnlyList<OutputChoice> Services, IReadOnlyList<OutputChoice> Areas);
public sealed record OutputFilterOptions(IReadOnlyList<OutputChoice> Customers, IReadOnlyList<OutputContract> Contracts,
    IReadOnlyList<OutputChoice> Services, IReadOnlyList<OutputChoice> Areas, IReadOnlyList<string> Statuses);
public sealed record OutputInputQuery(Guid? ContractId, DateTimeOffset? PerformedAt);
public sealed record OutputServiceArea(Guid ServiceId, Guid? AreaId);
public sealed record OutputInputOptions(IReadOnlyList<OutputContract> Contracts, IReadOnlyList<OutputChoice> Services,
    IReadOnlyList<OutputChoice> Areas, IReadOnlyList<OutputServiceArea> Pairs, Guid? ContractId, DateTime? SignedAt,
    bool Locked, string? Error);
public sealed record OutputCheck(int Index, string? Error, bool MissingPrice);
public sealed record OutputFile(Guid Id, string Name, long Size, DateTime UploadedAt);
public sealed record OutputHistory(int Version, string Reason, string ChangedBy, DateTime ChangedAt, Guid AttachmentId,
    decimal PreviousQuantity, string PreviousUnit, decimal Quantity, string Unit);
public sealed record OutputListItem(Guid Id, string? Code, Guid PeriodId, string ContractCode, string Customer, string BillingPeriod,
    string PeriodStatus, Guid ServiceId, string Service, Guid? AreaId, string? AreaCode, string? AreaName, decimal Quantity,
    string? Unit, DateTime? PerformedAt, string? SourceKind, string? SourceKey, string? Status,
    string? RecordedBy, DateTime? RecordedAt, int? Version, Guid? AreaSourceId, int? AreaSourceRevision)
{
    public Guid ContractId { get; init; }
    public bool InUnlockScope { get; init; } = true;
    public int? LockedRevision { get; init; }
    public IReadOnlyList<OutputFile> Files { get; init; } = [];
    public IReadOnlyList<OutputHistory> Adjustments { get; init; } = [];
}
public sealed record OutputPeriodItem(Guid Id, string ContractCode, string Customer, string BillingPeriod, int Revision,
    int? SubmittedRevision, string? SubmittedBy, DateTime? SubmittedAt, string Status, string? ReturnReason,
    DateTime? LockedAt, string? LockedBy, int? LockedRevision)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ContractId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CustomerId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ContractTotalPeriods { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? CanSubmit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, int>? BlockerSummary { get; init; }
}
public sealed record OutputPeriodFilter(
    bool Paged = false,
    bool IncludePreparation = false,
    Guid[]? ContractIds = null,
    Guid[]? CustomerIds = null,
    string? Search = null,
    string? From = null,
    string? To = null,
    string? Status = null,
    string? Condition = null,
    string[]? Reasons = null,
    int Page = 1);
public sealed record OutputPeriodPage(
    IReadOnlyList<OutputPeriodItem> Items,
    int Total,
    int TotalContracts,
    int Page,
    int PageSize,
    IReadOnlyList<OutputContract> Contracts,
    IReadOnlyList<OutputChoice> Customers);
public sealed record OutputGroup(Guid ServiceId, Guid? AreaId, string Service, string? AreaName, string Unit, decimal Quantity, int Count);
public sealed record OutputPeriodDetail(OutputPeriodItem Period, IReadOnlyList<OutputListItem> Lines, IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Blockers, IReadOnlyList<OutputGroup> Groups)
{
    public Guid? ActiveUnlockId { get; init; }
    public Guid? SnapshotVersionId { get; init; }
    public IReadOnlyList<OutputLockBlocker> BlockerDetails { get; init; } = [];
}
public sealed record OutputValidation(Service? Service, Area? Area, bool AreaPermitted, bool InTerm, bool Offered, bool HasPrice);
public sealed record OutputChange(VolumeLine Line, Attachment File, VolumeLineVersion Version);
