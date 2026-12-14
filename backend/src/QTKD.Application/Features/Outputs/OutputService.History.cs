using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Outputs;

public sealed partial class OutputService
{
    public async Task<OutputHistoryIndex> History(Actor actor, Guid period, Guid? line, CancellationToken ct)
    {
        var now = Now;
        var status = await repository.HistoryAccess(actor, period, line, now, ct);
        var versions = await repository.LockedVersions(period, ct, await CanViewUnlockHistory(actor, ct) ? actor : null, now);
        return new(status, versions.FirstOrDefault()?.Id, versions);
    }

    public async Task<OutputVersionDetail> VersionDetail(Actor actor, Guid period, Guid? version, Guid? line, CancellationToken ct)
    {
        var index = await History(actor, period, line, ct);
        var visible = (await repository.VisibleHistoryLines(actor, period, line, Now, ct)).ToHashSet();
        if (version == null && IsAccountingViewer(actor))
            throw new BusinessException("FORBIDDEN", 403);
        var selected = version.HasValue ? index.Versions.SingleOrDefault(v => v.Id == version)
            ?? throw new BusinessException("NOT_FOUND", 404) : null;
        OutputListItem[] source;
        if (selected != null) source = await SnapshotLines(period, selected.Id, ct);
        else if (line is { } lineId) source = [await repository.Get(actor, lineId, Now, ct)];
        else source = (await repository.Period(actor, period, Now, ct)).Lines.ToArray();
        var lines = source.Where(l => visible.Contains(l.Id)).ToArray();
        var changeRows = await repository.VersionChanges(lines.ToDictionary(l => l.Id, l => l.Version ?? 0), ct);
        var requests = Array.Empty<OutputUnlockSummary>();
        if (await CanViewUnlockHistory(actor, ct))
        {
            var changedThrough = changeRows.Select(c => c.UnlockId).OfType<Guid>().ToHashSet();
            requests = (await repository.UnlockRequests(actor, period, null, Now, ct))
                .Where(r => changedThrough.Contains(r.Id) || (selected != null && r.ResultVersionId == selected.Id)).ToArray();
        }
        var canSeePay = await CanViewHistoryPayments(actor, ct);
        var payments = canSeePay && selected != null
            ? await repository.HistoryPaymentReferences(actor, period, selected.Id, line, null, ct) : [];
        var visibleRequestIds = requests.Select(r => r.Id).ToHashSet();
        return new(selected, lines, changeRows.Select(c => c.UnlockId is { } id && !visibleRequestIds.Contains(id)
            ? c with { UnlockId = null } : c).ToArray(), requests, payments, !canSeePay);
    }

    public async Task<OutputHistoryPayment> HistoryPayment(Actor actor, Guid period, Guid version, Guid? line, Guid statement, CancellationToken ct)
    {
        if (!await CanViewHistoryPayments(actor, ct)) throw new BusinessException("FORBIDDEN", 403);
        var index = await History(actor, period, line, ct);
        if (!index.Versions.Any(item => item.Id == version)) throw new BusinessException("NOT_FOUND", 404);
        var payments = await repository.HistoryPaymentReferences(actor, period, version, line, statement, ct);
        var payment = payments.SingleOrDefault() ?? throw new BusinessException("NOT_FOUND", 404);
        return new(payment, index.Versions.First(item => item.Id == index.LatestVersionId).Revision);
    }

    private static bool IsAccountingViewer(Actor actor) =>
        actor.Role is nameof(UserRole.Accountant) or nameof(UserRole.AccountingManager);

    private async Task<bool> CanViewHistoryPayments(Actor actor, CancellationToken ct) =>
        IsAccountingViewer(actor) && await repository.HasPermission(actor, "payments.view", ct);

    private async Task<bool> CanViewUnlockHistory(Actor actor, CancellationToken ct) =>
        actor.Role == nameof(UserRole.OperationsManager) && actor.ManagedDepartmentId == actor.DepartmentId &&
        await repository.HasPermission(actor, "outputs.lock", ct);

