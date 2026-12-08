using System.Globalization;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Outputs;

public sealed partial class OutputService
{
    public Task<OutputOptions> AreaHandoverOptions(Actor actor, Guid areaId, CancellationToken ct)
    {
        RequireAreaManager(actor);
        return repository.AreaHandoverOptions(actor, areaId, Now, ct);
    }

    public Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, CancellationToken ct)
    {
        if (areaId.HasValue) RequireAreaManager(actor);
        else Staff(actor);
        return repository.AreaSources(actor, areaId, Now, ct);
    }

    public async Task<(string Name, Stream Content)> AreaSourceFile(Actor actor, Guid id, int revision, Guid? areaId, CancellationToken ct)
    {
        if (areaId.HasValue) RequireAreaManager(actor);
        else Staff(actor);
        var source = await repository.AreaSourceEvidence(actor, id, revision, areaId, Now, ct);
        return (source.EvidenceName, storage.Open(new(id, source.EvidenceName, source.EvidenceSize, "application/octet-stream", source.EvidenceKey)));
    }

    public async Task<AreaSourceItem> HandOverAreaSource(Actor actor, Guid areaId, Guid? sourceId, AreaOutputHandover request,
        OutputUpload? upload, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var reference = SourceKey(request.Reference);
        var areaCode = request.AreaCode?.Trim();
        var areaName = request.AreaName?.Trim();
        if (!request.Confirmed || reference.Length is < 1 or > 120 || reference.Any(char.IsControl) ||
            areaCode is not { Length: > 0 and <= 50 } || areaName is not { Length: > 0 and <= 200 } ||
            areaCode.Any(char.IsControl) || areaName.Any(char.IsControl) ||
            (sourceId.HasValue ? request.Revision is not > 0 : request.Revision.HasValue))
            throw new BusinessException("OUTPUT_INVALID", 422);
        if (!ValidFile(upload)) throw new BusinessException("INVALID_FILE", 422);
        var reason = sourceId.HasValue ? Reason(request.Reason) : null;
        var id = sourceId ?? Guid.NewGuid();
        var input = new OutputDraft(request.ServiceId, areaId, request.Quantity, request.Unit, request.PerformedAt, reference);
        var billing = SourceBilling(request.PerformedAt);
        StagedContractFile? staged = null;
        var keep = false;
        try
        {
            return await repository.Write(async () =>
            {
                var now = Now;
                var previous = sourceId.HasValue ? await repository.LockAreaSource(actor, id, areaId, now, ct) : null;
                if (previous != null && previous.Revision != request.Revision) throw new BusinessException("OUTPUT_STALE");
                if (previous != null && (previous.ContractId != request.ContractId || previous.BillingPeriod != billing ||
                    previous.Reference != reference))
                    throw new BusinessException("OUTPUT_SOURCE_IDENTITY", 422);
                var contract = await repository.AreaHandoverContract(actor, areaId, request.ContractId, now, ct);
                var period = await repository.LockExistingPeriod(contract.ContractId, billing, ct);
                var received = previous == null ? null : await repository.ReceivedAreaSource(id, ct);
                if (period != null) await RequireOutputWrite(period, received?.VolumeLineId, ct);
                now = Now;
                await ValidateAreaSource(actor, contract, billing, input, now, ct);
                staged = await Stage(upload!, ct);
                var source = new AreaOutputSource
                {
                    SourceId = id, Revision = (previous?.Revision ?? 0) + 1, Reference = reference,
                    ContractId = contract.ContractId, BillingPeriod = billing, AreaId = areaId, AreaCode = areaCode, AreaName = areaName,
                    ServiceId = input.ServiceId, Quantity = input.Quantity!.Value, Unit = input.Unit!.Trim(),
                    PerformedAt = input.PerformedAt.UtcDateTime, ConfirmedBy = actor.Id, ConfirmedAt = now,
                    EvidenceName = staged.Name, EvidenceKey = staged.StorageKey, EvidenceSize = staged.Size, Reason = reason,
                };
                repository.AddAreaSource(source);
                if (period != null && received != null)
                    InvalidateReview(period);
                await repository.Save(ct);
                await RecordAreaSource(actor, "AREA_OUTPUT_HANDED_OVER", source, null, ct);
                var result = (await repository.AreaSources(actor, areaId, now, ct)).Single(x => x.Id == id);
                keep = true;
                return result;
            }, ct);
        }
        finally { if (!keep && staged != null) storage.Discard(staged); }
    }

    public Task<OutputListItem> ReceiveAreaSource(Actor actor, Guid id, AreaSourceReceipt request, bool adjust, CancellationToken ct)
    {
        Staff(actor);
        if (request.Revision <= 0 || (adjust ? request.OutputVersion is not > 0 : request.OutputVersion.HasValue))
            throw new BusinessException("OUTPUT_INVALID", 422);
        return repository.Write(async () =>
        {
            var now = Now;
            var source = await repository.LockAreaSource(actor, id, null, now, ct);
            if (source.Revision != request.Revision) throw new BusinessException("OUTPUT_STALE");
            var previous = await repository.ReceivedAreaSource(id, ct);
            if (previous != null && !adjust) throw new BusinessException("OUTPUT_DUPLICATE");
            if (adjust && (previous == null || previous.Version != request.OutputVersion || previous.AreaSourceRevision >= source.Revision))
                throw new BusinessException("OUTPUT_STALE");
            var period = previous == null
                ? await repository.LockForEntry(source.ContractId, source.BillingPeriod, ct)
                : await repository.LockPeriod(previous.VolumePeriodId, ct);
            await RequireOutputWrite(period, previous?.VolumeLineId, ct);
            now = Now;
            var contract = await repository.InputContract(actor, source.ContractId, now, ct);
            var input = new OutputDraft(source.ServiceId, source.AreaId, source.Quantity, source.Unit,
                new DateTimeOffset(source.PerformedAt), source.Reference);
            var facts = await ValidateAreaSource(actor, contract, source.BillingPeriod, input, now, ct);
            var evidence = new StagedContractFile { Name = source.EvidenceName, StorageKey = source.EvidenceKey, Size = source.EvidenceSize };
            // Keep the original signed evidence, and ensure it is available before creating a reference.
            await using var proof = storage.Open(new(source.SourceId, evidence.Name, evidence.Size, "application/octet-stream", evidence.StorageKey));
            var line = previous == null ? NewAreaLine(actor, source, period, now) : await repository.Edit(actor, previous.VolumeLineId, now, ct);
            if (previous != null && line.Version != request.OutputVersion) throw new BusinessException("OUTPUT_STALE");
            var before = previous == null ? null : Snapshot(line);
            Apply(line, input, facts.Area, actor, now);
            line.AreaCodeSnapshot = source.AreaCode;
            line.AreaNameSnapshot = source.AreaName;
            line.ConfirmedAt = source.ConfirmedAt;
            line.ConfirmedBy = source.ConfirmedBy;
            line.AreaSourceRevision = source.Revision;
            line.Version = (line.Version ?? 0) + 1;
            var file = File(line.VolumeLineId, actor, evidence, now);
            if (previous == null) repository.AddLine(new(line, file, Version(line, file, actor, now)));
            else repository.AddAdjustment(file, Version(line, file, actor, now, before, source.Reason!, period.ActiveUnlockId));
            InvalidateReview(period);
            await repository.Save(ct);
            await RecordAreaSource(actor, previous == null ? "OUTPUT_AREA_RECEIVED" : "OUTPUT_AREA_REVISED", source, line.VolumeLineId, ct);
            return await repository.Get(actor, line.VolumeLineId, now, ct);
        }, ct);
    }

    private async Task<OutputValidation> ValidateAreaSource(Actor actor, Contract contract, string billing, OutputDraft input,
        DateTime now, CancellationToken ct)
    {
        var signedAt = await repository.SigningCompletedAt(contract, ct);
        var (check, facts) = await Validate(actor, contract, billing, input, signedAt, now, 0, ct);
        if (check.Error != null) throw new BusinessException(check.Error, 422);
        return facts!;
    }

    private Task RecordAreaSource(Actor actor, string action, AreaOutputSource source, Guid? outputId, CancellationToken ct) =>
        audit.AppendAsync(new AuditEntry(actor.Id, action, "AreaOutputSource", source.SourceId,
            new { source.Revision, source.AreaId, source.ContractId, source.Reference, source.ConfirmedAt, source.Reason, outputId }, null), ct);

    private static string SourceBilling(DateTimeOffset performedAt)
    {
        if (performedAt.UtcDateTime.Year is < 1900 or > 9998) throw new BusinessException("OUTPUT_INVALID", 422);
        return performedAt.UtcDateTime.AddHours(7).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    private static VolumeLine NewAreaLine(Actor actor, AreaOutputSource source, VolumePeriod period, DateTime now)
    {
        var id = Guid.NewGuid();
        return new()
        {
            VolumeLineId = id, VolumePeriodId = period.VolumePeriodId, RecordCode = $"SL-{source.BillingPeriod[..4]}-{id:N}",
            SourceKind = AreaSource, SourceKey = source.SourceId.ToString("D").ToUpperInvariant(), AreaSourceId = source.SourceId,
            RecordedBy = actor.Id, RecordedAt = now,
        };
    }

    private static void RequireAreaManager(Actor actor)
    {
        if (actor.Role != nameof(UserRole.OperationsManager) || actor.ManagedDepartmentId != actor.DepartmentId)
            throw new BusinessException("FORBIDDEN", 403);
    }
}
