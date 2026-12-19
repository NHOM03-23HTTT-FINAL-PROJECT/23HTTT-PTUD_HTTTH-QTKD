using System.Globalization;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Outputs;

public sealed partial class OutputService(IOutputRepository repository, IContractFileStorage storage, IAuditLogRepository audit, TimeProvider clock,
    IDocumentDraftRepository? drafts = null)
{
    private const string Document = "Document";
    private const string AreaSource = "Area";
    private const string Confirmed = "Confirmed";
    private static readonly HashSet<string> FileTypes = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png" };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<OutputOptions> Options(Actor actor, CancellationToken ct) => repository.Options(actor, Now, ct);
    public Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, CancellationToken ct)
    {
        ValidateFilter(filter);
        return repository.FilterOptions(actor, filter, Now, ct);
    }
    public Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, CancellationToken ct)
    {
        Staff(actor);
        if (query.PerformedAt is { } at && (at.Year is < 1900 or > 9998 || at.UtcDateTime.Year is < 1900 or > 9998))
            throw new BusinessException("OUTPUT_INVALID", 422);
        return repository.InputOptions(actor, query, lineId, Now, ct);
    }
    public Task<OutputListItem> Get(Actor actor, Guid id, CancellationToken ct) => repository.Get(actor, id, Now, ct);
    public const int PeriodPageSize = 20;
    private static readonly HashSet<string> PeriodStatuses = new(StringComparer.Ordinal)
        { "all", "Draft", "returned", "Confirmed", "Locked", "Adjusting" };
    private static readonly HashSet<string> PeriodReasons = new(StringComparer.Ordinal)
        { "EVIDENCE_MISSING", "NOT_CONFIRMED", "AREA_RECHECK_PENDING", "RECONCILIATION_OPEN", "AREA_SOURCE_UNRECEIVED" };

    public Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, bool includePreparation, CancellationToken ct, Guid? contractId = null)
    {
        if (includePreparation) Staff(actor);
        return repository.Periods(actor, Now, includePreparation, ct, contractId);
    }

    public Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, CancellationToken ct)
    {
        if (filter.IncludePreparation) Staff(actor);
        var normalized = ValidatePeriodFilter(filter);
        return repository.PeriodsPage(actor, normalized, PeriodPageSize, Now, ct);
    }

    private static OutputPeriodFilter ValidatePeriodFilter(OutputPeriodFilter filter)
    {
        if (filter.Page is < 1 or > 100_000 ||
            filter.ContractIds is { Length: > 100 } ||
            filter.CustomerIds is { Length: > 100 } ||
            filter.Reasons is { Length: > 10 } ||
            (filter.Status is { Length: > 0 } status && !PeriodStatuses.Contains(status)) ||
            (filter.Condition is { Length: > 0 } cond && cond is not ("ready" or "blocked")) ||
            (filter.Reasons is not null && filter.Reasons.Any(r => !PeriodReasons.Contains(r))))
            throw new BusinessException("OUTPUT_INVALID", 422);

        static string? ValidMonth(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var trimmed = value.Trim();
            if (trimmed.Length != 7 || !DateOnly.TryParseExact(trimmed + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new BusinessException("OUTPUT_INVALID", 422);
            return trimmed;
        }

        var from = ValidMonth(filter.From);
        var to = ValidMonth(filter.To);
        if (from is not null && to is not null && string.CompareOrdinal(from, to) > 0)
            throw new BusinessException("OUTPUT_INVALID", 422);

        var normalizedStatus = string.IsNullOrEmpty(filter.Status) ? "all" : filter.Status;
        var includesDrafts = normalizedStatus is "all" or "Draft" or "returned";
        var reasons = includesDrafts && filter.Reasons is { Length: > 0 } r ? r.Distinct(StringComparer.Ordinal).ToArray() : null;
        var condition = !includesDrafts ? null : reasons is not null ? "blocked" : string.IsNullOrEmpty(filter.Condition) ? null : filter.Condition;
        var search = string.IsNullOrWhiteSpace(filter.Search) ? null : filter.Search.Trim();

        return filter with
        {
            From = from,
            To = to,
            Status = normalizedStatus,
            Condition = condition,
            Reasons = reasons,
            Search = search,
        };
    }
    public Task<OutputPeriodDetail> Period(Actor actor, Guid id, CancellationToken ct) => repository.Period(actor, id, Now, ct);

    public async Task<object> List(Actor actor, OutputFilter filter, CancellationToken ct)
    {
        ValidateFilter(filter);
        var (items, total) = await repository.List(actor, filter, Now, ct);
        return new { items, total };
    }

    private static void ValidateFilter(OutputFilter filter)
    {
        if (filter.Page is < 1 or > 100_000 || filter.From > filter.To || filter.From?.Year is < 1900 or > 9998 ||
            filter.To?.Year is < 1900 or > 9998 || filter.Status is not (null or "Locked" or "Open") ||
            new[] { filter.CustomerIds, filter.ContractIds, filter.ServiceIds, filter.AreaIds }.Any(ids => ids is { Length: > 100 }) ||
            filter.Statuses is { } statuses && (statuses.Length > 2 || statuses.Any(status => status is not ("Locked" or "Open"))) ||
            filter.Sort is not (null or "" or "code" or "date" or "contract" or "customer" or "service" or "area" or "quantity" or "source" or "status" or "lock"))
            throw new BusinessException("OUTPUT_INVALID", 422);
    }

    public async Task<(string Name, Stream Content)> Download(Actor actor, Guid line, Guid id, CancellationToken ct)
    {
        var file = await repository.File(actor, line, id, Now, ct);
        return (file.Name, storage.Open(file));
    }

    public async Task<IReadOnlyList<OutputCheck>> Check(Actor actor, OutputEntry entry, IReadOnlyList<OutputUpload?> uploads, CancellationToken ct)
    {
        var now = Now;
        var (contract, billing, lines) = await Entry(actor, entry, now, ct);
        if (await repository.IsLocked(contract.ContractId, billing, ct)) throw new BusinessException("OUTPUT_LOCKED");
        return (await ValidateBatch(actor, contract, billing, lines, uploads, now, ct)).Select(x => x.Check).ToArray();
    }

    public async Task<IReadOnlyList<OutputListItem>> Create(Actor actor, OutputEntry entry, IReadOnlyList<OutputUpload?> uploads, CancellationToken ct)
    {
        var now = Now;
        var (contract, billing, lines) = await Entry(actor, entry, now, ct);
        var checks = await ValidateBatch(actor, contract, billing, lines, uploads, now, ct);
        RequireBatch(checks);
        var staged = new List<StagedContractFile>();
        var keep = false;
        try
        {
            foreach (var upload in uploads) staged.Add(await Stage(upload!, ct));
            return await repository.Write<IReadOnlyList<OutputListItem>>(async () =>
            {
                var period = await repository.LockForEntry(contract.ContractId, billing, ct);
                Open(period);
                now = Now;
                contract = await repository.InputContract(actor, contract.ContractId, now, ct);
                var current = await ValidateBatch(actor, contract, billing, lines, uploads, now, ct);
                RequireBatch(current);
                var ids = new List<Guid>();
                for (var index = 0; index < lines.Length; index++)
                {
                    var id = Guid.NewGuid();
                    var input = lines[index];
                    var item = new VolumeLine
                    {
                        VolumeLineId = id, VolumePeriodId = period.VolumePeriodId, RecordCode = $"SL-{billing[..4]}-{id:N}",
                        SourceKind = Document, SourceKey = SourceKey(input.SourceKey), RecordedBy = actor.Id, RecordedAt = now, Version = 1,
                    };
                    Apply(item, input, current[index].Validation!.Area, actor, now);
                    var file = File(id, actor, staged[index], now);
                    repository.AddLine(new(item, file, Version(item, file, actor, now)));
                    ids.Add(id);
                }
                InvalidateReview(period);
                await repository.Save(ct);
                await audit.AppendAsync(new AuditEntry(actor.Id, "OUTPUT_RECORDED", "VolumePeriod", period.VolumePeriodId,
                    new { lineIds = ids, period.Revision }, null), ct);
                if (drafts is not null) await drafts.DeleteAsync(actor.Id, DraftKeys.OutputNew, ct);
                var items = new List<OutputListItem>();
                foreach (var id in ids) items.Add(await repository.Get(actor, id, now, ct));
                // Keep file contents if the database commits but the caller loses the response.
                keep = true;
                return items;
            }, ct);
        }
        finally
        {
            if (!keep) foreach (var file in staged) storage.Discard(file);
        }
    }

    /// <summary>Checks who may keep a draft; returns the version of the line being adjusted, or null for a new entry.</summary>
    public async Task<int?> DraftVersion(Actor actor, Guid? lineId, CancellationToken ct)
    {
        Staff(actor);
        if (lineId is not { } id) return null;
        var view = await repository.Get(actor, id, Now, ct);
        if (view.PeriodStatus == "Locked") throw new BusinessException("OUTPUT_LOCKED");
        if (await repository.ActiveUnlock(view.PeriodId, ct) is { } unlock && !await repository.UnlockIncludes(unlock, id, ct))
            throw new BusinessException("OUTPUT_UNLOCK_OUTSIDE_SCOPE", 403);
        return view.Version ?? throw new BusinessException("OUTPUT_STALE");
    }

    public async Task<OutputListItem> Adjust(Actor actor, Guid id, OutputAdjustment request, OutputUpload? upload, CancellationToken ct)
    {
        Staff(actor);
        var reason = Reason(request.Reason);
        var now = Now;
        var view = await repository.Get(actor, id, now, ct);
        if (view.PeriodStatus == "Locked") throw new BusinessException("OUTPUT_LOCKED");
        if (view.Version is null || view.Version != request.Version) throw new BusinessException("OUTPUT_STALE");
        if (!ValidFile(upload)) throw new BusinessException("INVALID_FILE", 422);
        var input = new OutputDraft(request.ServiceId, request.AreaId, request.Quantity, request.Unit, request.PerformedAt, view.SourceKey);
        StagedContractFile? staged = null;
        var keep = false;
        try
        {
            return await repository.Write(async () =>
            {
                var period = await repository.LockPeriod(view.PeriodId, ct);
                await RequireOutputWrite(period, id, ct);
                now = Now;
                var line = await repository.Edit(actor, id, now, ct);
                if (line.Version is null || line.Version != request.Version) throw new BusinessException("OUTPUT_STALE");
                var contract = await repository.InputContract(actor, period.ContractId, now, ct);
                var signedAt = await repository.SigningCompletedAt(contract, ct);
                var (check, facts) = await Validate(actor, contract, period.BillingPeriod, input, signedAt, now, 0, ct);
                if (check.Error is not null) throw new BusinessException(check.Error, 422);
                var needsSourceRecheck = line.SourceKind == AreaSource && (line.AreaSourceId.HasValue || line.ConfirmationStatus != Confirmed ||
                    line.ServiceId != input.ServiceId || line.AreaId != input.AreaId || line.Quantity != input.Quantity ||
                    line.Unit != input.Unit?.Trim() || line.PerformedAt != input.PerformedAt.UtcDateTime);
                if (needsSourceRecheck) throw new BusinessException("OUTPUT_SOURCE_RECHECK", 422);
                staged = await Stage(upload!, ct);
                var before = Snapshot(line);
                Apply(line, input, facts!.Area, actor, now);
                line.Version++;
                var file = File(id, actor, staged, now);
                repository.AddAdjustment(file, Version(line, file, actor, now, before, reason, period.ActiveUnlockId));
                InvalidateReview(period);
                await repository.Save(ct);
                await audit.AppendAsync(new AuditEntry(actor.Id, "OUTPUT_ADJUSTED", "VolumeLine", id,
                    new { line.Version, period.Revision, reason, period.ActiveUnlockId }, null), ct);
                if (drafts is not null) await drafts.DeleteAsync(actor.Id, DraftKeys.EditOutput(id), ct);
                var result = await repository.Get(actor, id, now, ct);
                keep = true;
                return result;
            }, ct);
        }
        finally { if (!keep && staged is not null) storage.Discard(staged); }
    }

    public async Task<OutputPeriodDetail> Review(Actor actor, Guid id, OutputReview request, string action, CancellationToken ct)
    {
        if (action == "submit") Staff(actor);
        else if (actor.Role != nameof(UserRole.OperationsManager) || actor.ManagedDepartmentId != actor.DepartmentId)
            throw new BusinessException("FORBIDDEN", 403);
        var reason = action == "return" ? Reason(request.Reason) : null;
        await repository.Period(actor, id, Now, ct);
        return await repository.Write(async () =>
        {
            var period = await repository.LockPeriod(id, ct);
            Open(period);
            if (period.Revision != request.Revision) throw new BusinessException("OUTPUT_STALE");
            var now = Now;
            var current = await repository.Period(actor, id, now, ct);
            if (action != "submit" && (period.Status != VolumeStatus.Confirmed || period.SubmittedRevision != period.Revision))
                throw new BusinessException("OUTPUT_STALE");
            if (action != "return" && (current.Blockers.Count != 0 || current.Lines.Count == 0))
                throw new BusinessException("OUTPUT_BLOCKED", 409, new { blockers = current.Blockers });
            var submitter = period.SubmittedBy;
            switch (action)
            {
                case "submit":
                    if (period.Status != VolumeStatus.Draft) throw new BusinessException("OUTPUT_STALE");
                    period.SubmittedBy = actor.Id;
                    period.SubmittedAt = now;
                    period.SubmittedRevision = period.Revision;
                    period.Status = VolumeStatus.Confirmed;
                    period.ReturnReason = null;
                    break;
                case "return":
                    InvalidateReview(period);
                    period.ReturnReason = reason;
                    break;
                case "lock":
                    ClosePeriod(period, current, actor, now);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(action));
            }
            var title = $"Kỳ sản lượng {period.BillingPeriod} · {current.Period.ContractCode}";
            var missingPrice = current.Warnings.Count > 0;
            var text = action switch
            {
                "submit" => $"{title} chờ xem xét khóa kỳ.",
                "return" => $"{title} cần hoàn thiện. Lý do: {reason}",
                _ => $"{title} đã khóa." + (missingPrice ? " Còn dịch vụ thiếu bảng giá Effective." : ""),
            };
            await repository.Notify(period, actor, action, submitter, text, missingPrice, now, ct);
            await repository.Save(ct);
            await audit.AppendAsync(new AuditEntry(actor.Id, $"OUTPUT_PERIOD_{action.ToUpperInvariant()}", "VolumePeriod", id,
                new { period.Revision, status = period.Status.ToString(), reason, current.Warnings }, null), ct);
            return await repository.Period(actor, id, now, ct);
        }, ct);
    }

    private static void Staff(Actor actor)
    {
        if (actor.Role != nameof(UserRole.OperationsStaff)) throw new BusinessException("FORBIDDEN", 403);
    }

    private async Task<(Contract Contract, string Billing, OutputDraft[] Lines)> Entry(Actor actor, OutputEntry entry, DateTime now, CancellationToken ct)
    {
        Staff(actor);
        if (entry.Lines is not { Length: > 0 and <= 20 } || entry.Lines.Any(line => line is null) ||
            entry.BillingPeriod is not { Length: 7 } billing ||
            !DateOnly.TryParseExact(billing + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new BusinessException("OUTPUT_INVALID", 422);
        return (await repository.InputContract(actor, entry.ContractId, now, ct), billing, entry.Lines);
    }

    private async Task<List<(OutputCheck Check, OutputValidation? Validation)>> ValidateBatch(Actor actor, Contract contract, string billing,
        OutputDraft[] lines, IReadOnlyList<OutputUpload?> uploads, DateTime now, CancellationToken ct)
    {
        if (lines.Length != uploads.Count) throw new BusinessException("OUTPUT_INVALID", 422);
        var signedAt = await repository.SigningCompletedAt(contract, ct);
        var results = new List<(OutputCheck, OutputValidation?)>();
        var seen = new HashSet<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var key = SourceKey(line.SourceKey);
            if (key.Length is < 1 or > 120 || key.Any(char.IsControl))
                results.Add((new(index, "OUTPUT_INVALID", false), null));
            else if (!ValidFile(uploads[index]))
                results.Add((new(index, "INVALID_FILE", false), null));
            else if (!seen.Add(key) || await repository.SourceExists(Document, key, ct))
                results.Add((new(index, "OUTPUT_DUPLICATE", false), null));
            else
                results.Add(await Validate(actor, contract, billing, line, signedAt, now, index, ct));
        }
        return results;
    }

    private async Task<(OutputCheck Check, OutputValidation? Validation)> Validate(Actor actor, Contract contract, string billing,
        OutputDraft line, DateTime? signedAt, DateTime now, int index, CancellationToken ct)
    {
        if (line.ServiceId == Guid.Empty || line.Unit?.Trim().Length is not (> 0 and <= 50) ||
            line.Quantity is not (>= 0 and <= 999999999999999.9999m) || decimal.Round(line.Quantity.Value, 4) != line.Quantity.Value ||
            line.PerformedAt.Year is < 1900 or > 9998)
            return (new(index, "OUTPUT_INVALID", false), null);
        var date = DateOnly.FromDateTime(line.PerformedAt.UtcDateTime.AddHours(7));
        if (date.ToString("yyyy-MM", CultureInfo.InvariantCulture) != billing)
            return (new(index, "OUTPUT_INVALID", false), null);
        if (contract.Status is not (ContractStatus.Signed or ContractStatus.Active or ContractStatus.Expired or ContractStatus.Terminated or ContractStatus.Cancelled))
            return (new(index, "OUTPUT_CONTRACT_NOT_SIGNED", false), null);
        if (signedAt is null)
            return (new(index, "OUTPUT_SIGNING_EVIDENCE_MISSING", false), null);
        if (line.PerformedAt.UtcDateTime < signedAt.Value)
            return (new(index, "OUTPUT_BEFORE_CONTRACT_SIGNING", false), null);
        var facts = await repository.Validate(actor, contract, line with { Unit = line.Unit!.Trim() }, date, now, ct);
        if (facts.Service is null || (facts.Service.RequiresArea && line.AreaId is null))
            return (new(index, "OUTPUT_INVALID", false), null);
        var error = !facts.InTerm ? "OUTPUT_OUTSIDE_TERM"
            : !facts.AreaPermitted ? "OUTPUT_AREA_UNAVAILABLE"
            : !facts.Offered ? "OUTPUT_OUTSIDE_SERVICE" : null;
        return (new(index, error, error is null && !facts.HasPrice), facts);
    }

    private static void RequireBatch(IEnumerable<(OutputCheck Check, OutputValidation? Validation)> result)
    {
        var check = result.Select(x => x.Check).FirstOrDefault(c => c.Error != null);
        if (check?.Error is { } code)
            throw new BusinessException(code, code == "OUTPUT_DUPLICATE" ? 409 : 422, new { line = check.Index + 1 });
    }

    private static void Apply(VolumeLine line, OutputDraft input, Area? area, Actor actor, DateTime now)
    {
        line.ServiceId = input.ServiceId;
        line.AreaId = input.AreaId;
        line.AreaCodeSnapshot = area?.AreaCode;
        line.AreaNameSnapshot = area?.AreaName;
        line.Quantity = input.Quantity!.Value;
        line.Unit = input.Unit!.Trim();
        line.PerformedAt = input.PerformedAt.UtcDateTime;
        line.ConfirmationStatus = Confirmed;
        line.ConfirmedAt = now;
        line.ConfirmedBy = actor.Id;
    }

    private static void Open(VolumePeriod period)
    {
        if (period.Status == VolumeStatus.Locked) throw new BusinessException("OUTPUT_LOCKED");
    }

    private static void InvalidateReview(VolumePeriod period)
    {
        period.Revision++;
        if (period.ActiveUnlockId.HasValue) return;
        period.Status = VolumeStatus.Draft;
        period.SubmittedRevision = null;
        period.SubmittedBy = null;
        period.SubmittedAt = null;
    }

    private static string SourceKey(string? key) => (key ?? "").Trim().ToUpperInvariant();
    private static string Reason(string? value) => value?.Trim() is { Length: > 0 and <= 1000 } reason
        ? reason : throw new BusinessException("OUTPUT_INVALID", 422);
    private static string FileName(string value) => Path.GetFileName(value.Replace('\\', '/'));
    private static bool ValidFile(OutputUpload? upload) => upload is { Length: > 0 and <= 20 * 1024 * 1024 }
        && FileName(upload.Name) is { Length: > 0 and <= 255 } name && !name.Any(char.IsControl) && FileTypes.Contains(Path.GetExtension(name));
    private Task<StagedContractFile> Stage(OutputUpload upload, CancellationToken ct) =>
        storage.StageAsync(upload.Content, FileName(upload.Name), upload.Length, ct);
    private static Attachment File(Guid line, Actor actor, StagedContractFile file, DateTime now) => new()
    {
        AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.VolumeLine, VolumeLineId = line,
        FileName = file.Name, FilePath = file.StorageKey, FileSize = file.Size,
        ContentType = "application/octet-stream", UploadedBy = actor.Id, UploadedAt = now,
    };
    private static string Snapshot(VolumeLine line) => JsonSerializer.Serialize(new
    {
        line.ServiceId, line.AreaId, line.AreaCodeSnapshot, line.AreaNameSnapshot, line.Quantity, line.Unit, line.PerformedAt,
        line.ConfirmationStatus, line.ConfirmedBy, line.ConfirmedAt, line.AreaSourceId, line.AreaSourceRevision,
    }, JsonOptions);
    private static VolumeLineVersion Version(VolumeLine line, Attachment file, Actor actor, DateTime now, string? before = null,
        string? reason = null, Guid? unlock = null) => new()
    {
        VolumeLineId = line.VolumeLineId, Version = line.Version!.Value, BeforeData = before, AfterData = Snapshot(line),
        AttachmentId = file.AttachmentId, Reason = reason, ChangedBy = actor.Id, ChangedAt = now, UnlockId = unlock,
    };
}
