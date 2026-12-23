using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed class PaymentRepository(QtkdDbContext db, IAppendixEffectivity appendices) : IPaymentRepository
{
    public async Task CaptureBoardSigningAsync(PaymentStatement statement, ApprovalRound round, ApprovalStep step,
        Actor signer, string canvas, DateTime now, CancellationToken ct)
    {
        // Save the completed round so the signing source is the exact approved version.
        // The outer IdempotentAsync transaction commits approval and signature together.
        await db.SaveChangesAsync(ct);
        var source = await new PaymentWorkflowRepository(db, TimeProvider.System).SigningSource(statement.StatementId, ct);
        var account = await db.UserAccounts.AsNoTracking().SingleAsync(user => user.UserId == signer.Id, ct);
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"payment-approval:{round.RoundId:D}:{step.StepId:D}"))[..16]);
        var snapshot = JsonSerializer.Serialize(source.Document);
        var pinned = JsonNode.Parse(snapshot)!.AsObject();
        pinned["signApproval"] = JsonSerializer.SerializeToNode(new SignApproval(round.RoundId, step.StepId, statement.Version));
        pinned["companySignerRole"] = source.CompanySignerRole?.ToString();
        var (evidence, _, _) = CompanyFirstSigning.CreateEvidence(id, statement.Version, pinned.ToJsonString(),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))), account.FullName, account.CompanyEmail,
            now, now.AddHours(168));
        var session = CompanyFirstSigning.CreateSession(id, DocumentRecordType.PaymentStatement, statement.StatementId,
            signer.Id, source.Document.Representative, source.CustomerEmail ?? "", statement.CreatedBy, now);
        CompanyFirstSigning.SignCompany(session, evidence, canvas, now);
        db.AddRange(session, evidence);
        await db.SaveChangesAsync(ct);
    }

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static readonly PaymentStatus[] Processing =
        [PaymentStatus.Draft, PaymentStatus.Calculated, PaymentStatus.Reconciled, PaymentStatus.Submitted, PaymentStatus.Approved,
         PaymentStatus.Signing, PaymentStatus.Signed, PaymentStatus.Revision];
    private static readonly PaymentStatus[] InProgress =
        [PaymentStatus.Draft, PaymentStatus.Calculated, PaymentStatus.Reconciled, PaymentStatus.Revision];
    private static readonly PaymentStatus[] InApproval =
        [PaymentStatus.Submitted, PaymentStatus.Approved, PaymentStatus.Signing, PaymentStatus.Signed];
    private static readonly PriceListStatus[] Priced = [PriceListStatus.Effective, PriceListStatus.Superseded, PriceListStatus.Expired];

    private IQueryable<PaymentStatement> Statements => db.Set<PaymentStatement>().AsNoTracking();

    public async Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct)
    {
        var rows = await (from c in db.Contracts.AsNoTracking()
                          join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
                          where c.DocumentType == ContractDocumentType.Contract
                                && (c.Status == ContractStatus.Active || c.Status == ContractStatus.Expired)
                          orderby customer.CustomerName, c.ContractCode
                          select new
                          {
                              c.ContractId, c.ContractCode, c.Status, customer.CustomerId, customer.CustomerName,
                              Suspended = customer.Status == ActiveStatus.Suspended,
                              Periods = db.Set<VolumePeriod>().Where(p => p.ContractId == c.ContractId && p.Status == VolumeStatus.Locked
                                      && p.ActiveUnlockId == null
                                      && !Statements.Any(s => s.ContractId == c.ContractId && s.BillingPeriod == p.BillingPeriod
                                          && (Processing.Contains(s.Status) || s.Status == PaymentStatus.Issued)))
                                  .OrderByDescending(p => p.BillingPeriod).Select(p => p.BillingPeriod).ToList(),
                          }).ToListAsync(ct);
        return rows.Select(r => new PaymentContractOption(r.ContractId, r.ContractCode, r.Status.ToString(), r.CustomerId, r.CustomerName,
            r.Suspended, r.Periods)).ToList();
    }

    public async Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct)
    {
        // Lock first so every value below is read after any concurrent unlock has finished.
        if (lockPeriod)
            await db.Set<VolumePeriod>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.volume_period WHERE contract_id = {contractId} AND billing_period = {period} FOR UPDATE
                """).AsNoTracking().ToListAsync(ct);
        return (await SourcesAsync([(contractId, period)], ct)).GetValueOrDefault((contractId, period));
    }

    public async Task<IReadOnlyDictionary<(Guid ContractId, string Period), PaymentSource>> SourcesAsync(
        IReadOnlyCollection<(Guid ContractId, string Period)> keys, CancellationToken ct)
    {
        var sources = new Dictionary<(Guid ContractId, string Period), PaymentSource>();
        var requested = keys.Select(k => k.ContractId).Distinct().ToList();
        var contracts = await (from k in db.Contracts.AsNoTracking()
                               join u in db.Set<Customer>().AsNoTracking() on k.CustomerId equals u.CustomerId
                               where requested.Contains(k.ContractId) && k.DocumentType == ContractDocumentType.Contract
                               select new { Contract = k, Customer = u }).ToDictionaryAsync(r => r.Contract.ContractId, ct);
        var wanted = keys.Distinct().Where(k => contracts.ContainsKey(k.ContractId)).ToList();
        if (wanted.Count == 0) return sources;

        var ids = contracts.Keys.ToList();
        var periods = wanted.Select(k => k.Period).Distinct().ToList();
        var ends = await appendices.EffectiveEndsAsync(wanted.Select(k => (k.ContractId, Range(k.Period).End)).ToList(), ct);

        var volumes = await db.Set<VolumePeriod>().AsNoTracking().Where(p => ids.Contains(p.ContractId) && periods.Contains(p.BillingPeriod))
            .Select(p => new
            {
                Period = p,
                LockedRevision = db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == p.VolumePeriodId).Max(v => (int?)v.Revision),
                LockedByName = db.UserAccounts.Where(u => u.UserId == p.LockedBy).Select(u => u.FullName).SingleOrDefault(),
            }).ToDictionaryAsync(v => (v.Period.ContractId, v.Period.BillingPeriod), ct);
        var volumeIds = volumes.Values.Select(v => v.Period.VolumePeriodId).ToList();
        var volumeLines = (await (from l in db.Set<VolumeLine>().AsNoTracking()
                                  join s in db.Services.AsNoTracking() on l.ServiceId equals s.ServiceId
                                  from a in db.Areas.AsNoTracking().Where(a => a.AreaId == l.AreaId).DefaultIfEmpty()
                                  where volumeIds.Contains(l.VolumePeriodId)
                                  orderby s.ServiceName, l.AreaCodeSnapshot, l.VolumeLineId
                                  select new
                                  {
                                      Line = l, s.ServiceName, s.IsMandatory, ServiceUnit = s.Unit,
                                      AreaCode = l.AreaCodeSnapshot ?? (a == null ? null : a.AreaCode),
                                  }).ToListAsync(ct)).ToLookup(v => v.Line.VolumePeriodId);

        // Lists without lines are kept: they still count as a price list for the period.
        var prices = (await (from p in db.Set<PriceList>().AsNoTracking()
                             from l in db.Set<PriceListLine>().AsNoTracking().Where(l => l.PriceListId == p.PriceListId).DefaultIfEmpty()
                             where ids.Contains(p.ContractId) && Priced.Contains(p.Status)
                             select new { List = p, Line = l }).ToListAsync(ct)).ToLookup(x => x.List.ContractId);

        var statements = (await Statements.Where(s => ids.Contains(s.ContractId) && periods.Contains(s.BillingPeriod)
                    && (Processing.Contains(s.Status) || s.Status == PaymentStatus.Issued))
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new { s.ContractId, s.BillingPeriod, s.StatementId, s.Code, s.Status }).ToListAsync(ct))
            .ToLookup(s => (s.ContractId, s.BillingPeriod), s => new PaymentExisting(s.StatementId, s.Code, s.Status));

        foreach (var key in wanted)
        {
            var (start, end) = Range(key.Period);
            var c = contracts[key.ContractId].Contract;
            var customer = contracts[key.ContractId].Customer;
            var contract = new PaymentContract(c.ContractId, c.ContractCode, c.Status, c.StartDate, ends[(key.ContractId, end)], c.OwnerId,
                new PaymentCustomer(customer.CustomerId, customer.CustomerName, customer.TaxCode, customer.Address, customer.LegalRepresentative,
                    customer.Status, customer.StatusDecidedAt), c.ContractValue);
            var hasPriceList = prices[key.ContractId].Any(x => (x.List.AppliedFrom ?? x.List.EffectiveFrom) <= end
                && (x.List.AppliedTo ?? x.List.EffectiveTo) >= start);

            PaymentPeriod? periodInfo = null;
            var lines = new List<PaymentSourceLine>();
            if (volumes.TryGetValue(key, out var found))
            {
                var volume = found.Period;
                periodInfo = new PaymentPeriod(volume.VolumePeriodId, volume.Status, found.LockedRevision, found.LockedByName, volume.LockedAt,
                    volume.ActiveUnlockId);
                foreach (var v in volumeLines[volume.VolumePeriodId])
                {
                    var unit = v.Line.Unit ?? v.ServiceUnit;
                    var day = v.Line.PerformedAt is { } at ? OutputRepository.LocalDate(at) : start;
                    if (day < start) day = start;
                    if (day > end) day = end;
                    var price = prices[key.ContractId].Where(x => x.Line is not null && x.Line.ServiceId == v.Line.ServiceId
                            && (x.Line.AreaId == null || x.Line.AreaId == v.Line.AreaId) && x.Line.Unit == unit
                            && (x.Line.AppliedFrom ?? x.List.EffectiveFrom) <= day && day <= (x.Line.AppliedTo ?? x.List.EffectiveTo))
                        .OrderByDescending(x => x.Line.AreaId == v.Line.AreaId).ThenByDescending(x => x.List.EffectiveFrom).ThenByDescending(x => x.List.VersionNo)
                        .Select(x => new PaymentPrice(x.Line.LineId, x.List.PriceListId, x.List.PriceListCode, x.List.VersionNo, x.List.EffectiveFrom,
                            x.Line.UnitPrice, x.Line.TaxRate))
                        .FirstOrDefault();
                    lines.Add(new PaymentSourceLine(v.Line.VolumeLineId, v.Line.ServiceId, v.ServiceName, v.IsMandatory, v.Line.AreaId, v.AreaCode,
                        unit, v.Line.Quantity, price));
                }
            }

            var existing = statements[key];
            sources[key] = new PaymentSource(contract, periodInfo, lines, hasPriceList,
                existing.FirstOrDefault(s => s.Status != PaymentStatus.Issued), existing.FirstOrDefault(s => s.Status == PaymentStatus.Issued));
        }
        return sources;
    }

    private static (DateOnly Start, DateOnly End) Range(string period)
    {
        var start = DateOnly.ParseExact(period + "-01", "yyyy-MM-dd", null);
        return (start, start.AddMonths(1).AddDays(-1));
    }

    public async Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(Actor actor, PaymentListQuery query, CancellationToken ct)
    {
        var statements = actor.Role == "Accountant"
            ? PaymentWorkflowRepository.AccountantStatements(db, actor.Id)
            : Statements;
        var rows = from s in statements
                   join c in db.Contracts.AsNoTracking() on s.ContractId equals c.ContractId
                   select new { S = s, c.ContractCode };
        if (!string.IsNullOrWhiteSpace(query.ContractCode))
        {
            var contractCode = query.ContractCode.Trim();
            rows = rows.Where(r => r.ContractCode == contractCode);
        }
        if (query.Search is { } search)
        {
            var pattern = $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            rows = rows.Where(r => EF.Functions.ILike(r.S.Code, pattern) || EF.Functions.ILike(r.S.CustomerNameSnapshot, pattern)
                || EF.Functions.ILike(r.ContractCode, pattern));
        }
        if (query.Period is { } period) rows = rows.Where(r => r.S.BillingPeriod == period);
        if (!string.IsNullOrEmpty(query.Status) && Enum.TryParse<PaymentStatus>(query.Status, out var status))
            rows = rows.Where(r => r.S.Status == status);

        if (query.Statuses is { Length: > 0 } requestedStatuses)
        {
            var statuses = requestedStatuses.Select(Enum.Parse<PaymentStatus>).ToArray();
            rows = rows.Where(r => statuses.Contains(r.S.Status));
        }
        // One grouped query instead of one COUNT per tab.
        var byStatus = await rows.GroupBy(r => r.S.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = new PaymentTabCounts(
            byStatus.Sum(x => x.Count),
            byStatus.Where(x => InProgress.Contains(x.Status)).Sum(x => x.Count),
            byStatus.Where(x => InApproval.Contains(x.Status)).Sum(x => x.Count),
            byStatus.Where(x => x.Status == PaymentStatus.Issued).Sum(x => x.Count));
        rows = query.Tab switch
        {
            "processing" => rows.Where(r => InProgress.Contains(r.S.Status)),
            "approval" => rows.Where(r => InApproval.Contains(r.S.Status)),
            "issued" => rows.Where(r => r.S.Status == PaymentStatus.Issued),
            _ => rows,
        };
        var total = query.Tab switch
        {
            "processing" => counts.Processing,
            "approval" => counts.Approval,
            "issued" => counts.Issued,
            _ => counts.All,
        };
        var projected = rows
            .Select(r => new
            {
                r.S, r.ContractCode,
                Latest = db.Set<VolumePeriodVersion>().Where(v => v.VolumePeriodId == r.S.VolumePeriodId).Max(v => (int?)v.Revision),
                Updated = db.AuditLogs.Where(l => l.EntityType == "PaymentStatement" && l.EntityId == r.S.StatementId).Max(l => (DateTime?)l.ActedAt),
            });
        var ordered = (query.Sort, query.Descending) switch
        {
            ("code", false) => projected.OrderBy(r => r.S.Code),
            ("code", true) => projected.OrderByDescending(r => r.S.Code),
            ("customer", false) => projected.OrderBy(r => r.S.CustomerNameSnapshot),
            ("customer", true) => projected.OrderByDescending(r => r.S.CustomerNameSnapshot),
            ("contract", false) => projected.OrderBy(r => r.ContractCode),
            ("contract", true) => projected.OrderByDescending(r => r.ContractCode),
            ("period", false) => projected.OrderBy(r => r.S.BillingPeriod),
            ("period", true) => projected.OrderByDescending(r => r.S.BillingPeriod),
            ("total", false) => projected.OrderBy(r => r.S.TotalAmount),
            ("total", true) => projected.OrderByDescending(r => r.S.TotalAmount),
            ("volume", false) => projected.OrderBy(r => r.S.VolumeRevision),
            ("volume", true) => projected.OrderByDescending(r => r.S.VolumeRevision),
            ("status", false) => projected.OrderBy(r => r.S.Status),
            ("status", true) => projected.OrderByDescending(r => r.S.Status),
            ("updated", false) => projected.OrderBy(r => r.Updated ?? r.S.CreatedAt),
            ("updated", true) => projected.OrderByDescending(r => r.Updated ?? r.S.CreatedAt),
            _ => projected.OrderByDescending(r => r.Updated ?? r.S.CreatedAt),
        };
        var items = await ordered.ThenByDescending(r => r.S.Code)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(ct);
        return (items.Select(r => new PaymentListRow(r.S.StatementId, r.S.Code, r.S.CustomerNameSnapshot, r.ContractCode, r.S.BillingPeriod,
            r.S.TotalAmount, r.S.VolumeRevision, r.Latest, r.S.Status.ToString(), r.Updated ?? r.S.CreatedAt)).ToList(), total, counts);
    }

    public Task<bool> CanReadAsAccountant(string code, Guid accountantId, CancellationToken ct) =>
        PaymentWorkflowRepository.AccountantStatements(db, accountantId).AnyAsync(p => p.Code == code, ct);

    public async Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct)
    {
        var statement = forUpdate
            ? (await db.Set<PaymentStatement>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.payment_statement WHERE payment_statement_code = {code} FOR UPDATE
                """).ToListAsync(ct)).SingleOrDefault()
            : await Statements.SingleOrDefaultAsync(s => s.Code == code, ct);
        if (statement is null) return null;

        var head = await (from c in db.Contracts.AsNoTracking()
                          from p in db.Set<PriceList>().AsNoTracking().Where(p => p.PriceListId == statement.PriceListId)
                          from u in db.UserAccounts.AsNoTracking().Where(u => u.UserId == statement.CreatedBy)
                          from issuer in db.UserAccounts.AsNoTracking().Where(u => u.UserId == statement.IssuedBy).DefaultIfEmpty()
                          where c.ContractId == statement.ContractId
                          select new { c.ContractCode, p.PriceListCode, p.VersionNo, p.EffectiveFrom, u.FullName, IssuedByName = issuer == null ? null : issuer.FullName })
            .SingleAsync(ct);
        var lines = await (from l in db.Set<PaymentStatementLine>().AsNoTracking()
                           join v in db.Set<VolumeLine>().AsNoTracking() on l.VolumeLineId equals v.VolumeLineId
                           join s in db.Services.AsNoTracking() on v.ServiceId equals s.ServiceId
                           join p in db.Set<PriceListLine>().AsNoTracking() on l.PriceListLineId equals p.LineId
                           from a in db.Areas.AsNoTracking().Where(a => a.AreaId == v.AreaId).DefaultIfEmpty()
                           where l.StatementId == statement.StatementId
                           orderby s.ServiceName, v.AreaCodeSnapshot, l.VolumeLineId
                           select new PaymentStatementLineRecord(l, s.ServiceName, v.AreaCodeSnapshot ?? (a == null ? null : a.AreaCode), p.Unit, p.TaxRate))
            .ToListAsync(ct);
        return new PaymentStatementRecord(statement, head.ContractCode, head.FullName, head.PriceListCode, head.VersionNo, head.EffectiveFrom, lines, head.IssuedByName);
    }

    public async Task<PaymentLifecycleData> LifecycleAsync(Guid statementId, bool lockRunningRound, CancellationToken ct)
    {
        var statement = await Statements.SingleOrDefaultAsync(s => s.StatementId == statementId, ct);
        if (statement is null) return PaymentLifecycleData.Empty;

        var reconciliation = await db.Set<Reconciliation>().AsNoTracking()
            .Where(r => r.StatementId == statementId)
            .OrderByDescending(r => r.CompletedAt ?? r.SentToCustomerAt ?? r.PriceConfirmedAt ?? r.VolumeConfirmedAt)
            .FirstOrDefaultAsync(ct);

        var pendingRequest = await db.Set<ChangeRequest>().AsNoTracking()
            .Where(r => r.RecordType == DocumentRecordType.PaymentStatement
                        && r.StatementId == statementId
                        && r.Status == ChangeRequestStatus.Pending)
            .OrderByDescending(r => r.RequestedAt)
            .FirstOrDefaultAsync(ct);

        List<ApprovalRound> rounds;
        List<ApprovalStep> steps;
        if (lockRunningRound)
        {
            rounds = await db.Set<ApprovalRound>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.approval_round
                WHERE record_type = 'PaymentStatement' AND payment_statement_id = {statementId}
                ORDER BY round_no
                FOR UPDATE
                """).ToListAsync(ct);
            var roundIds = rounds.Select(r => r.RoundId).ToList();
            steps = roundIds.Count == 0
                ? []
                : await db.Set<ApprovalStep>()
                    .Where(s => roundIds.Contains(s.RoundId))
                    .OrderBy(s => s.StepOrder)
                    .ToListAsync(ct);
        }
        else
        {
            rounds = await db.Set<ApprovalRound>().AsNoTracking()
                .Where(r => r.RecordType == DocumentRecordType.PaymentStatement && r.StatementId == statementId)
                .OrderBy(r => r.RoundNo)
                .ToListAsync(ct);
            var roundIds = rounds.Select(r => r.RoundId).ToList();
            steps = roundIds.Count == 0
                ? []
                : await db.Set<ApprovalStep>().AsNoTracking()
                    .Where(s => roundIds.Contains(s.RoundId))
                    .OrderBy(s => s.StepOrder)
                    .ToListAsync(ct);
        }

        var original = statement.OriginalStatementId is { } origId
            ? await Statements.Where(s => s.StatementId == origId)
                .Select(s => new PaymentStatementRef(s.StatementId, s.Code, s.Status.ToString(), s.IssuedAt))
                .SingleOrDefaultAsync(ct)
            : null;

        var adjustedBy = await Statements
            .Where(s => s.OriginalStatementId == statementId && s.Status == PaymentStatus.Issued)
            .OrderByDescending(s => s.IssuedAt ?? s.CreatedAt)
            .Select(s => new PaymentStatementRef(s.StatementId, s.Code, s.Status.ToString(), s.IssuedAt))
            .ToListAsync(ct);

        var latestSession = await db.Set<SigningSession>().AsNoTracking()
            .Where(s => s.RecordType == DocumentRecordType.PaymentStatement && s.StatementId == statementId)
            .OrderByDescending(s => s.ResultAt ?? s.SentAt)
            .FirstOrDefaultAsync(ct);

        PaymentSigningRecord? signing = null;
        if (latestSession is not null)
        {
            var evidence = await db.Set<SigningEvidence>().AsNoTracking()
                .SingleOrDefaultAsync(e => e.SigningSessionId == latestSession.SigningSessionId, ct);
            var companySigner = await db.UserAccounts.AsNoTracking()
                .Where(u => u.UserId == latestSession.CompanySignerId)
                .Select(u => new { u.FullName, u.CompanyEmail })
                .SingleOrDefaultAsync(ct);
            FileMetadata? signedFile = null;
            if (latestSession.SignedFileId is { } fileId)
            {
                var att = await db.Set<Attachment>().AsNoTracking()
                    .SingleOrDefaultAsync(a => a.AttachmentId == fileId && a.StatementId == statementId, ct);
                if (att is not null)
                {
                    signedFile = new FileMetadata(att.AttachmentId, att.FileName, att.FileSize,
                        string.IsNullOrWhiteSpace(att.ContentType) ? "application/pdf" : att.ContentType, att.FilePath);
                }
            }
            signing = new PaymentSigningRecord(
                latestSession,
                evidence?.CompanySignerName ?? companySigner?.FullName ?? "Đại diện công ty",
                evidence?.CompanySignerEmail ?? companySigner?.CompanyEmail,
                evidence,
                signedFile);
        }

        var issueDelivery = await db.Set<MailOutbox>().AsNoTracking()
            .Where(m => m.RecordType == DocumentRecordType.PaymentStatement
                        && m.PaymentStatementId == statementId
                        && m.Purpose == "PaymentIssued")
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync(ct);

        FileMetadata? issuedFile = null;
        if (statement.IssuedFileId is { } pfId)
        {
            issuedFile = await StatementFileAsync(statementId, pfId, ct);
        }

        var customerEmail = await (from c in db.Contracts.AsNoTracking()
                                   join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId
                                   where c.ContractId == statement.ContractId
                                   select cu.Email).SingleOrDefaultAsync(ct);

        var userIds = rounds.Select(r => r.SubmittedBy)
            .Concat(steps.SelectMany(s => new[] { s.AssigneeId, s.AssignedBy, s.DecidedBy }).OfType<Guid>())
            .Concat(new[] { reconciliation?.VolumeConfirmedBy, pendingRequest?.RequestedBy }.OfType<Guid>())
            .Distinct()
            .ToList();

        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await db.UserAccounts.AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var volumeByName = reconciliation?.VolumeConfirmedBy is { } vId ? userNames.GetValueOrDefault(vId) : null;
        var reqByName = pendingRequest is not null ? userNames.GetValueOrDefault(pendingRequest.RequestedBy) : null;

        return new PaymentLifecycleData(
            reconciliation,
            volumeByName,
            pendingRequest,
            reqByName,
            rounds,
            steps,
            userNames,
            original,
            adjustedBy,
            signing,
            issueDelivery,
            customerEmail,
            issuedFile);
    }

    public async Task<PaymentDepartmentManager?> ActiveDepartmentManagerAsync(string departmentCode, CancellationToken ct) =>
        await (from d in db.Set<Department>().AsNoTracking()
               join u in db.UserAccounts.AsNoTracking() on d.ManagerId equals u.UserId
               where d.Code == departmentCode && u.DepartmentId == d.DepartmentId
                     && u.Status == UserStatus.Active && !u.MustChangePassword
                     && ((departmentCode != "KTOAN" && departmentCode != "BGD") ||
                         (((departmentCode == "KTOAN" && u.Role == UserRole.AccountingManager) ||
                           (departmentCode == "BGD" && u.Role == UserRole.BoardChair))
                          && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.assign")
                          && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "payments.view")))
               select new PaymentDepartmentManager(u.UserId, u.FullName, d.Code))
            .SingleOrDefaultAsync(ct);

    public async Task<PaymentBoardApprover?> ActiveBoardApproverAsync(
        UserRole targetRole, Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct)
    {
        if (targetRole is not (UserRole.BoardChair or UserRole.BoardMember))
            return null;

        var candidates = from u in db.UserAccounts.AsNoTracking()
                         join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                         where d.Code == "BGD"
                               && u.Role == targetRole
                               && u.Status == UserStatus.Active
                               && !u.MustChangePassword
                               && u.UserId != excludeCreatorId
                               && u.UserId != excludeSubmitterId
                               && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve")
                               && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "payments.view")
                         select new { u.UserId, u.FullName, u.Role, IsManager = d.ManagerId == u.UserId };

        var ordered = targetRole == UserRole.BoardChair
            ? candidates.OrderBy(x => x.IsManager ? 0 : 1).ThenBy(x => x.UserId)
            : candidates.OrderBy(x => x.UserId);

        return await ordered
            .Select(x => new PaymentBoardApprover(x.UserId, x.FullName, x.Role))
            .FirstOrDefaultAsync(ct);
    }

    public Task<bool> HasEligibleAccountingReviewerAsync(Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct) =>
        PaymentEligibility.AccountingReviewers(db, excludeCreatorId, excludeSubmitterId).AsNoTracking().AnyAsync(ct);

    public async Task<PaymentApprovalInboxPage> ApprovalInboxAsync(Guid actorId, bool done, CancellationToken ct)
    {
        var baseQuery =
            from step in db.Set<ApprovalStep>().AsNoTracking()
            join round in db.Set<ApprovalRound>().AsNoTracking() on step.RoundId equals round.RoundId
            join stmt in Statements on round.StatementId equals stmt.StatementId
            join contract in db.Contracts.AsNoTracking() on stmt.ContractId equals contract.ContractId
            join submitter in db.UserAccounts.AsNoTracking() on round.SubmittedBy equals submitter.UserId
            where round.RecordType == DocumentRecordType.PaymentStatement && step.AssigneeId == actorId
            select new { Step = step, Round = round, Stmt = stmt, contract.ContractCode, SubmitterName = submitter.FullName };

        var pendingPredicate = baseQuery.Where(x =>
            x.Round.Result == ApprovalResult.Running
            && x.Stmt.Status == PaymentStatus.Submitted
            && (x.Step.StepStatus == ApprovalStepStatus.Pending || x.Step.StepStatus == ApprovalStepStatus.Reviewing));

        var processedPredicate = baseQuery.Where(x => x.Step.StepStatus == ApprovalStepStatus.Completed);

        var rows = done
            ? await processedPredicate.OrderByDescending(x => x.Step.DecidedAt ?? x.Round.SubmittedAt).ToListAsync(ct)
            : await pendingPredicate.OrderBy(x => x.Step.AssignedAt ?? x.Round.SubmittedAt).ToListAsync(ct);

        // The listed tab is already loaded in full; only the other one needs counting.
        var pendingCount = done ? await pendingPredicate.CountAsync(ct) : rows.Count;
        var processedCount = done ? rows.Count : await processedPredicate.CountAsync(ct);

        var items = rows.Select(x => new PaymentApprovalInboxItem(
            x.Stmt.StatementId,
            x.Stmt.Code,
            x.Stmt.CustomerNameSnapshot,
            x.ContractCode,
            x.Stmt.BillingPeriod,
            x.Stmt.TotalAmount,
            x.Stmt.Status.ToString(),
            x.Round.RoundId,
            x.Round.RoundNo,
            x.Step.StepId,
            x.Step.StepOrder,
            x.Step.StepName,
            x.Step.StepStatus.ToString(),
            x.Step.Decision?.ToString(),
            x.Step.AssignedAt,
            x.Step.DecidedAt,
            x.SubmitterName,
            x.Round.SubmittedAt,
            PaymentApprovalRoute.Department(x.Round.RecordSnapshot, x.Step.StepOrder, x.Step.StepName),
            PaymentApprovalRoute.RequiresSignature(x.Round.RecordSnapshot, x.Step.StepOrder, x.Step.StepName))).ToList();

        return new PaymentApprovalInboxPage(items, pendingCount, processedCount);
    }

    public Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct) =>
        db.Set<ChangeRequest>().AsNoTracking()
            .Where(r => r.StatementId == statementId && r.RequestType == ChangeRequestType.Revision && r.Status == ChangeRequestStatus.Approved)
            .OrderByDescending(r => r.DecidedAt).Select(r => r.Description + " Lý do: " + r.Reason).FirstOrDefaultAsync(ct);

    public async Task<string> NextCodeAsync(int year, CancellationToken ct)
    {
        var prefix = $"BTT-{year}-";
        var codes = await Statements.Where(s => s.Code.StartsWith(prefix)).Select(s => s.Code).ToListAsync(ct);
        var last = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"{prefix}{last + 1:000}";
    }

    public async Task NotifyOnceAsync(IReadOnlyCollection<PaymentNotice> notices, DateTime now, CancellationToken ct)
    {
        if (notices.Count == 0) return;
        var keys = notices.Select(n => n.Key).ToList();
        var queued = (await db.Notifications.AsNoTracking().Where(n => n.SourceEventKey != null && keys.Contains(n.SourceEventKey))
            .Select(n => new { n.SourceEventKey, n.RecipientId }).ToListAsync(ct)).Select(n => (n.SourceEventKey!, n.RecipientId)).ToHashSet();
        db.Notifications.AddRange(notices.Where(n => queued.Add((n.Key, n.Recipient))).Select(n => new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = n.Recipient, RecordType = RecordType.Contract, RecordId = n.ContractId,
            Content = n.Text, SendStatus = SendStatus.Pending, CreatedAt = now, SourceEventKey = n.Key,
        }));
    }

    public void AddApprovalRound(ApprovalRound round, IReadOnlyList<ApprovalStep> steps)
    {
        db.Set<ApprovalRound>().Add(round);
        db.Set<ApprovalStep>().AddRange(steps);
    }

    public void NotifyStatement(Guid recipientId, Guid statementId, string content, DateTime now, string? sourceEventKey = null) =>
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(),
            RecipientId = recipientId,
            RecordType = RecordType.PaymentStatement,
            RecordId = statementId,
            Content = content,
            SendStatus = SendStatus.Pending,
            CreatedAt = now,
            SourceEventKey = sourceEventKey,
        });

    public void AddIssueOutbox(MailOutbox mail) => db.Set<MailOutbox>().Add(mail);

    public async Task<MailOutbox?> LatestIssueOutboxAsync(Guid statementId, bool forUpdate, CancellationToken ct)
    {
        if (forUpdate)
        {
            return (await db.Set<MailOutbox>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.mail_outbox
                WHERE record_type = 'PaymentStatement' AND payment_statement_id = {statementId} AND purpose = 'PaymentIssued'
                ORDER BY created_at DESC
                LIMIT 1
                FOR UPDATE
                """).ToListAsync(ct)).SingleOrDefault();
        }

        return await db.Set<MailOutbox>()
            .Where(m => m.RecordType == DocumentRecordType.PaymentStatement
                        && m.PaymentStatementId == statementId
                        && m.Purpose == "PaymentIssued")
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<FileMetadata?> StatementFileAsync(Guid statementId, Guid fileId, CancellationToken ct)
    {
        var att = await db.Set<Attachment>().AsNoTracking()
            .SingleOrDefaultAsync(a => a.AttachmentId == fileId
                                       && a.RecordType == DocumentRecordType.PaymentStatement
                                       && a.StatementId == statementId, ct);
        return att is null
            ? null
            : new FileMetadata(att.AttachmentId, att.FileName, att.FileSize,
                string.IsNullOrWhiteSpace(att.ContentType) ? "application/pdf" : att.ContentType, att.FilePath);
    }

    public async Task DeliverIssueOutboxAsync(Guid statementId, Guid outboxId, Func<MailOutbox, CancellationToken, Task> deliver, DateTime now, CancellationToken ct, Guid? retryActorId = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.ChangeTracker.Clear();
        var outbox = (await db.Set<MailOutbox>().FromSqlInterpolated($"""
            SELECT * FROM qtkd.mail_outbox
            WHERE mail_outbox_id = {outboxId} AND record_type = 'PaymentStatement' AND payment_statement_id = {statementId} AND purpose = 'PaymentIssued'
            FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();
        if (outbox is null || outbox.State is "Sent" or "Cancelled")
        {
            await tx.CommitAsync(ct);
            return;
        }

        await deliver(outbox, ct);
        if (retryActorId is { } actorId)
        {
            AddHistory(
                statementId,
                actorId,
                "PAYMENT_ISSUE_DELIVERY_RETRY",
                PaymentStatus.Issued,
                PaymentStatus.Issued,
                $"Gửi lại bản phát hành tới {outbox.Recipient}: {outbox.State}",
                null,
                JsonSerializer.Serialize(new { outboxId = outbox.Id, state = outbox.State, attempts = outbox.Attempts }, WebJson));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines)
    {
        db.Add(statement);
        db.AddRange(lines);
    }

    public void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after, string? valueBefore = null,
        string? valueAfter = null, string? note = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "PaymentStatement", EntityId = statementId, Action = action, ActorId = actorId,
            StatusBefore = before?.ToString(), StatusAfter = after.ToString(), ValueBefore = valueBefore, ValueAfter = valueAfter, Note = note,
        });

    public async Task ReplaceLinesAsync(Guid statementId, IReadOnlyList<PaymentStatementLine> lines, CancellationToken ct)
    {
        db.RemoveRange(await db.Set<PaymentStatementLine>().Where(l => l.StatementId == statementId).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        db.AddRange(lines);
    }

    public async Task<PaymentReconciliationRecord?> ReconciliationAsync(Guid statementId, bool forUpdate, CancellationToken ct)
    {
        var row = forUpdate
            ? (await db.Set<Reconciliation>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.reconciliation WHERE payment_statement_id = {statementId} FOR UPDATE
                """).ToListAsync(ct)).SingleOrDefault()
            : await db.Set<Reconciliation>().AsNoTracking().SingleOrDefaultAsync(r => r.StatementId == statementId, ct);
        if (row is null) return null;
        var ids = new[] { row.VolumeRequestedBy, row.VolumeConfirmedBy, row.PriceCheckedBy, row.CustomerResultBy, row.ReconciledBy }.OfType<Guid>().ToList();
        var names = await db.UserAccounts.AsNoTracking().Where(u => ids.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
        string? Name(Guid? id) => id is { } value ? names.GetValueOrDefault(value) : null;
        return new PaymentReconciliationRecord(row, Name(row.VolumeRequestedBy), Name(row.VolumeConfirmedBy), Name(row.PriceCheckedBy),
            Name(row.CustomerResultBy), Name(row.ReconciledBy));
    }

    public void AddReconciliation(Reconciliation reconciliation) => db.Add(reconciliation);

    public void RemoveReconciliation(Reconciliation reconciliation) => db.Remove(reconciliation);

    public async Task<IReadOnlyDictionary<Guid, PaymentOperationalLine>> OperationalAsync(IReadOnlyCollection<Guid> volumeLineIds, CancellationToken ct)
    {
        var lines = await db.Set<VolumeLine>().AsNoTracking().Where(l => volumeLineIds.Contains(l.VolumeLineId))
            .Select(l => new { l.VolumeLineId, l.Quantity, l.SourceKey, l.RecordCode, l.AreaSourceId }).ToListAsync(ct);
        var sourceIds = lines.Select(l => l.AreaSourceId).OfType<Guid>().ToList();
        var sources = (await db.Set<AreaOutputSource>().AsNoTracking().Where(s => sourceIds.Contains(s.SourceId))
                .Select(s => new { s.SourceId, s.Revision, s.Quantity, s.Reference }).ToListAsync(ct))
            .GroupBy(s => s.SourceId).ToDictionary(g => g.Key, g => g.MaxBy(s => s.Revision)!);
        return lines.ToDictionary(l => l.VolumeLineId, l => l.AreaSourceId is { } id && sources.TryGetValue(id, out var latest)
            ? new PaymentOperationalLine(latest.Quantity, latest.Reference)
            : new PaymentOperationalLine(l.Quantity, l.SourceKey ?? l.RecordCode));
    }

    public async Task<IReadOnlyList<Guid>> VolumeReviewersAsync(Guid statementId, DateTime now, CancellationToken ct)
    {
        var areas = from l in db.Set<PaymentStatementLine>()
                    join v in db.Set<VolumeLine>() on l.VolumeLineId equals v.VolumeLineId
                    where l.StatementId == statementId && v.AreaId != null
                    select v.AreaId!.Value;
        var staff = await (from a in db.AreaAssignments.AsNoTracking()
                           join u in db.UserAccounts.AsNoTracking() on a.UserId equals u.UserId
                           where areas.Contains(a.AreaId) && a.FromDate <= now && (a.ToDate == null || a.ToDate > now)
                                 && u.Role == UserRole.OperationsStaff && u.Status == UserStatus.Active
                           select u.UserId).Distinct().ToListAsync(ct);
        if (staff.Count > 0) return staff;
        return await db.UserAccounts.AsNoTracking()
            .Where(u => u.Role == UserRole.OperationsManager && u.Status == UserStatus.Active).Select(u => u.UserId).ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)> VolumeQueueAsync(PaymentVolumeQuery query,
        Guid? assignee, DateTime now, CancellationToken ct)
    {
        var rows = from r in db.Set<Reconciliation>().AsNoTracking()
                   join s in Statements on r.StatementId equals s.StatementId
                   join c in db.Contracts.AsNoTracking() on s.ContractId equals c.ContractId
                   where r.VolumeStatus != null && r.VolumeRequestedAt != null
                   select new { R = r, S = s, c.ContractCode };
        if (assignee is { } user)
        {
            var assigned = AssignedStatements(user, now);
            rows = rows.Where(r => assigned.Contains(r.S.StatementId));
        }
        if (query.Search is { } search)
        {
            var pattern = $"%{search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            rows = rows.Where(r => EF.Functions.ILike(r.S.Code, pattern) || EF.Functions.ILike(r.S.CustomerNameSnapshot, pattern)
                || EF.Functions.ILike(r.ContractCode, pattern));
        }
        var tallies = await rows.GroupBy(r => r.R.VolumeStatus == "Pending")
            .Select(g => new { IsPending = g.Key, Count = g.Count() }).ToListAsync(ct);
        var pending = tallies.Where(x => x.IsPending).Sum(x => x.Count);
        var done = tallies.Where(x => !x.IsPending).Sum(x => x.Count);
        rows = query.Tab == "done" ? rows.Where(r => r.R.VolumeStatus != "Pending") : rows.Where(r => r.R.VolumeStatus == "Pending");
        var total = query.Tab == "done" ? done : pending;
        var items = await rows
            .OrderByDescending(r => r.R.VolumeConfirmedAt ?? r.R.VolumeRequestedAt).ThenByDescending(r => r.S.Code)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new PaymentVolumeRow(r.S.Code, r.S.CustomerNameSnapshot, r.ContractCode, r.S.BillingPeriod,
                db.UserAccounts.Where(u => u.UserId == r.R.VolumeRequestedBy).Select(u => u.FullName).FirstOrDefault(),
                r.R.VolumeRequestedAt, r.R.VolumeStatus!, r.R.VolumeRevision ?? r.S.VolumeRevision,
                db.UserAccounts.Where(u => u.UserId == r.R.VolumeConfirmedBy).Select(u => u.FullName).FirstOrDefault(), r.R.VolumeConfirmedAt))
            .ToListAsync(ct);
        return (items, total, pending, done);
    }

    public Task<bool> AssignedToStatementAsync(Guid userId, Guid statementId, DateTime now, CancellationToken ct) =>
        AssignedStatements(userId, now).AnyAsync(id => id == statementId, ct);

    private const string FiguresPurpose = "PaymentFigures";

    public async Task<PaymentCustomerActivity> CustomerActivityAsync(Guid statementId, CancellationToken ct)
    {
        var sends = await (from m in db.Set<MailOutbox>().AsNoTracking().Where(m => m.Purpose == FiguresPurpose && m.PaymentStatementId == statementId)
                           join u in db.UserAccounts.AsNoTracking() on m.CreatedBy equals (Guid?)u.UserId
                           orderby m.CreatedAt
                           select new PaymentCustomerSend(m.Id, m.Channel, m.Recipient, m.Subject, m.Payload, m.CreatedAt, u.FullName, u.UserId)).ToListAsync(ct);
        var responses = await (from r in db.Set<CustomerResponse>().AsNoTracking().Where(r => r.StatementId == statementId)
                               join u in db.UserAccounts.AsNoTracking() on r.RecordedBy equals u.UserId
                               orderby r.RecordedAt
                               select new PaymentCustomerAnswerRow(r.CustomerResponseId, r.MailOutboxId, r.Result, r.DocumentName, r.DocumentPath,
                                   r.DocumentContentType, r.DocumentSize, r.Snapshot, r.RecordedAt, u.FullName)).ToListAsync(ct);
        return new PaymentCustomerActivity(sends, responses);
    }

    public async Task<PaymentCustomerLink?> CustomerLinkAsync(Guid sendId, CancellationToken ct) =>
        await (from m in db.Set<MailOutbox>().AsNoTracking()
               where m.Id == sendId && m.Purpose == FiguresPurpose && m.Channel == "Email" && m.CreatedBy != null && m.PaymentStatementId != null
               join s in db.Set<PaymentStatement>().AsNoTracking() on m.PaymentStatementId equals (Guid?)s.StatementId
               select new PaymentCustomerLink(s.Code, m.CreatedBy!.Value)).SingleOrDefaultAsync(ct);

    public void AddCustomerSend(MailOutbox send) => db.Add(send);

    public void AddCustomerResponse(CustomerResponse response) => db.Add(response);

    public async Task<IReadOnlyList<PaymentCustomerContact>> ContactsAsync(Guid customerId, CancellationToken ct) =>
        await db.Set<CustomerContactPerson>().AsNoTracking()
            .Where(c => c.CustomerId == customerId && c.RemovedAt == null && c.Email != "")
            .OrderByDescending(c => c.IsPrimary).ThenBy(c => c.Name)
            .Select(c => new PaymentCustomerContact(c.Name, c.Email, c.IsPrimary)).ToListAsync(ct);

    private IQueryable<Guid> AssignedStatements(Guid userId, DateTime now) =>
        from l in db.Set<PaymentStatementLine>()
        join v in db.Set<VolumeLine>() on l.VolumeLineId equals v.VolumeLineId
        join a in db.AreaAssignments on v.AreaId equals a.AreaId
        where a.UserId == userId && a.FromDate <= now && (a.ToDate == null || a.ToDate > now)
        select l.StatementId;

    public void Notify(Guid recipient, Guid statementId, string text, DateTime now) =>
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.PaymentStatement, RecordId = statementId,
            Content = text, SendStatus = SendStatus.Pending, CreatedAt = now,
        });

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task<JsonObject> IdempotentAsync(Actor actor, string operation, string key, object payload,
        Func<Task<JsonObject>> action, CancellationToken ct)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, WebJson))));
        while (true)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var stored = await db.Set<IdempotencyRequest>().AsNoTracking()
                .SingleOrDefaultAsync(r => r.ActorId == actor.Id && r.Operation == operation && r.Key == key, ct);
            if (stored is not null)
            {
                if (stored.Fingerprint != fingerprint)
                {
                    throw new BusinessException("IDEMPOTENCY_CONFLICT", 409, new
                    {
                        message = "Khóa chống gửi lặp đã được dùng cho nội dung yêu cầu khác.",
                    });
                }

                var response = JsonNode.Parse(stored.Response)!.AsObject();
                response["replayed"] = true;
                await tx.CommitAsync(ct);
                return response;
            }

            var request = new IdempotencyRequest
            {
                ActorId = actor.Id,
                Operation = operation,
                Key = key,
                Fingerprint = fingerprint,
                Response = "{}",
            };
            db.Add(request);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                continue;
            }

            try
            {
                var result = await action();
                request.Response = result.ToJsonString();
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "round_one_running_payment" })
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                throw new BusinessException("PAYMENT_ALREADY_SUBMITTED", 409, new
                {
                    message = "Bảng thanh toán đang có một lượt phê duyệt chưa kết thúc.",
                });
            }
            catch
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                throw;
            }
        }
    }

    public async Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
            return await operation();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await operation();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "payment_one_processing" or "payment_one_adjustment" or "payment_statement_code_key" })
        {
            db.ChangeTracker.Clear();
            throw new BusinessException("PAYMENT_DUPLICATE", 409, new
            {
                message = "Vừa có bảng thanh toán được tạo cho cùng hợp đồng và kỳ. Vui lòng kiểm tra lại dữ liệu.",
            });
        }
    }
}
