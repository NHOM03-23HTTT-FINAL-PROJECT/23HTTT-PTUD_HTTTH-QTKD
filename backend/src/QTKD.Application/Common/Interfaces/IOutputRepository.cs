using QTKD.Application.Features.Outputs;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

public interface IOutputRepository
{
    Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct);
    Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct);
    Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct);
    Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct);
    Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct);
    Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct);
    Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct);
    Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null);
    Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct);
    Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct);
    Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct);
    Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct);
    Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct);
    Task<bool> SourceExists(string kind, string key, CancellationToken ct);
    Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct);
    Task<(IReadOnlyList<AreaHandoverEstimate> Estimates, IReadOnlyList<AreaOutputSource> Sources)> AreaHandoverBasis(Guid areaId, CancellationToken ct);
    Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct);
    Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct);
    Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct);
    Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct);
    Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string period, CancellationToken ct);
    void AddAreaSource(AreaOutputSource source);
    /// <summary>The handover already using this document number for the contract in the billing period.</summary>
    Task<AreaOutputSource?> AreaSourceWithReference(Guid contractId, string period, string reference, CancellationToken ct);
    Task<bool> IsLocked(Guid contractId, string period, CancellationToken ct);
    Task<VolumePeriod> LockForEntry(Guid contractId, string period, CancellationToken ct);
    Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct);
    Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct);
    Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct);
    void AddLine(OutputChange change);
    void AddAdjustment(Attachment file, VolumeLineVersion version);
    void AddSnapshot(VolumePeriodVersion snapshot);
    Task Notify(VolumePeriod period, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct);
    Task Save(CancellationToken ct);
    Task<Guid?> ActiveUnlock(Guid period, CancellationToken ct);
    Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct);
    Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, Guid? id, DateTime now, CancellationToken ct,
        string? code = null, string? status = null, bool includeQueue = false);
    Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct);
    Task<OutputLockedVersion[]> LockedVersions(Guid period, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null);
    Task<string> LockedSnapshot(Guid period, Guid version, CancellationToken ct);
    Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct);
    Task<OutputPaymentReference[]> PaymentReferences(Guid period, Guid[]? lines, CancellationToken ct);
    Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid period, Guid version, Guid? line, Guid? statement, CancellationToken ct);
    Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct);
    Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid period, Guid[] lines, CancellationToken ct);
    Task<OutputUnlock[]> CurrentUnlocks(Guid period, Guid except, CancellationToken ct);
    Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct);
    void AddUnlock(OutputUnlock request);
    Task<string> HistoryAccess(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct);
    Task<Guid[]> VisibleHistoryLines(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct);
    Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct);
    Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct);
    void AddHold(OutputReconciliationHold hold);
}
