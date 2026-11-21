using QTKD.Domain.Entities;

namespace QTKD.Application.Features.Outputs;

public sealed record OutputDraft(Guid ServiceId, Guid? AreaId, decimal? Quantity, string? Unit, DateTimeOffset PerformedAt, string? SourceKey);
public sealed record OutputEntry(Guid ContractId, string? BillingPeriod, bool AcceptExceptions, OutputDraft[]? Lines);
public sealed record OutputAdjustment(Guid ServiceId, Guid? AreaId, decimal? Quantity, string? Unit, DateTimeOffset PerformedAt, int Version, string? Reason);
public sealed record OutputReview(int Revision, string? Reason);
public sealed record OutputFilter(Guid? CustomerId, Guid? ContractId, Guid? ServiceId, Guid? AreaId, DateOnly? From, DateOnly? To, string? Status, int Page = 1);
public sealed record OutputUpload(Stream Content, string Name, long Length);
public sealed record OutputChoice(Guid Id, string Label, string? Unit = null);
public sealed record OutputContract(Guid Id, string Code, Guid CustomerId, string Customer);
public sealed record OutputOptions(IReadOnlyList<OutputContract> Contracts, IReadOnlyList<OutputChoice> Services, IReadOnlyList<OutputChoice> Areas);
public sealed record OutputCheck(int Index, string? Error, string? Exception, bool MissingPrice);
public sealed record OutputFile(Guid Id, string Name, long Size, DateTime UploadedAt);
public sealed record OutputHistory(int Version, string Reason, string ChangedBy, DateTime ChangedAt, Guid AttachmentId,
    decimal PreviousQuantity, string PreviousUnit, decimal Quantity, string Unit);
public sealed record OutputListItem(Guid Id, string? Code, Guid PeriodId, string ContractCode, string Customer, string BillingPeriod,
    string PeriodStatus, Guid ServiceId, string Service, Guid? AreaId, string? AreaCode, string? AreaName, decimal Quantity,
    string? Unit, DateTime? PerformedAt, string? SourceKind, string? SourceKey, string? Status, string? ExceptionCode,
    string? RecordedBy, DateTime? RecordedAt, int? Version)
{
    public IReadOnlyList<OutputFile> Files { get; init; } = [];
    public IReadOnlyList<OutputHistory> Adjustments { get; init; } = [];
}
public sealed record OutputPeriodItem(Guid Id, string ContractCode, string Customer, string BillingPeriod, int Revision,
    int? SubmittedRevision, string? SubmittedBy, DateTime? SubmittedAt, string Status, string? ReturnReason,
    DateTime? LockedAt, string? LockedBy, int? LockedRevision);
public sealed record OutputGroup(Guid ServiceId, Guid? AreaId, string Service, string? AreaName, string Unit, decimal Quantity, int Count);
public sealed record OutputPeriodDetail(OutputPeriodItem Period, IReadOnlyList<OutputListItem> Lines, IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Blockers, IReadOnlyList<OutputGroup> Groups);
public sealed record OutputValidation(Service? Service, Area? Area, bool AreaPermitted, bool InTerm, bool Offered, bool HasPrice);
public sealed record OutputChange(VolumeLine Line, Attachment File, VolumeLineVersion Version);
