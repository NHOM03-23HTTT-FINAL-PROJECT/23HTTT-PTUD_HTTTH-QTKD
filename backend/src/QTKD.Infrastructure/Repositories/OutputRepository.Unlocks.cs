using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Outputs;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class OutputRepository
{
    private static readonly JsonSerializerOptions UnlockJson = new(JsonSerializerDefaults.Web);
    private IQueryable<OutputUnlock> Unlocks => db.Set<OutputUnlock>();
    private IQueryable<VolumePeriodVersion> Snapshots => db.Set<VolumePeriodVersion>().AsNoTracking();

    public async Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct) =>
        await Attachments.Where(f => f.VolumeLineId == lineId && f.AttachmentId == fileId)
            .Select(f => new FileMetadata(f.AttachmentId, f.FileName, f.FileSize, f.ContentType, f.FilePath)).SingleOrDefaultAsync(ct)
        ?? throw new BusinessException("NOT_FOUND", 404);

    public Task<Guid?> ActiveUnlock(Guid period, CancellationToken ct) =>
        AllPeriods.Where(x => x.VolumePeriodId == period).Select(x => x.ActiveUnlockId).SingleAsync(ct);

    public Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct) =>
        db.Set<OutputUnlockLine>().AnyAsync(x => x.UnlockId == unlock && x.LineId == line, ct);

    public Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct) =>
        Enum.TryParse<UserRole>(actor.Role, out var role)
            ? db.Grants.AnyAsync(x => x.Role == role && x.PermissionCode == permission, ct)
            : Task.FromResult(false);

    public async Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, Guid? id, DateTime now, CancellationToken ct,
        string? code = null, string? status = null, bool includeQueue = false)
    {
        var allowed = actor.Role is nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair)
            && await HasPermission(actor, "outputs.unlock.decide", ct);
        var visible = ScopedPeriods(actor, now);
        var query = Unlocks.AsNoTracking().Where(x => (!period.HasValue || x.PeriodId == period)
            && (!id.HasValue || x.Id == id));
        if (status != null) query = query.Where(x => x.Status == status);
        if (!allowed)
        {
            if (actor.Role != nameof(UserRole.OperationsManager) || actor.ManagedDepartmentId != actor.DepartmentId
                || !await HasPermission(actor, "outputs.lock", ct))
                throw new BusinessException("FORBIDDEN", 403);
            query = query.Where(x => visible.Any(p => p.VolumePeriodId == x.PeriodId));
        }
        var requestedCode = code?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(requestedCode))
        {
            var legacyId = requestedCode.Length == 40 && requestedCode.StartsWith("MK-", StringComparison.Ordinal)
                && Guid.TryParseExact(requestedCode[8..], "N", out var parsedId) ? parsedId : (Guid?)null;
            query = query.Where(x => x.PublicCode == requestedCode || x.Id == legacyId);
        }
        var rows = await (from x in query
                          join p in AllPeriods on x.PeriodId equals p.VolumePeriodId
                          join c in db.Contracts on p.ContractId equals c.ContractId
                          join s in db.UserAccounts on x.SubmittedBy equals s.UserId
                          from d in db.UserAccounts.Where(u => u.UserId == x.DecidedBy).DefaultIfEmpty()
                          from o in db.UserAccounts.Where(u => u.UserId == x.OpenedBy).DefaultIfEmpty()
                          orderby x.SubmittedAt descending
                          select new { x, c.ContractCode, p.BillingPeriod, Submitter = s.FullName,
                              Customer = includeQueue
                                  ? db.Set<Customer>().Where(customer => customer.CustomerId == c.CustomerId).Select(customer => customer.CustomerName).FirstOrDefault()
                                  : null,
                              LineCount = includeQueue ? x.Lines.Count : 0,
                              Decider = d == null ? null : d.FullName, Opener = o == null ? null : o.FullName }).ToListAsync(ct);
        return rows.Where(v => string.IsNullOrEmpty(requestedCode) || v.x.PublicCode == requestedCode ||
            $"MK-{v.x.SubmittedAt.AddHours(7).Year}-{v.x.Id:N}".Equals(requestedCode, StringComparison.OrdinalIgnoreCase))
            .Select(v => new OutputUnlockSummary(v.x.Id, v.x.PeriodId, v.x.PublicCode,
                v.ContractCode, v.BillingPeriod, v.x.Status, v.x.BaseVersionId, v.x.ResultVersionId, v.Submitter, v.x.SubmittedAt,
                v.Decider, v.x.DecidedAt, v.x.DecisionNote, v.Opener, v.x.OpenedAt)
            {
                Queue = includeQueue ? new(v.Customer ?? "", v.x.Scope, v.LineCount,
                    (JsonSerializer.Deserialize<OutputPaymentReference[]>(v.x.PaymentReferences, UnlockJson) ?? [])
                        .Select(payment => new OutputUnlockQueuePayment(payment.Id, payment.Status)).ToArray()) : null,
            }).ToArray();
    }

    public async Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct)
    {
        var query = tracking ? Unlocks : Unlocks.AsNoTracking();
        return await query.Include(x => x.Lines).Include(x => x.Evidence).AsSplitQuery().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
    }

    public Task<OutputLockedVersion[]> LockedVersions(Guid period, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null)
    {
        var visible = unlockViewer == null ? AllPeriods.Where(p => false) : ScopedPeriods(unlockViewer, asOf ?? DateTime.UtcNow);
        var relocks = Unlocks.AsNoTracking().Where(x => x.PeriodId == period && x.ResultVersionId != null);
        return (from v in Snapshots
                join u in db.UserAccounts on v.LockedBy equals u.UserId
                where v.VolumePeriodId == period
                orderby v.Revision descending
                select new OutputLockedVersion(v.VolumePeriodVersionId, v.Revision, v.LockedAt, u.FullName)
                {
                    IsRelock = relocks.Any(x => x.ResultVersionId == v.VolumePeriodVersionId),
                    RelockRequestCode = (from request in relocks
                                         where request.ResultVersionId == v.VolumePeriodVersionId
                                             && visible.Any(p => p.VolumePeriodId == period)
                                         select request.PublicCode).FirstOrDefault(),
                }).ToArrayAsync(ct);
    }

    public async Task<string> LockedSnapshot(Guid period, Guid version, CancellationToken ct) =>
        await Snapshots.Where(x => x.VolumePeriodId == period && x.VolumePeriodVersionId == version)
            .Select(x => x.Snapshot).SingleOrDefaultAsync(ct) ?? throw new BusinessException("NOT_FOUND", 404);

    public Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct) =>
        AllLines.Where(line => ids.Contains(line.VolumeLineId)).ToDictionaryAsync(line => line.VolumeLineId, line => line.PublicCode, ct);

    public Task<OutputPaymentReference[]> PaymentReferences(Guid period, Guid[]? lines, CancellationToken ct) =>
        ReadPaymentReferences(db.Set<PaymentStatement>().AsNoTracking().Where(p => p.VolumePeriodId == period), lines, ct);

    public async Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid period, Guid version, Guid? line, Guid? statement,
        CancellationToken ct)
    {
        var query = db.Set<PaymentStatement>().AsNoTracking().Where(p => p.VolumePeriodId == period && p.VolumePeriodVersionId == version);
        if (statement is { } statementId) query = query.Where(p => p.StatementId == statementId);
        if (line is { } lineId)
            query = query.Where(p => db.Set<PaymentStatementLine>().Any(row => row.StatementId == p.StatementId && row.VolumeLineId == lineId));

        var managesAccounting = actor.ManagedDepartmentId == actor.DepartmentId &&
            await db.Departments.AnyAsync(d => d.DepartmentId == actor.DepartmentId && d.Code == "KTOAN" && d.ManagerId == actor.Id, ct);
        if (!managesAccounting)
        {
            var rounds = db.Set<ApprovalRound>().Where(r => r.RecordType == QTKD.Domain.Enums.DocumentRecordType.PaymentStatement);
            var steps = db.Set<ApprovalStep>();
            query = query.Where(p => p.CreatedBy == actor.Id || rounds.Any(r => r.StatementId == p.StatementId
                && !rounds.Any(later => later.StatementId == p.StatementId && later.RoundNo > r.RoundNo)
                && steps.Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id)));
        }
        return await ReadPaymentReferences(query, line is { } selectedLine ? [selectedLine] : null, ct);
    }

    private async Task<OutputPaymentReference[]> ReadPaymentReferences(IQueryable<PaymentStatement> source, Guid[]? lines, CancellationToken ct)
    {
        var payments = await (from p in source
                              from v in Snapshots.Where(v => v.VolumePeriodVersionId == p.VolumePeriodVersionId).DefaultIfEmpty()
                              orderby p.StatementId
                              select new { p.StatementId, p.VolumePeriodVersionId, p.Status, Revision = v == null ? (int?)null : v.Revision })
            .ToArrayAsync(ct);
        var ids = payments.Select(p => p.StatementId).ToArray();
        var refs = (await db.Set<PaymentStatementLine>().AsNoTracking().Where(x => ids.Contains(x.StatementId))
            .Select(x => new { x.StatementId, x.VolumeLineId }).ToArrayAsync(ct)).ToLookup(x => x.StatementId, x => x.VolumeLineId);
        return payments.Select(p => new OutputPaymentReference(p.StatementId, p.VolumePeriodVersionId, p.Revision, p.Status.ToString(),
                refs[p.StatementId].Where(id => lines == null || lines.Contains(id)).Distinct().Order().ToArray()))
            .ToArray();
    }

    public async Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid period, Guid[] lines, CancellationToken ct)
    {
        var match = await Unlocks.AsNoTracking()
            .Where(x => x.PeriodId == period && (x.Status == "Pending" || x.Status == "Approved" || x.Status == "Adjusting")
                && x.Lines.Any(l => lines.Contains(l.LineId)))
            .OrderBy(x => x.SubmittedAt)
            .Select(x => new { x.Id, Lines = x.Lines.Where(l => lines.Contains(l.LineId)).Select(l => l.LineId).ToArray() })
            .FirstOrDefaultAsync(ct);
        return match == null ? null : (match.Id, match.Lines);
    }

    public Task<OutputUnlock[]> CurrentUnlocks(Guid period, Guid except, CancellationToken ct) =>
        Unlocks.Where(x => x.PeriodId == period && x.Id != except && (x.Status == "Pending" || x.Status == "Approved")).ToArrayAsync(ct);

    public void AddUnlock(OutputUnlock request) => db.Add(request);

    public async Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct)
    {
        var users = db.UserAccounts.Where(u => u.Status == UserStatus.Active);
        var recipients = action switch
        {
            "submit" => users.Where(u => (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair)
                && db.Grants.Any(g => g.Role == u.Role && g.PermissionCode == "outputs.unlock.decide")),
            "decide" => users.Where(u => u.UserId == request.SubmittedBy),
            "stale" => users.Where(u => u.UserId == request.SubmittedBy || u.UserId == request.DecidedBy),
            "relock" => users.Where(u => u.Role == UserRole.Accountant
                && db.Grants.Any(g => g.Role == u.Role && g.PermissionCode == "outputs.view")),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        foreach (var recipient in await recipients.Select(u => u.UserId).ToArrayAsync(ct))
            db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.VolumePeriod,
                RecordId = request.PeriodId, Content = message, SendStatus = SendStatus.Pending, CreatedAt = now,
                SourceEventKey = $"outputs:unlock:{request.Id:N}:{action}",
            });
    }

    public async Task<string> HistoryAccess(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct)
    {
        var accountant = actor.Role == nameof(UserRole.Accountant);
        var periods = accountant
            ? AllPeriods.Where(p => p.Status == Domain.Enums.VolumeStatus.Locked)
            : line.HasValue ? AllPeriods : ScopedPeriods(actor, now);
        var row = await periods.SingleOrDefaultAsync(p => p.VolumePeriodId == period, ct);
        if (row == null || (line.HasValue && (await VisibleHistoryLines(actor, period, line, now, ct)).Length == 0))
            throw new BusinessException("NOT_FOUND", 404);
        return row.ActiveUnlockId.HasValue ? "Adjusting" : row.Status.ToString();
    }

    public Task<Guid[]> VisibleHistoryLines(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct)
    {
        var source = actor.Role == nameof(UserRole.Accountant) ? AllLines : ScopedLines(actor, now);
        return source.Where(l => l.VolumePeriodId == period && (!line.HasValue || l.VolumeLineId == line))
            .Select(l => l.VolumeLineId).ToArrayAsync(ct);
    }

    public async Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct)
    {
        var ids = versions.Keys.ToArray();
        var rows = await (from v in db.Set<VolumeLineVersion>().AsNoTracking()
                          join u in db.UserAccounts on v.ChangedBy equals u.UserId
                          where ids.Contains(v.VolumeLineId) && v.BeforeData != null
                          orderby v.ChangedAt descending, v.Version descending
                          select new { v, u.FullName }).ToArrayAsync(ct);
        return rows.Where(x => x.v.Version <= versions[x.v.VolumeLineId]).Select(x =>
            new OutputVersionChange(x.v.VolumeLineId, x.v.Version, ParseSnapshot(x.v.BeforeData!), ParseSnapshot(x.v.AfterData),
                x.v.Reason, x.FullName, x.v.ChangedAt, x.v.AttachmentId, x.v.UnlockId)).ToArray();
    }

    private static JsonElement ParseSnapshot(string value)
    {
        using var doc = JsonDocument.Parse(value);
        return doc.RootElement.Clone();
    }

    public Task<OutputLockBlocker[]> LockBlockers(Guid period, CancellationToken ct) =>
        (from l in AllLines
         where l.VolumePeriodId == period
         from reason in db.Set<OutputReconciliationHold>().Where(h => h.LineId == l.VolumeLineId && h.ClosedAt == null)
         select new OutputLockBlocker(l.VolumeLineId, "RECONCILIATION_OPEN")).ToArrayAsync(ct);

    public Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct) =>
        db.Set<OutputReconciliationHold>().SingleOrDefaultAsync(x => x.LineId == line && x.ClosedAt == null, ct);

    public void AddHold(OutputReconciliationHold hold) => db.Add(hold);
}