    public async Task<(string Name, Stream Content)> HistoricalEvidence(Actor actor, Guid period, Guid version, Guid line, Guid file, CancellationToken ct)
    {
        await repository.HistoryAccess(actor, period, line, Now, ct);
        var item = (await SnapshotLines(period, version, ct)).SingleOrDefault(x => x.Id == line);
        if (item == null || !item.Files.Any(f => f.Id == file)) throw new BusinessException("NOT_FOUND", 404);
        var metadata = await repository.VersionEvidence(line, file, ct);
        return (metadata.Name, storage.Open(metadata));
    }

    public async Task<OutputReconciliationHold?> CurrentHold(Actor actor, Guid line, CancellationToken ct)
    {
        if (actor.Role == nameof(UserRole.OperationsManager)) RequireAreaManager(actor);
        else Staff(actor);
        await repository.Get(actor, line, Now, ct);
        return await repository.OpenHold(line, ct);
    }

    public async Task<OutputReconciliationHold> StartHold(Actor actor, Guid lineId, OutputHoldForm form, CancellationToken ct)
    {
        Staff(actor);
        var reason = Reason(form.Reason);
        var reportedBy = Reason(form.ReportedBy);
        var view = await repository.Get(actor, lineId, Now, ct);
        return await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(view.PeriodId, ct);
            await RequireOutputWrite(period, lineId, ct);
            var line = await repository.Edit(actor, lineId, Now, ct);
            if (line.ConfirmationStatus != Confirmed || line.Version is not > 0) throw new BusinessException("OUTPUT_HOLD_UNCONFIRMED");
            if (await repository.OpenHold(lineId, ct) != null) throw new BusinessException("OUTPUT_HOLD_EXISTS");
            if (form.EvidenceId is { } evidence) await repository.File(actor, lineId, evidence, Now, ct);
            var hold = new OutputReconciliationHold
            {
                Id = Guid.NewGuid(), LineId = lineId, OpenedVersion = line.Version.Value, OpenedBy = actor.Id,
                OpenedAt = Now, Reason = reason, ReportedBy = reportedBy, EvidenceId = form.EvidenceId,
            };
            repository.AddHold(hold);
            InvalidateReview(period);
            await repository.Save(ct);
            await audit.AppendAsync(new AuditEntry(actor.Id, "OUTPUT_HOLD_OPENED", "VolumeLine", lineId,
                new { hold.Id, hold.OpenedVersion, reason, reportedBy }, null), ct);
            return hold;
        }, ct);
    }

    public async Task<OutputReconciliationHold> FinishHold(Actor actor, Guid lineId, OutputHoldConclusion form, CancellationToken ct)
    {
        RequireAreaManager(actor);
        var conclusion = Reason(form.Conclusion);
        var basis = Reason(form.Basis);
        var view = await repository.Get(actor, lineId, Now, ct);
        return await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(view.PeriodId, ct);
            await RequireOutputWrite(period, lineId, ct);
            var line = await repository.Edit(actor, lineId, Now, ct);
            var hold = await repository.OpenHold(lineId, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            if (line.ConfirmationStatus != Confirmed || line.Version is not > 0 || (form.Adjusted && line.Version <= hold.OpenedVersion))
                throw new BusinessException("OUTPUT_HOLD_UNCONFIRMED");
            if ((await repository.Period(actor, period.VolumePeriodId, Now, ct)).BlockerDetails.Any(x => x.LineId == lineId && x.Reason != "RECONCILIATION_OPEN"))
                throw new BusinessException("OUTPUT_HOLD_UNCONFIRMED");
            hold.ClosedBy = actor.Id;
            hold.ClosedAt = Now;
            hold.ClosedVersion = line.Version;
            hold.Conclusion = conclusion;
            hold.Basis = basis;
            InvalidateReview(period);
            await repository.Save(ct);
            await audit.AppendAsync(new AuditEntry(actor.Id, "OUTPUT_HOLD_CLOSED", "VolumeLine", lineId,
                new { hold.Id, hold.ClosedVersion, conclusion, basis }, null), ct);
            return hold;
        }, ct);
    }
}
