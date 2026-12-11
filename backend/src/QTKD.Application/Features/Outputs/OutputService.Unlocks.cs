using System.Security.Cryptography;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Outputs;

public sealed partial class OutputService
{
    public async Task<int?> UnlockDraftVersion(Actor actor, Guid period, CancellationToken ct)
    {
        RequireAreaManager(actor);
        return (await repository.Period(actor, period, Now, ct)).Period.Revision;
    }

    public Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, string? code, string? status, CancellationToken ct)
    {
        if (status != null && status != "Pending") throw new BusinessException("OUTPUT_UNLOCK_STATUS", 422);
        return repository.UnlockRequests(actor, period, null, Now, ct, code, status, includeQueue: true);
    }

    public async Task<OutputUnlockPreview> UnlockPreview(Actor actor, Guid id, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var period = (await repository.Period(actor, id, Now, ct)).Period;
        if (period.Status != "Locked") throw new BusinessException("OUTPUT_UNLOCK_PERIOD");
        var version = (await repository.LockedVersions(id, ct)).FirstOrDefault()
            ?? throw new BusinessException("OUTPUT_UNLOCK_NO_SNAPSHOT");
        return new(version, await SnapshotLines(id, version.Id, ct));
    }

    public async Task<OutputPaymentImpact> UnlockImpact(Actor actor, Guid period, OutputUnlockSelection selection, CancellationToken ct)
    {
        var preview = await UnlockPreview(actor, period, ct);
        if (preview.BaseVersion.Id != selection.BaseVersionId) throw new BusinessException("OUTPUT_UNLOCK_STALE");
        var lines = SelectedLines(selection.LineIds, preview.Lines);
        return await PaymentImpact(period, selection.BaseVersionId, lines, ct);
    }

    public async Task<OutputUnlockDetail> SubmitUnlock(Actor actor, Guid id, OutputUnlockForm form,
        IReadOnlyList<OutputUpload?> uploads, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var fields = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["discrepancy"] = form.Discrepancy, ["reason"] = form.Reason, ["basis"] = form.Basis,
            ["scope"] = form.Scope, ["impact"] = form.Impact,
        };
        var missing = fields.Where(pair => pair.Value?.Trim().Length is not (> 0 and <= 1000)).Select(pair => pair.Key).ToList();
        if (form.LineIds is not { Length: > 0 }) missing.Add("lineIds");
        if (missing.Count != 0) throw new BusinessException("OUTPUT_UNLOCK_FIELDS", 422, new { fields = missing });
        if (uploads.Any(x => x != null && !ValidFile(x))) throw new BusinessException("INVALID_FILE", 422);
        var files = new List<StagedContractFile>();
        var committing = false;
        Guid requestId;
        try
        {
            requestId = await repository.Write(async () =>
            {
                var period = await repository.LockPeriod(id, ct);
                var preview = await UnlockPreview(actor, id, ct);
                if (preview.BaseVersion.Id != form.BaseVersionId) throw new BusinessException("OUTPUT_UNLOCK_STALE");
                var lines = SelectedLines(form.LineIds, preview.Lines);
                if (await repository.OverlappingUnlock(id, lines, ct) is { } overlap)
                    throw new BusinessException("OUTPUT_UNLOCK_OVERLAP", 409, new { requestId = overlap.Id, lineIds = overlap.Lines });
                var impact = await PaymentImpact(id, form.BaseVersionId, lines, ct);
                if (impact.HasUnknownVersion) throw new BusinessException("OUTPUT_UNLOCK_PAY_UNKNOWN");
                if (impact.Token != form.ImpactToken) throw new BusinessException("OUTPUT_UNLOCK_IMPACT_CHANGED");
                foreach (var upload in uploads.OfType<OutputUpload>()) files.Add(await Stage(upload, ct));
                var request = new OutputUnlock
                {
                    Id = Guid.NewGuid(), PeriodId = period.VolumePeriodId, BaseVersionId = form.BaseVersionId,
                    Discrepancy = form.Discrepancy!.Trim(), Reason = form.Reason!.Trim(), Basis = form.Basis!.Trim(),
                    Scope = form.Scope!.Trim(), Impact = form.Impact!.Trim(), PaymentReferences = JsonSerializer.Serialize(impact.Payments, JsonOptions),
                    SubmittedBy = actor.Id, SubmittedAt = Now,
                    Lines = lines.Select(line => new OutputUnlockLine { LineId = line }).ToList(),
                    Evidence = files.Select(file => new OutputUnlockEvidence
                    {
                        Id = Guid.NewGuid(), Name = file.Name, Size = file.Size, StorageKey = file.StorageKey,
                    }).ToList(),
                };
                repository.AddUnlock(request);
                await repository.NotifyUnlock(request, "submit", "Có đề nghị mở khóa kỳ sản lượng chờ Ban Giám đốc xem xét.", Now, ct);
                await repository.Save(ct);
                await RecordUnlock(actor, request, "OUTPUT_UNLOCK_SUBMITTED", ct);
                if (drafts != null) await drafts.DeleteAsync(actor.Id, DraftKeys.UnlockOutput(id), ct);
                committing = true;
                return request.Id;
            }, ct);
        }
        finally { if (!committing) foreach (var file in files) storage.Discard(file); }
        return await UnlockDetail(actor, requestId, ct);
    }

    public async Task<OutputUnlockDetail> UnlockDetail(Actor actor, Guid id, CancellationToken ct)
    {
        var summary = await VisibleUnlock(actor, id, ct);
        var request = await repository.Unlock(id, false, ct);
        var version = (await repository.LockedVersions(request.PeriodId, ct)).Single(x => x.Id == request.BaseVersionId);
        var scope = request.Lines.Select(x => x.LineId).ToHashSet();
        return new(summary, request.Discrepancy, request.Reason, request.Basis, request.Scope, request.Impact, version,
            (await SnapshotLines(request.PeriodId, version.Id, ct)).Where(l => scope.Contains(l.Id)).ToArray(),
            request.Evidence.Select(f => new OutputFile(f.Id, f.Name, f.Size, request.SubmittedAt)).ToArray(),
            JsonSerializer.Deserialize<OutputPaymentReference[]>(request.PaymentReferences, JsonOptions) ?? []);
    }

    public async Task<(string Name, Stream Content)> UnlockFile(Actor actor, Guid id, Guid file, CancellationToken ct)
    {
        await VisibleUnlock(actor, id, ct);
        var evidence = (await repository.Unlock(id, false, ct)).Evidence.SingleOrDefault(x => x.Id == file)
            ?? throw new BusinessException("NOT_FOUND", 404);
        return (evidence.Name, storage.Open(new(file, evidence.Name, evidence.Size, "application/octet-stream", evidence.StorageKey)));
    }

    public async Task<(string Name, Stream Content)> UnlockSourceFile(Actor actor, Guid id, Guid line, Guid file, CancellationToken ct)
    {
        var request = await UnlockDetail(actor, id, ct);
        if (!request.Lines.Any(l => l.Id == line && l.Files.Any(f => f.Id == file)))
            throw new BusinessException("NOT_FOUND", 404);
        var metadata = await repository.VersionEvidence(line, file, ct);
        return (metadata.Name, storage.Open(metadata));
    }

    public async Task<OutputUnlockDetail> DecideUnlock(Actor actor, Guid id, OutputUnlockDecision decision, CancellationToken ct)
    {
        if (actor.Role is not (nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair)) ||
            !await repository.HasPermission(actor, "outputs.unlock.decide", ct)) throw new BusinessException("FORBIDDEN", 403);
        var summary = await VisibleUnlock(actor, id, ct);
        if (decision.Approve is not bool approve)
            throw new BusinessException("VALIDATION", 422, new { fields = new[] { "approve" } });
        await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(summary.PeriodId, ct);
            var request = await repository.Unlock(id, true, ct);
            if (request.DecidedAt != null) throw new BusinessException("OUTPUT_UNLOCK_ALREADY_DECIDED");
            if (request.Status != "Pending") throw new BusinessException("OUTPUT_UNLOCK_STALE");
            if (period.ActiveUnlockId.HasValue) throw new BusinessException("OUTPUT_UNLOCK_BUSY");
            await RequireUnlockBase(period, request, ct);
            var note = Reason(decision.Note);
            request.Status = approve ? "Approved" : "Rejected";
            request.DecidedAt = Now;
            request.DecidedBy = actor.Id;
            request.DecisionNote = note;
            await repository.NotifyUnlock(request, "decide", approve ? "Đề nghị mở khóa đã được chấp thuận." : "Đề nghị mở khóa bị từ chối.", Now, ct);
            await repository.Save(ct);
            await RecordUnlock(actor, request, approve ? "OUTPUT_UNLOCK_APPROVED" : "OUTPUT_UNLOCK_REJECTED", ct);
            return true;
        }, ct);
        return await UnlockDetail(actor, id, ct);
    }

    public async Task<OutputUnlockDetail> OpenUnlock(Actor actor, Guid id, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var summary = await VisibleUnlock(actor, id, ct);
        await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(summary.PeriodId, ct);
            await repository.Period(actor, period.VolumePeriodId, Now, ct);
            var request = await repository.Unlock(id, true, ct);
            if (period.ActiveUnlockId == id && request.Status == "Adjusting") return false;
            if (request.Status != "Approved") throw new BusinessException("OUTPUT_UNLOCK_NOT_APPROVED");
            if (period.ActiveUnlockId.HasValue) throw new BusinessException("OUTPUT_UNLOCK_BUSY");
            await RequireUnlockBase(period, request, ct);
            request.Status = "Adjusting";
            request.OpenedBy = actor.Id;
            request.OpenedAt = Now;
            await repository.Save(ct);
            period.ActiveUnlockId = id;
            InvalidateReview(period);
            period.SubmittedRevision = null;
            period.SubmittedBy = null;
            period.SubmittedAt = null;
            await repository.Save(ct);
            await RecordUnlock(actor, request, "OUTPUT_UNLOCK_OPENED", ct);
            return true;
        }, ct);
        return await UnlockDetail(actor, id, ct);
    }

    public async Task<OutputRelockPreview> RelockPreview(Actor actor, Guid id, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var summary = await VisibleUnlock(actor, id, ct);
        var current = await repository.Period(actor, summary.PeriodId, Now, ct);
        if (summary.Status != "Adjusting") throw new BusinessException("OUTPUT_UNLOCK_PERIOD");
        var request = await repository.Unlock(id, false, ct);
        var ids = request.Lines.Select(l => l.LineId).ToHashSet();
        var before = (await SnapshotLines(summary.PeriodId, request.BaseVersionId, ct)).Where(l => ids.Contains(l.Id)).ToArray();
        var after = current.Lines.Where(l => ids.Contains(l.Id)).ToArray();
        return new(current.Period.Revision, before, after, current.BlockerDetails.ToArray());
    }

    public async Task<OutputLockedVersion> Relock(Actor actor, Guid id, int revision, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var summary = await VisibleUnlock(actor, id, ct);
        var snapshotId = await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(summary.PeriodId, ct);
            var request = await repository.Unlock(id, true, ct);
            var current = await repository.Period(actor, period.VolumePeriodId, Now, ct);
            if (request.ResultVersionId is { } completed) return completed;
            if (period.ActiveUnlockId != id || request.Status != "Adjusting") throw new BusinessException("OUTPUT_UNLOCK_PERIOD");
            if (period.Revision != revision) throw new BusinessException("OUTPUT_RELOCK_STALE", 409, new { current.BlockerDetails, period.Revision });
            if (current.Blockers.Count != 0 || current.Lines.Count == 0)
                throw new BusinessException("OUTPUT_BLOCKED", 409, new { blockers = current.BlockerDetails });
            await RequireUnlockBase(period, request, ct);
            var now = Now;
            var snapshot = ClosePeriod(period, current, actor, now, updatePeriod: false);
            await repository.Save(ct);
            request.Status = "Completed";
            request.ResultVersionId = snapshot.VolumePeriodVersionId;
            await repository.Save(ct);
            period.ActiveUnlockId = null;
            period.LockedBy = actor.Id;
            period.LockedAt = now;
            foreach (var old in await repository.CurrentUnlocks(period.VolumePeriodId, id, ct))
            {
                old.Status = "Stale";
                await repository.NotifyUnlock(old, "stale",
                    $"Đề nghị {old.PublicCode}: phiên bản gốc đã được thay thế khi kỳ {period.BillingPeriod} khóa lại ở phiên bản v{snapshot.Revision}. Rà soát và lập đề nghị mới nếu vẫn cần điều chỉnh.", now, ct);
                await RecordUnlock(actor, old, "OUTPUT_UNLOCK_STALE", ct);
            }
            await repository.NotifyUnlock(request, "relock", "Kỳ sản lượng đã khóa lại. Xem phiên bản trước, sau và các dòng thay đổi.", Now, ct);
            await repository.Save(ct);
            await RecordUnlock(actor, request, "OUTPUT_RELOCKED", ct);
            return snapshot.VolumePeriodVersionId;
        }, ct);
        return (await repository.LockedVersions(summary.PeriodId, ct)).Single(v => v.Id == snapshotId);
    }

    private VolumePeriodVersion ClosePeriod(VolumePeriod period, OutputPeriodDetail current, Actor actor, DateTime now, bool updatePeriod = true)
    {
        var snapshot = new VolumePeriodVersion
        {
            VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, Revision = period.Revision,
            LockedAt = now, LockedBy = actor.Id, Snapshot = JsonSerializer.Serialize(new
            {
                periodId = period.VolumePeriodId, period.ContractId, period.BillingPeriod, period.Revision,
                Lines = current.Lines.Select(line => line with
                {
                    PeriodStatus = nameof(VolumeStatus.Locked), LockedRevision = period.Revision,
                }).ToArray(),
                current.Groups, current.Warnings,
            }, JsonOptions),
        };
        repository.AddSnapshot(snapshot);
        if (updatePeriod)
        {
            period.Status = VolumeStatus.Locked;
            period.LockedBy = actor.Id;
            period.LockedAt = now;
        }
        return snapshot;
    }

    private async Task<OutputUnlockSummary> VisibleUnlock(Actor actor, Guid id, CancellationToken ct) =>
        (await repository.UnlockRequests(actor, null, id, Now, ct)).SingleOrDefault()
        ?? throw new BusinessException("NOT_FOUND", 404);

    private async Task RequireUnlockBase(VolumePeriod period, OutputUnlock request, CancellationToken ct)
    {
        if (period.Status != VolumeStatus.Locked ||
            (await repository.LockedVersions(period.VolumePeriodId, ct)).FirstOrDefault()?.Id != request.BaseVersionId)
            throw new BusinessException("OUTPUT_UNLOCK_STALE");
    }

    private async Task RequireOutputWrite(VolumePeriod period, Guid? line, CancellationToken ct)
    {
        if (period.ActiveUnlockId is not { } unlock)
        {
            Open(period);
            return;
        }
        if (line is not { } id || !await repository.UnlockIncludes(unlock, id, ct))
            throw new BusinessException("OUTPUT_UNLOCK_OUTSIDE_SCOPE", 403);
    }

    private async Task<OutputListItem[]> SnapshotLines(Guid period, Guid version, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(await repository.LockedSnapshot(period, version, ct));
        var lines = document.RootElement.GetProperty("lines").Deserialize<OutputListItem[]>(JsonOptions) ?? [];
        if (lines.Length == 0) return lines;
        // The display code is stable metadata. Snapshot quantities and other historical fields stay untouched.
        var codes = await repository.PublicLineCodes(lines.Select(line => line.Id).ToArray(), ct);
        return lines.Select(line => codes.TryGetValue(line.Id, out var code) ? line with { Code = code } : line).ToArray();
    }

    private static Guid[] SelectedLines(Guid[]? selection, OutputListItem[] available)
    {
        var known = available.Select(l => l.Id).ToHashSet();
        if (selection is not { Length: > 0 } || selection.Any(id => !known.Contains(id)))
            throw new BusinessException("OUTPUT_UNLOCK_FIELDS", 422, new { fields = new[] { "lineIds" } });
        return selection.Distinct().Order().ToArray();
    }

    private async Task<OutputPaymentImpact> PaymentImpact(Guid period, Guid version, Guid[] lines, CancellationToken ct)
    {
        var payments = await repository.PaymentReferences(period, lines, ct);
        var token = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { version, lines, payments }, JsonOptions)));
        return new(token, payments, payments.Any(p => p.VersionId == null));
    }

    private Task RecordUnlock(Actor actor, OutputUnlock request, string action, CancellationToken ct) =>
        audit.AppendAsync(new AuditEntry(actor.Id, action, "VolumePeriod", request.PeriodId,
            new { request.Id, request.Status, request.BaseVersionId, request.ResultVersionId, request.DecisionNote }, null), ct);
}
