using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class OutputRepository(QtkdDbContext db, AppendixEffectivity appendices) : IOutputRepository
{
    private IQueryable<VolumePeriod> AllPeriods => db.Set<VolumePeriod>().AsNoTracking();
    private IQueryable<VolumeLine> AllLines => db.Set<VolumeLine>().AsNoTracking();
    private IQueryable<Attachment> Attachments => db.Set<Attachment>().AsNoTracking();

    private IQueryable<Guid> AssignedAreas(Actor actor, DateTime at)
    {
        var people = db.UserAccounts.Where(u => u.DepartmentId == actor.DepartmentId && u.Status == UserStatus.Active);
        return db.AreaAssignments.Where(a => a.FromDate <= at && (a.ToDate == null || a.ToDate > at))
            .Where(a => actor.Role == nameof(UserRole.OperationsStaff)
                ? a.UserId == actor.Id : people.Any(u => u.UserId == a.UserId))
            .Select(a => a.AreaId);
    }

    private static bool IsAccountingViewer(Actor actor) =>
        actor.Role is nameof(UserRole.Accountant) or nameof(UserRole.AccountingManager);

    private IQueryable<VolumeLine> ScopedLines(Actor actor, DateTime now)
    {
        if (IsAccountingViewer(actor))
            return AllLines.Where(l => AllPeriods.Any(p => p.VolumePeriodId == l.VolumePeriodId && p.Status == VolumeStatus.Locked && p.ActiveUnlockId == null));
        if (actor.Role is not (nameof(UserRole.OperationsStaff) or nameof(UserRole.OperationsManager)))
            return AllLines.Where(l => false);
        var areaIds = AssignedAreas(actor, now);
        var staff = actor.Role == nameof(UserRole.OperationsStaff);
        return AllLines.Where(l => l.AreaId.HasValue ? areaIds.Contains(l.AreaId.Value)
            : staff ? l.RecordedBy == actor.Id
            : db.UserAccounts.Any(u => u.UserId == l.RecordedBy && u.DepartmentId == actor.DepartmentId));
    }

    private IQueryable<VolumePeriod> ScopedPeriods(Actor actor, DateTime now)
    {
        if (IsAccountingViewer(actor)) return AllPeriods.Where(p => p.Status == VolumeStatus.Locked);
        var visible = ScopedLines(actor, now);
        return AllPeriods.Where(p => visible.Any(l => l.VolumePeriodId == p.VolumePeriodId)
            && !AllLines.Any(l => l.VolumePeriodId == p.VolumePeriodId && !visible.Any(v => v.VolumeLineId == l.VolumeLineId)));
    }

    private IQueryable<Contract> EligibleContracts(Actor actor, DateTime now)
    {
        var visible = ScopedLines(actor, now);
        var periods = AllPeriods.Where(p => visible.Any(l => l.VolumePeriodId == p.VolumePeriodId));
        var contracts = db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract);
        if (actor.Role != nameof(UserRole.OperationsStaff))
            return contracts.Where(c => periods.Any(p => p.ContractId == c.ContractId));
        var areas = AssignedAreas(actor, now);
        return contracts.Where(c => periods.Any(p => p.ContractId == c.ContractId) ||
            db.Set<ContractItem>().Any(i =>
                (i.ContractId == c.ContractId || db.Contracts.Any(a => a.ContractId == i.ContractId && a.ParentContractId == c.ContractId
                    && a.DocumentType == ContractDocumentType.Appendix && (a.Status == ContractStatus.Signed || a.Status == ContractStatus.Active)))
                && (i.AreaId == null || areas.Contains(i.AreaId.Value))));
    }

    public async Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct)
    {
        var contracts = await (from c in EligibleContracts(actor, now)
                               join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                               orderby c.ContractCode
                               select new OutputContract(c.ContractId, c.ContractCode, customer.CustomerId, customer.CustomerName)).ToListAsync(ct);
        var lines = ScopedLines(actor, now);
        var canRecord = actor.Role == nameof(UserRole.OperationsStaff);
        var services = await db.Services.AsNoTracking().Where(s => canRecord || lines.Any(l => l.ServiceId == s.ServiceId))
            .OrderBy(s => s.ServiceName).Select(s => new OutputChoice(s.ServiceId, s.ServiceName, s.Unit)).ToListAsync(ct);
        var assigned = AssignedAreas(actor, now);
        var areas = await db.Areas.AsNoTracking().Where(a => (canRecord && assigned.Contains(a.AreaId)) || lines.Any(l => l.AreaId == a.AreaId))
            .OrderBy(a => a.AreaName).Select(a => new OutputChoice(a.AreaId, a.AreaCode + " · " + a.AreaName, null)).ToListAsync(ct);
        return new(contracts, services, areas);
    }

    private IQueryable<OutputListItem> Views(IQueryable<VolumeLine> lines, OutputFilter? filter = null)
    {
        var results = from l in lines
        join p in AllPeriods on l.VolumePeriodId equals p.VolumePeriodId
        join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
        join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
        join service in db.Services.AsNoTracking() on l.ServiceId equals service.ServiceId
        from area in db.Areas.AsNoTracking().Where(a => a.AreaId == l.AreaId).DefaultIfEmpty()
        from user in db.UserAccounts.AsNoTracking().Where(u => u.UserId == l.RecordedBy).DefaultIfEmpty()
        select new { l, p, c, customer, service, area, user };
        if (filter is not null)
        {
            var ordered = filter.Sort switch
            {
                "code" => SortBy(results, row => row.l.PublicCode),
                "date" => SortBy(results, row => row.l.PerformedAt),
                "contract" => SortBy(results, row => row.c.ContractCode),
                "customer" => SortBy(results, row => row.customer.CustomerName),
                "service" => SortBy(results, row => row.service.ServiceName),
                "area" => SortBy(results, row => row.l.AreaNameSnapshot ?? (row.area == null ? null : row.area.AreaName)),
                "quantity" => SortBy(results, row => row.l.Quantity),
                "source" => SortBy(results, row => row.l.SourceKind),
                "status" => SortBy(results, row => row.l.ConfirmationStatus),
                "lock" => SortBy(results, row => row.p.Status),
                _ => results.OrderByDescending(row => row.l.PerformedAt),
            };
            const int pageSize = 10;
            results = ordered.ThenBy(row => row.l.VolumeLineId).Skip((filter.Page - 1) * pageSize).Take(pageSize);
        }

        IOrderedQueryable<T> SortBy<T, TKey>(IQueryable<T> source, System.Linq.Expressions.Expression<Func<T, TKey>> key) =>
            filter?.Descending == true ? source.OrderByDescending(key) : source.OrderBy(key);

        return from row in results
               let l = row.l
               let p = row.p
               let c = row.c
               let customer = row.customer
               let service = row.service
               let area = row.area
               let user = row.user
        select new OutputListItem(l.VolumeLineId, l.PublicCode, p.VolumePeriodId, c.ContractCode, customer.CustomerName,
            p.BillingPeriod, p.ActiveUnlockId != null ? "Adjusting" : p.Status.ToString(), service.ServiceId, service.ServiceName, l.AreaId,
            l.AreaCodeSnapshot ?? (area == null ? null : area.AreaCode), l.AreaNameSnapshot ?? (area == null ? null : area.AreaName),
             l.Quantity, l.Unit, l.PerformedAt, l.SourceKind, l.SourceKey, l.ConfirmationStatus,
            user == null ? null : user.FullName, l.RecordedAt, l.Version, l.AreaSourceId, l.AreaSourceRevision)
        {
            ContractId = c.ContractId,
            InUnlockScope = p.ActiveUnlockId == null || db.Set<OutputUnlockLine>().Any(x => x.UnlockId == p.ActiveUnlockId && x.LineId == l.VolumeLineId),
            LockedRevision = p.Status == VolumeStatus.Locked
                ? db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == p.VolumePeriodId).Max(v => (int?)v.Revision)
                : null,
        };
    }

    public async Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct)
    {
        var lines = FilterLines(ScopedLines(actor, now), filters);
        var total = await lines.CountAsync(ct);
        var items = await Views(lines, filters).ToListAsync(ct);
        return (await WithDetails(items, ct), total);
    }

    public async Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct)
    {
        var line = await Views(ScopedLines(actor, now).Where(l => l.VolumeLineId == lineId)).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        return (await WithDetails([line], ct))[0];
    }

    private async Task<List<OutputListItem>> WithDetails(List<OutputListItem> lines, CancellationToken ct)
    {
        var ids = lines.Select(l => l.Id).ToArray();
        var files = await Attachments.Where(f => f.VolumeLineId.HasValue && ids.Contains(f.VolumeLineId.Value))
            .OrderBy(f => f.UploadedAt).Select(f => new { Line = f.VolumeLineId!.Value, File = new OutputFile(f.AttachmentId, f.FileName, f.FileSize, f.UploadedAt) })
            .ToListAsync(ct);
        var grouped = files.ToLookup(f => f.Line, f => f.File);
        var history = await (from version in db.Set<VolumeLineVersion>().AsNoTracking()
                             join user in db.UserAccounts.AsNoTracking() on version.ChangedBy equals user.UserId
                             where ids.Contains(version.VolumeLineId) && version.Version > 1
                             orderby version.Version descending
                             select new { version, user.FullName }).ToListAsync(ct);
        var adjustments = history.ToLookup(v => v.version.VolumeLineId, v => ReadHistory(v.version, v.FullName));
        return lines.Select(line => line with { Files = grouped[line.Id].ToArray(), Adjustments = adjustments[line.Id].ToArray() }).ToList();
    }

    private static OutputHistory ReadHistory(VolumeLineVersion version, string actor)
    {
        using var before = JsonDocument.Parse(version.BeforeData!);
        using var after = JsonDocument.Parse(version.AfterData);
        return new(version.Version, version.Reason!, actor, version.ChangedAt, version.AttachmentId,
            before.RootElement.GetProperty("quantity").GetDecimal(), before.RootElement.GetProperty("unit").GetString()!,
            after.RootElement.GetProperty("quantity").GetDecimal(), after.RootElement.GetProperty("unit").GetString()!);
    }

    public async Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct) =>
        await Attachments.Where(f => f.RecordType == DocumentRecordType.VolumeLine && f.VolumeLineId == lineId && f.AttachmentId == fileId
                && ScopedLines(actor, now).Any(l => l.VolumeLineId == lineId))
            .Select(f => new FileMetadata(f.AttachmentId, f.FileName, f.FileSize, f.ContentType, f.FilePath)).SingleOrDefaultAsync(ct)
        ?? throw new BusinessException("NOT_FOUND", 404);

    private IQueryable<OutputPeriodItem> PeriodViews(IQueryable<VolumePeriod> source, bool includePreparation = false) =>
        from p in source
        join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
        join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
        from user in db.UserAccounts.AsNoTracking().Where(u => u.UserId == p.LockedBy).DefaultIfEmpty()
        from submitter in db.UserAccounts.AsNoTracking().Where(u => u.UserId == p.SubmittedBy).DefaultIfEmpty()
        orderby p.SubmittedRevision.HasValue descending, p.SubmittedAt descending, p.BillingPeriod descending, c.ContractCode
        select new OutputPeriodItem(p.VolumePeriodId, c.ContractCode, customer.CustomerName, p.BillingPeriod, p.Revision,
            p.SubmittedRevision, submitter == null ? null : submitter.FullName, p.SubmittedAt,
            p.ActiveUnlockId != null ? "Adjusting" : p.Status.ToString(), p.ReturnReason, p.LockedAt, user == null ? null : user.FullName,
            db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == p.VolumePeriodId).Max(v => (int?)v.Revision))
        {
            ContractId = includePreparation ? p.ContractId : null,
            CustomerId = includePreparation ? c.CustomerId : null,
        };

    private const string Unreceived = "AREA_SOURCE_UNRECEIVED";

    private sealed class PeriodBlocker
    {
        public required Guid PeriodId { get; init; }
        public required Guid ItemId { get; init; }
        public required string Reason { get; init; }
    }

    // Only pass periods obtained from ScopedPeriods. Each branch yields one row per affected line or source.
    private IQueryable<PeriodBlocker> PeriodBlockers(IQueryable<VolumePeriod> source, bool checkRevisions, bool checkSources)
    {
        var lines = AllLines.Where(l => source.Any(p => p.VolumePeriodId == l.VolumePeriodId));
        IQueryable<PeriodBlocker> ForLines(IQueryable<VolumeLine> affected, string reason) =>
            affected.Select(l => new PeriodBlocker { PeriodId = l.VolumePeriodId, ItemId = l.VolumeLineId, Reason = reason });

        var query = ForLines(lines.Where(l => !Attachments.Any(f => f.VolumeLineId == l.VolumeLineId)), "EVIDENCE_MISSING")
            .Concat(ForLines(lines.Where(l => l.ConfirmationStatus != "Confirmed"), "NOT_CONFIRMED"))
            .Concat(ForLines(lines.Where(l => db.Set<OutputReconciliationHold>()
                .Any(h => h.LineId == l.VolumeLineId && h.ClosedAt == null)), "RECONCILIATION_OPEN"));
        if (checkRevisions)
            query = query.Concat(ForLines(lines.Where(l => AreaSourceVersions
                .Any(s => s.SourceId == l.AreaSourceId && s.Revision > l.AreaSourceRevision)), "AREA_RECHECK_PENDING"));
        if (checkSources)
            query = query.Concat(
                from p in source
                join s in AreaSourceVersions on new { p.ContractId, p.BillingPeriod } equals new { s.ContractId, s.BillingPeriod }
                where s.Revision == 1 && !AllLines.Any(l => l.AreaSourceId == s.SourceId)
                select new PeriodBlocker { PeriodId = p.VolumePeriodId, ItemId = s.SourceId, Reason = Unreceived });
        return query;
    }

    private IQueryable<PeriodBlocker> Blockers(Guid[] periodIds, bool checkRevisions, bool checkSources) =>
        PeriodBlockers(AllPeriods.Where(p => periodIds.Contains(p.VolumePeriodId)), checkRevisions, checkSources);

    public async Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null)
    {
        var scoped = ScopedPeriods(actor, now);
        if (contractId is { } cid) scoped = scoped.Where(p => p.ContractId == cid);
        var periods = await PeriodViews(scoped, includePreparation).ToListAsync(ct);
        if (!includePreparation) return periods;

        // ScopedPeriods already requires at least one visible line and no hidden lines.
        var drafts = periods.Where(p => p.Status == "Draft").Select(p => p.Id).ToArray();
        var counts = drafts.Length == 0 ? [] : await Blockers(drafts, true, true)
            .GroupBy(b => new { b.PeriodId, b.Reason })
            .Select(g => new { g.Key.PeriodId, g.Key.Reason, Count = g.Count() }).ToListAsync(ct);
        var byPeriod = counts.ToLookup(b => b.PeriodId);
        return periods.Select(p => p with
        {
            CanSubmit = p.Status == "Draft" && !byPeriod.Contains(p.Id),
            BlockerSummary = byPeriod[p.Id].ToDictionary(b => b.Reason, b => b.Count),
        }).ToArray();
    }

    public async Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct)
    {
        var scoped = ScopedPeriods(actor, now);
        var facetRows = await (from p in scoped
                               join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
                               join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
                               select new { c.ContractId, c.ContractCode, customer.CustomerId, customer.CustomerName })
            .Distinct()
            .ToListAsync(ct);

        var contracts = facetRows
            .GroupBy(x => x.ContractId)
            .Select(g => g.First())
            .OrderBy(x => x.ContractCode, StringComparer.Ordinal)
            .Select(x => new OutputContract(x.ContractId, x.ContractCode, x.CustomerId, x.CustomerName))
            .ToArray();
        var customers = facetRows
            .GroupBy(x => x.CustomerId)
            .Select(g => g.First())
            .OrderBy(x => x.CustomerName, StringComparer.Ordinal)
            .Select(x => new OutputChoice(x.CustomerId, x.CustomerName))
            .ToArray();

        var query = from p in scoped
                    join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
                    join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
                    select new { p, c, customer };

        if (filter.ContractIds is { Length: > 0 } contractIds)
            query = query.Where(x => contractIds.Contains(x.p.ContractId));
        if (filter.CustomerIds is { Length: > 0 } customerIds)
            query = query.Where(x => customerIds.Contains(x.c.CustomerId));
        if (filter.Search is { Length: > 0 } search)
        {
            var term = $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(x => EF.Functions.ILike(x.c.ContractCode, term, "\\") || EF.Functions.ILike(x.customer.CustomerName, term, "\\"));
        }
        if (filter.From is { Length: > 0 } from)
            query = query.Where(x => string.Compare(x.p.BillingPeriod, from) >= 0);
        if (filter.To is { Length: > 0 } to)
            query = query.Where(x => string.Compare(x.p.BillingPeriod, to) <= 0);

        query = filter.Status switch
        {
            "Draft" => query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft),
            "returned" => query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft && x.p.ReturnReason != null && x.p.ReturnReason != ""),
            "Confirmed" => query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Confirmed),
            "Locked" => query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Locked),
            "Adjusting" => query.Where(x => x.p.ActiveUnlockId != null),
            _ => query,
        };

        var blockers = PeriodBlockers(scoped, checkRevisions: true, checkSources: true);

        if (filter.Condition is "ready" or "blocked")
        {
            var wantBlocked = filter.Condition == "blocked";
            query = query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft &&
                blockers.Any(b => b.PeriodId == x.p.VolumePeriodId) == wantBlocked);
        }

        if (filter.Reasons is { Length: > 0 } reasons)
        {
            query = query.Where(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft &&
                blockers.Any(b => b.PeriodId == x.p.VolumePeriodId && reasons.Contains(b.Reason)));
        }

        var total = await query.CountAsync(ct);
        var totalContracts = await query.Select(x => x.p.ContractId).Distinct().CountAsync(ct);
        var maxPage = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var page = Math.Min(filter.Page, maxPage);

        var ordered = filter.IncludePreparation
            ? query
                .OrderBy(x => x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft && x.p.ReturnReason != null && x.p.ReturnReason != "" ? 0
                    : x.p.ActiveUnlockId == null && x.p.Status == VolumeStatus.Draft
                        ? (blockers.Any(b => b.PeriodId == x.p.VolumePeriodId) ? 1 : 2)
                        : 3)
                .ThenBy(x => x.p.BillingPeriod)
                .ThenBy(x => x.c.ContractCode)
                .ThenBy(x => x.p.VolumePeriodId)
            : query
                .OrderByDescending(x => x.p.SubmittedRevision.HasValue)
                .ThenByDescending(x => x.p.SubmittedAt)
                .ThenByDescending(x => x.p.BillingPeriod)
                .ThenBy(x => x.c.ContractCode)
                .ThenBy(x => x.p.VolumePeriodId);

        var pageRows = await (from x in ordered.Skip((page - 1) * pageSize).Take(pageSize)
                              from user in db.UserAccounts.AsNoTracking().Where(u => u.UserId == x.p.LockedBy).DefaultIfEmpty()
                              from submitter in db.UserAccounts.AsNoTracking().Where(u => u.UserId == x.p.SubmittedBy).DefaultIfEmpty()
                              select new OutputPeriodItem(
                                  x.p.VolumePeriodId, x.c.ContractCode, x.customer.CustomerName, x.p.BillingPeriod, x.p.Revision,
                                  x.p.SubmittedRevision, submitter == null ? null : submitter.FullName, x.p.SubmittedAt,
                                  x.p.ActiveUnlockId != null ? "Adjusting" : x.p.Status.ToString(), x.p.ReturnReason, x.p.LockedAt,
                                  user == null ? null : user.FullName,
                                  db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == x.p.VolumePeriodId).Max(v => (int?)v.Revision))
                              {
                                  ContractId = x.p.ContractId,
                                  CustomerId = x.c.CustomerId,
                              }).ToListAsync(ct);

        var pageContractIds = pageRows.Select(r => r.ContractId!.Value).Distinct().ToArray();
        var contractCounts = pageContractIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await query.Where(x => pageContractIds.Contains(x.p.ContractId))
                .GroupBy(x => x.p.ContractId)
                .Select(g => new { ContractId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ContractId, x => x.Count, ct);

        ILookup<Guid, (string Reason, int Count)>? byPeriod = null;
        if (filter.IncludePreparation)
        {
            var drafts = pageRows.Where(p => p.Status == "Draft").Select(p => p.Id).ToArray();
            var counts = drafts.Length == 0 ? [] : await Blockers(drafts, true, true)
                .GroupBy(b => new { b.PeriodId, b.Reason })
                .Select(g => new { g.Key.PeriodId, g.Key.Reason, Count = g.Count() }).ToListAsync(ct);
            byPeriod = counts.ToLookup(b => b.PeriodId, b => (b.Reason, b.Count));
        }

        var items = pageRows.Select(p => p with
        {
            ContractTotalPeriods = contractCounts.GetValueOrDefault(p.ContractId!.Value, 1),
            CanSubmit = filter.IncludePreparation ? p.Status == "Draft" && !byPeriod!.Contains(p.Id) : null,
            BlockerSummary = filter.IncludePreparation ? byPeriod![p.Id].ToDictionary(b => b.Reason, b => b.Count) : null,
        }).ToArray();

        return new(items, total, totalContracts, page, pageSize, contracts, customers);
    }

    public async Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct)
    {
        var period = await PeriodViews(ScopedPeriods(actor, now).Where(p => p.VolumePeriodId == id)).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        var active = await ActiveUnlock(id, ct);
        if (IsAccountingViewer(actor) && active.HasValue)
        {
            var latest = (await LockedVersions(id, ct)).First();
            using var snapshot = JsonDocument.Parse(await LockedSnapshot(id, latest.Id, ct));
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            var linesAtLock = snapshot.RootElement.GetProperty("lines").Deserialize<OutputListItem[]>(options) ?? [];
            var groupsAtLock = snapshot.RootElement.GetProperty("groups").Deserialize<OutputGroup[]>(options) ?? [];
            return new(period, linesAtLock, [], [], groupsAtLock) { SnapshotVersionId = latest.Id };
        }
        var periodLines = await Views(ScopedLines(actor, now).Where(l => l.VolumePeriodId == id)).ToListAsync(ct);
        var lines = await WithDetails(periodLines.OrderBy(l => l.PerformedAt).ThenBy(l => l.Id).ToList(), ct);
        var blockers = await Blockers([id], period.Status != "Locked", period.Status is "Draft" or "Confirmed").ToListAsync(ct);
        var blockerDetails = blockers.Where(b => b.Reason != Unreceived)
            .Select(b => new OutputLockBlocker(b.ItemId, b.Reason)).ToArray();
        var blockedLines = blockerDetails.Select(b => b.LineId).ToHashSet();
        var good = lines.Where(l => !blockedLines.Contains(l.Id)).ToList();
        var contract = await AllPeriods.Where(p => p.VolumePeriodId == id).Select(p => p.ContractId).SingleAsync(ct);
        var warnings = new HashSet<string>();
        foreach (var line in good)
            if (line.PerformedAt is DateTime occurred && !await HasPrice(contract, line.ServiceId, line.AreaId, line.Unit!, LocalDate(occurred), ct))
                warnings.Add(line.Service);
        var groups = good.GroupBy(l => new { l.ServiceId, l.AreaId, l.Unit })
            .Select(g => new OutputGroup(g.Key.ServiceId, g.Key.AreaId, g.First().Service, g.First().AreaName, g.Key.Unit!, g.Sum(l => l.Quantity), g.Count()))
            .OrderBy(g => g.Service).ThenBy(g => g.AreaName).ThenBy(g => g.Unit).ToList();
        return new(period, lines, warnings.Order().ToArray(),
            blockers.Select(b => b.ItemId.ToString()).Distinct().ToArray(), groups)
        { ActiveUnlockId = active, BlockerDetails = blockerDetails };
    }

    public async Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct) =>
        await EligibleContracts(actor, now).SingleOrDefaultAsync(c => c.ContractId == id, ct)
        ?? throw new BusinessException("NOT_FOUND", 404);

    public Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct) =>
        db.Set<SigningSession>()
            .Where(session => session.ContractId == contract.ContractId && session.Status == SigningStatus.Succeeded &&
                session.CompanySignedAt != null && session.CustomerSignedAt != null &&
                Attachments.Any(file => file.AttachmentId == session.SignedFileId && file.ContractId == contract.ContractId) &&
                !db.Set<SigningEvidence>().Any(evidence => evidence.SigningSessionId == session.SigningSessionId &&
                    evidence.DocumentVersion != contract.Version))
            .MaxAsync(session => session.CompanySignedAt > session.CustomerSignedAt ? session.CompanySignedAt : session.CustomerSignedAt, ct);

    public async Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.ServiceId == line.ServiceId, ct);
        Area? area = null;
        var areaPermitted = true;
        if (line.AreaId is Guid areaId)
        {
            if (!await AssignedAreas(actor, now).ContainsAsync(areaId, ct)) throw new BusinessException("FORBIDDEN", 403);
            area = await db.Areas.AsNoTracking().SingleOrDefaultAsync(a => a.AreaId == areaId, ct);
            areaPermitted = area?.Status == ActiveStatus.Active
                && await db.AreaServices.AnyAsync(a => a.AreaId == areaId && a.ServiceId == line.ServiceId, ct);
        }
        var effects = await appendices.Effects(contract.ContractId, ct);
        var end = await appendices.End(contract.ContractId, contract.EndDate, effects, date, ct);
        var inTerm = contract.Status != ContractStatus.Cancelled && date >= contract.StartDate && date <= end;
        var offered = false;
        if (service != null && inTerm)
        {
            var key = new ServiceAdjustment(service.ServiceCode, area?.AreaCode, "add").Key;
            var original = await db.Set<ContractItem>().AnyAsync(i => i.ContractId == contract.ContractId && i.ServiceId == line.ServiceId && i.AreaId == line.AreaId, ct);
            offered = ContractEffectivity.Services(original ? [key] : [], ContractEffectivity.Applicable(effects, date, end)).Contains(key);
        }
        return new(service, area, areaPermitted, inTerm, offered, offered && await HasPrice(contract.ContractId, line.ServiceId, line.AreaId, line.Unit!, date, ct));
    }

    private Task<bool> HasPrice(Guid contract, Guid service, Guid? area, string unit, DateOnly date, CancellationToken ct) =>
        (from l in db.Set<PriceListLine>()
         join p in db.Set<PriceList>() on l.PriceListId equals p.PriceListId
         where l.ContractId == contract && l.ServiceId == service && (l.AreaId == null || l.AreaId == area) && l.Unit == unit &&
               (p.Status == PriceListStatus.Effective || p.Status == PriceListStatus.Superseded || p.Status == PriceListStatus.Expired) &&
               (l.AppliedFrom ?? p.EffectiveFrom) <= date && date <= (l.AppliedTo ?? p.EffectiveTo)
         select l.LineId).AnyAsync(ct);

    public Task<bool> SourceExists(string kind, string key, CancellationToken ct) =>
        AllLines.AnyAsync(l => l.SourceKind == kind && l.SourceKey == key, ct);

    public Task<bool> IsLocked(Guid contractId, string period, CancellationToken ct) =>
        AllPeriods.AnyAsync(p => p.ContractId == contractId && p.BillingPeriod == period && p.Status == VolumeStatus.Locked, ct);

    public async Task<VolumePeriod> LockForEntry(Guid contractId, string period, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO qtkd.volume_period (contract_id, billing_period)
            VALUES ({contractId}, {period}) ON CONFLICT (contract_id, billing_period) DO NOTHING
            """, ct);
        return (await db.Set<VolumePeriod>().FromSqlInterpolated($"""
            SELECT * FROM qtkd.volume_period WHERE contract_id = {contractId} AND billing_period = {period} FOR UPDATE
            """).ToListAsync(ct)).Single();
    }

    public async Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct) =>
        (await db.Set<VolumePeriod>().FromSqlInterpolated($"""
            SELECT * FROM qtkd.volume_period WHERE volume_period_id = {id} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessException("NOT_FOUND", 404);

    public async Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct)
    {
        if (!await ScopedLines(actor, now).AnyAsync(l => l.VolumeLineId == id, ct)) throw new BusinessException("NOT_FOUND", 404);
        return await db.Set<VolumeLine>().SingleAsync(l => l.VolumeLineId == id, ct);
    }

    public async Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await operation();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException) { throw new BusinessException("OUTPUT_STALE"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "volume_line_source_key" })
        { throw new BusinessException("OUTPUT_DUPLICATE"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "area_output_source_reference_key" })
        { throw new BusinessException("OUTPUT_SOURCE_REFERENCE_EXISTS"); }
    }

    public void AddLine(OutputChange change) { db.Add(change.Line); AddAdjustment(change.File, change.Version); }
    public void AddAdjustment(Attachment file, VolumeLineVersion version) { db.Add(file); db.Add(version); }
    public void AddSnapshot(VolumePeriodVersion snapshot) => db.Add(snapshot);

    public async Task Notify(VolumePeriod period, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct)
    {
        var users = db.UserAccounts.Where(u => u.Status == UserStatus.Active && u.UserId != actor.Id);
        var managers = db.Departments.Where(d => d.DepartmentId == actor.DepartmentId).Select(d => d.ManagerId);
        var owners = db.Contracts.Where(c => c.ContractId == period.ContractId).Select(c => c.OwnerId);
        var targets = action switch
        {
            "submit" => users.Where(u => managers.Contains(u.UserId) && u.Role == UserRole.OperationsManager &&
                db.Grants.Any(g => g.Role == u.Role && g.PermissionCode == "outputs.lock")),
            "return" => users.Where(u => u.UserId == submitter),
            "lock" => users.Where(u => ((u.Role == UserRole.Accountant || u.Role == UserRole.AccountingManager)
                    && db.Grants.Any(g => g.Role == u.Role && g.PermissionCode == "outputs.view"))
                || (missingPrice && owners.Contains(u.UserId))),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        var recipients = await targets.Select(u => u.UserId).ToArrayAsync(ct);
        foreach (var recipient in recipients)
            db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.VolumePeriod,
                RecordId = period.VolumePeriodId, Content = text, SendStatus = SendStatus.Pending, CreatedAt = now,
                SourceEventKey = $"outputs:{period.VolumePeriodId:N}:{period.Revision}:{action}",
            });
    }

    public Task Save(CancellationToken ct) => db.SaveChangesAsync(ct);

    public static DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(7));
    private static DateTime LocalMidnight(DateOnly date) => date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
}
