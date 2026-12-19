using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;
using Area = QTKD.Domain.Entities.Area;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class PaymentWorkflowRepository(QtkdDbContext db, TimeProvider clock) : IPaymentWorkflowRepository
{
    private IQueryable<PaymentStatement> Statements => db.Set<PaymentStatement>();
    private IQueryable<ApprovalRound> Rounds => db.Set<ApprovalRound>().Where(r => r.RecordType == DocumentRecordType.PaymentStatement);
    private IQueryable<ApprovalStep> ApprovalSteps => db.Set<ApprovalStep>();
    private IQueryable<SigningSession> Sessions => db.Set<SigningSession>().Where(s => s.RecordType == DocumentRecordType.PaymentStatement);
    private IQueryable<ChangeRequest> Requests => db.Set<ChangeRequest>().Where(r => r.RecordType == DocumentRecordType.PaymentStatement);
    private IQueryable<AuditLog> Events => db.Set<AuditLog>().Where(a => a.EntityType == "PaymentStatement" ||
        a.EntityType == "PaymentApproval" || a.EntityType == "PaymentSigning");

    // Keep the same query for lists, direct URLs, related records and price-list backlinks.
    internal static IQueryable<PaymentStatement> Visible(QtkdDbContext db, Actor actor, DateTime now)
    {
        var all = db.Set<PaymentStatement>().AsNoTracking();
        switch (actor.Role)
        {
            case "Accountant":
                return AccountantStatements(db, actor.Id);
            case "AccountingManager":
            case "BoardChair":
                return all;
            case "BoardMember":
                return all.Where(p => db.Set<ApprovalRound>().Any(r => r.StatementId == p.StatementId &&
                    db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id)) ||
                    db.Set<SigningSession>().Any(s => s.StatementId == p.StatementId && s.CompanySignerId == actor.Id));
            case "SalesStaff":
                return all.Where(p => db.Contracts.Any(c => c.ContractId == p.ContractId && c.OwnerId == actor.Id));
            case "SalesManager" when actor.ManagedDepartmentId is Guid department:
                return all.Where(p => db.Contracts.Any(c => c.ContractId == p.ContractId && c.OwningDepartmentId == department));
            case "OperationsStaff":
            case "OperationsManager":
                var employee = actor.Role == "OperationsStaff";
                var assignments = db.AreaAssignments.Where(a => a.FromDate <= now && (a.ToDate == null || a.ToDate > now) &&
                    (employee ? a.UserId == actor.Id : db.UserAccounts.Any(u => u.UserId == a.UserId &&
                        u.DepartmentId == actor.ManagedDepartmentId && u.Status == UserStatus.Active)));
                return all.Where(p => db.Set<ContractItem>().Any(i => i.ContractId == p.ContractId &&
                    assignments.Any(a => a.AreaId == i.AreaId)));
            default:
                return all.Where(p => false);
        }
    }

    internal static IQueryable<PaymentStatement> AccountantStatements(QtkdDbContext db, Guid accountantId)
    {
        var rounds = db.Set<ApprovalRound>();
        var steps = db.Set<ApprovalStep>();
        return db.Set<PaymentStatement>().AsNoTracking().Where(statement =>
            statement.CreatedBy == accountantId || rounds.Any(round =>
                round.StatementId == statement.StatementId &&
                !rounds.Any(later => later.StatementId == statement.StatementId && later.RoundNo > round.RoundNo) &&
                steps.Any(step => step.RoundId == round.RoundId && step.AssigneeId == accountantId)));
    }

    private IQueryable<PaymentStatement> Visible(Actor actor) => Visible(db, actor, clock.GetUtcNow().UtcDateTime);
    private static bool Sensitive(Actor actor) => actor.Role is "Accountant" or "AccountingManager" or "BoardMember" or "BoardChair";

    private IQueryable<HeaderRow> Headers(IQueryable<PaymentStatement> source) =>
        from p in source.AsNoTracking()
        join c in db.Contracts on p.ContractId equals c.ContractId
        join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
        select new HeaderRow
        {
            Statement = p, Contract = c.ContractCode, Customer = customer.CustomerCode,
            NeedsAttention = Requests.Any(r => r.StatementId == p.StatementId && r.Status == ChangeRequestStatus.Pending) ||
                (p.Status != PaymentStatus.Issued && db.Set<VolumePeriod>().Any(v =>
                    v.VolumePeriodId == p.VolumePeriodId && (v.Status != VolumeStatus.Locked || v.ActiveUnlockId != null))),
            LastAudit = Events.Where(a => a.EntityId == p.StatementId).Max(a => (DateTime?)a.ActedAt),
            LastRound = Rounds.Where(r => r.StatementId == p.StatementId).Max(r => (DateTime?)(r.EndedAt ?? r.SubmittedAt)),
            LastSigning = Sessions.Where(s => s.StatementId == p.StatementId).Max(s => (DateTime?)(s.ResultAt ?? s.CompanySignedAt ?? s.SentAt)),
            LastRequest = Requests.Where(r => r.StatementId == p.StatementId).Max(r => (DateTime?)(r.DecidedAt ?? r.RequestedAt))
        };

    private sealed class HeaderRow
    {
        public required PaymentStatement Statement { get; init; }
        public required string Contract { get; init; }
        public required string Customer { get; init; }
        public bool NeedsAttention { get; init; }
        public DateTime? LastAudit { get; init; }
        public DateTime? LastRound { get; init; }
        public DateTime? LastSigning { get; init; }
        public DateTime? LastRequest { get; init; }
    }

    public async Task<PaymentLookupPage<PaymentHeader>> List(Actor actor, PaymentFilter filter, CancellationToken ct)
    {
        var source = Headers(Visible(actor));
        if (filter.Customer?.Trim().ToLowerInvariant() is { Length: > 0 } customer)
            source = source.Where(x => x.Customer.ToLower() == customer);
        if (filter.Contract?.Trim().ToLowerInvariant() is { Length: > 0 } contract)
            source = source.Where(x => x.Contract.ToLower() == contract);
        if (filter.Period is not null)
            source = source.Where(x => x.Statement.BillingPeriod == filter.Period);
        if (filter.Status is { } status)
            source = source.Where(x => x.Statement.Status == status);
        if (filter.Statuses is { Length: > 0 } statuses)
            source = source.Where(x => statuses.Contains(x.Statement.Status));
        if (filter.Search?.Trim().ToLowerInvariant() is { Length: > 0 } search)
        {
            var idPrefix = search.StartsWith("pay-", StringComparison.Ordinal) ? search[4..] : search;
            source = source.Where(x => x.Customer.ToLower().Contains(search) || x.Contract.ToLower().Contains(search) ||
                x.Statement.CustomerNameSnapshot.ToLower().Contains(search) ||
                x.Statement.Code.ToLower().Contains(search) || x.Statement.StatementId.ToString().StartsWith(idPrefix));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderByDescending(x => x.Statement.CreatedAt).ThenBy(x => x.Statement.StatementId)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        return new(await Summaries(rows, ct), total, filter.Page, filter.PageSize);
    }

    private async Task<IReadOnlyList<PaymentHeader>> Summaries(IReadOnlyList<HeaderRow> rows, CancellationToken ct)
    {
        var ids = rows.Select(x => x.Statement.StatementId).ToArray();
        var progress = await (from r in Rounds.AsNoTracking()
            join s in ApprovalSteps.AsNoTracking() on r.RoundId equals s.RoundId
            join u in db.UserAccounts.AsNoTracking() on s.AssigneeId equals (Guid?)u.UserId into employees
            from u in employees.DefaultIfEmpty()
            where r.StatementId != null && ids.Contains(r.StatementId.Value) && r.Result == ApprovalResult.Running
                && !ApprovalSteps.Any(prior => prior.RoundId == s.RoundId && prior.StepOrder < s.StepOrder &&
                    (prior.StepStatus != ApprovalStepStatus.Completed || prior.Decision != ApprovalDecision.Approve))
                && (s.StepStatus != ApprovalStepStatus.Completed || s.Decision != ApprovalDecision.Approve)
            select new
            {
                Id = r.StatementId!.Value, r.RoundId, s.StepId, s.StepName, s.StepOrder, s.StepStatus, s.AssigneeId, r.RecordSnapshot,
                Assignee = u == null ? null : u.FullName,
                Since = s.AssignedAt ?? ApprovalSteps.Where(prior => prior.RoundId == s.RoundId && prior.StepOrder < s.StepOrder)
                    .Max(prior => prior.DecidedAt) ?? r.SubmittedAt
            }).ToListAsync(ct);
        var byId = progress.ToDictionary(x => x.Id, x =>
        {
            var department = PaymentApprovalRoute.Department(x.RecordSnapshot, x.StepOrder, x.StepName);
            var canAssign = x.AssigneeId is null && x.StepStatus == ApprovalStepStatus.NotStarted &&
                PaymentApprovalRoute.AllowsManualAssignment(department, PaymentApprovalRoute.WorkflowVersion(x.RecordSnapshot));
            return new PaymentProgress(x.RoundId, x.StepId, x.StepName, x.AssigneeId, x.Assignee,
                canAssign ? department : null, x.Since);
        });
        return rows.Select(row =>
        {
            var p = row.Statement;
            var stage = byId.GetValueOrDefault(p.StatementId);
            var updated = new[] { p.CreatedAt, p.IssuedAt, row.LastAudit, row.LastRound, row.LastSigning, row.LastRequest, stage?.WaitingSince }.Max()!.Value;
            return new PaymentHeader(p.StatementId, row.Customer, p.CustomerNameSnapshot, row.Contract, p.BillingPeriod,
                p.TotalAmount, p.Status, row.NeedsAttention, updated, stage, p.Code, p.CreatedBy);
        }).ToArray();
    }

    public async Task<PaymentHeader> Header(Guid statement, CancellationToken ct)
    {
        var row = await Headers(Statements.Where(p => p.StatementId == statement)).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        return (await Summaries([row], ct))[0];
    }

    private async Task<IReadOnlyList<PaymentLine>> ReadLines(Guid id, bool sensitive, CancellationToken ct) =>
        await (from l in db.Set<PaymentStatementLine>().AsNoTracking()
               join price in db.Set<PriceListLine>().AsNoTracking() on l.PriceListLineId equals price.LineId
               join vl in db.Set<VolumeLine>().AsNoTracking() on l.VolumeLineId equals vl.VolumeLineId
               join s in db.Set<Service>() on price.ServiceId equals s.ServiceId
               join a in db.Set<Area>() on price.AreaId equals (Guid?)a.AreaId into areas
               from a in areas.DefaultIfEmpty()
               where l.StatementId == id
               orderby l.LineId
               select new PaymentLine(l.LineId, s.ServiceName, vl.AreaNameSnapshot ?? a.AreaName, price.Unit, l.Quantity,
                   sensitive ? l.UnitPrice : null, l.Amount, sensitive ? price.TaxRate : null)).ToListAsync(ct);

    public async Task<PaymentLookupDetail> Detail(Actor actor, Guid id, CancellationToken ct)
    {
        var row = await Headers(Visible(actor).Where(p => p.StatementId == id)).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        var p = row.Statement;
        var privateData = Sensitive(actor);
        var header = (await Summaries([row], ct))[0];
        var pricing = await db.Set<PriceList>().Where(l => l.PriceListId == p.PriceListId)
            .Select(l => new { l.PriceListCode, l.VersionNo }).SingleAsync(ct);
        var reconciliation = await db.Set<Reconciliation>().AsNoTracking().Where(r => r.StatementId == id)
            .Select(r => new { r.VolumeConfirmedAt, r.PriceConfirmedAt, r.SentToCustomerAt, r.CustomerResult, r.CompletedAt,
                DiscrepancyNote = privateData ? r.DiscrepancyNote : null,
                PriceMismatchNote = privateData ? r.PriceMismatchNote : null,
                CustomerFeedback = privateData ? r.CustomerFeedback : null }).ToListAsync(ct);
        var rounds = await RoundHeaders(id, null, privateData, ct);
        var sessions = await (from s in Sessions.AsNoTracking()
                              join u in db.UserAccounts on s.CompanySignerId equals u.UserId
                              join e in db.Set<SigningEvidence>() on s.SigningSessionId equals e.SigningSessionId into evidence
                              from e in evidence.DefaultIfEmpty()
                              where s.StatementId == id
                              orderby s.SentAt descending
                              select new PaymentSession(s.SigningSessionId, s.Status.ToString(), u.FullName, s.CompanySignerId, s.SentAt,
                                  s.CompanySignedAt, s.CustomerSignedAt, s.ResultAt, privateData ? s.Reason : null,
                                  privateData ? s.SignedFileId : null, e == null ? null : e.ExpiresAt,
                                  db.Set<MailOutbox>().Where(m => m.SigningSessionId == s.SigningSessionId && m.Purpose == InvitationPurpose)
                                      .Select(m => m.State).FirstOrDefault())).ToListAsync(ct);
        var requests = await (from r in Requests.AsNoTracking()
                              join u in db.UserAccounts on r.RequestedBy equals u.UserId
                              join approver in db.UserAccounts on r.ApprovedBy equals (Guid?)approver.UserId into approvers
                              from approver in approvers.DefaultIfEmpty()
                              where r.StatementId == id
                              orderby r.RequestedAt descending
                              select new PaymentRequest(r.RequestId, r.RequestType.ToString(), r.Status.ToString(),
                                  privateData ? r.Reason : null, u.FullName, r.RequestedAt, approver.FullName,
                                  r.DecidedAt, privateData ? r.ApproverComment : null)).ToListAsync(ct);
        var history = await (from a in Events.AsNoTracking()
                             join u in db.UserAccounts on a.ActorId equals (Guid?)u.UserId into users
                             from u in users.DefaultIfEmpty()
                             where a.EntityId == id
                             orderby a.ActedAt descending, a.LogId
                             select new PaymentEvent(a.ActedAt, a.Action, u.FullName, a.StatusBefore, a.StatusAfter,
                                 privateData ? a.Note : null)).ToListAsync(ct);
        var related = await Visible(actor).Where(x => x.OriginalStatementId == id || x.StatementId == p.OriginalStatementId)
            .Select(x => new { x.StatementId, x.Code, x.Status }).ToListAsync(ct);
        var files = privateData && p.Status is PaymentStatus.Signed or PaymentStatus.Issued
            ? await Files(id, p.Status).Select(a => new PaymentFile(a.AttachmentId, a.FileName)).ToListAsync(ct)
            : [];
        var canAssign = header.Status == PaymentStatus.Submitted && header.Progress?.AssigningDepartment is { } assigningDepartment &&
            !requests.Any(r => r.Type == nameof(ChangeRequestType.Cancellation) && r.Status == nameof(ChangeRequestStatus.Pending)) &&
            await ManagedApprovalDepartment(actor.Id, ct) == assigningDepartment;
        return new(header, p.TaxCodeSnapshot, p.AddressSnapshot, p.RepresentativeSnapshot,
            p.Subtotal, p.TaxAmount, pricing.PriceListCode, pricing.VersionNo, p.VolumePeriodId, p.VolumeRevision, reconciliation,
            await ReadLines(id, privateData, ct), rounds.Select(r => r.Round).ToArray(), sessions, requests, history,
            related.Select(x => new RelatedPayment(x.StatementId, x.Code, x.Status.ToString())).ToArray(), files, canAssign);
    }

    private IQueryable<Attachment> Files(Guid id, PaymentStatus status) => db.Set<Attachment>().AsNoTracking().Where(a =>
        a.StatementId == id && a.RecordType == DocumentRecordType.PaymentStatement &&
        (Sessions.Any(s => s.StatementId == id && s.SignedFileId == a.AttachmentId && s.Status == SigningStatus.Succeeded) ||
         (status == PaymentStatus.Issued && db.Set<MailOutbox>().Any(m => m.PaymentStatementId == id &&
             m.Purpose == "PaymentIssued" && m.SourceId == a.AttachmentId && m.State == "Sent"))));

    public async Task<FileMetadata> File(Actor actor, Guid id, Guid file, CancellationToken ct)
    {
        var status = await Visible(actor).Where(p => p.StatementId == id).Select(p => (PaymentStatus?)p.Status).SingleOrDefaultAsync(ct);
        if (!Sensitive(actor) || status is not (PaymentStatus.Signed or PaymentStatus.Issued))
            throw new BusinessException("NOT_FOUND", 404);
        return await Files(id, status.Value).Where(a => a.AttachmentId == file)
            .Select(a => new FileMetadata(a.AttachmentId, a.FileName, a.FileSize, a.ContentType, a.FilePath)).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
    }

    public async Task<PaymentRoundDetail> Round(Actor actor, Guid id, Guid round, CancellationToken ct)
    {
        if (!await Visible(actor).AnyAsync(p => p.StatementId == id, ct)) throw new BusinessException("NOT_FOUND", 404);
        return (await RoundHeaders(id, round, Sensitive(actor), ct)).SingleOrDefault() ?? throw new BusinessException("NOT_FOUND", 404);
    }

    private async Task<IReadOnlyList<PaymentRoundDetail>> RoundHeaders(Guid id, Guid? round, bool includePrivate, CancellationToken ct)
    {
        var headers = await (from r in Rounds.AsNoTracking()
                             join u in db.UserAccounts on r.SubmittedBy equals u.UserId
                             where r.StatementId == id && (round == null || r.RoundId == round)
                             orderby r.RoundNo descending
                             select new { r.RoundId, r.RoundNo, r.RecordVersion, r.Result, u.FullName, r.SubmittedAt, r.EndedAt,
                                 EndReason = includePrivate ? r.EndReason : null,
                                 Snapshot = includePrivate && round.HasValue ? r.RecordSnapshot : null }).ToListAsync(ct);
        var steps = (await StepDescriptions(headers.Select(r => r.RoundId).ToArray(), includePrivate, ct)).ToLookup(r => r.Round);
        return headers.Select(r => new PaymentRoundDetail(new PaymentRound(r.RoundId, r.RoundNo, r.RecordVersion, r.Result.ToString(),
            r.FullName, r.SubmittedAt, r.EndedAt, r.EndReason, steps[r.RoundId].Select(s => s.Step).ToArray()), r.Snapshot)).ToArray();
    }

    private sealed record StepRow(Guid Round, PaymentStep Step);
    private Task<List<StepRow>> StepDescriptions(Guid[] rounds, bool includeComments, CancellationToken ct) =>
        (from s in ApprovalSteps.AsNoTracking()
         join u in db.UserAccounts on s.AssigneeId equals (Guid?)u.UserId into assignees
         from u in assignees.DefaultIfEmpty()
         join a in db.UserAccounts on s.AssignedBy equals (Guid?)a.UserId into assigners
         from a in assigners.DefaultIfEmpty()
         join d in db.UserAccounts on s.DecidedBy equals (Guid?)d.UserId into deciders
         from d in deciders.DefaultIfEmpty()
         where rounds.Contains(s.RoundId)
         orderby s.StepOrder
         select new StepRow(s.RoundId, new PaymentStep(s.StepId, s.StepName, s.StepOrder, s.StepStatus.ToString(), s.AssigneeId, u.FullName,
             a.FullName, s.AssignedAt, s.AcceptedAt, s.Decision == null ? null : s.Decision.ToString(),
             d.FullName, s.DecidedAt, includeComments ? s.Comment : null))).ToListAsync(ct);

    public async Task<IReadOnlyList<PaymentStep>> DescribeSteps(Guid round, bool includeComments, CancellationToken ct) =>
        (await StepDescriptions([round], includeComments, ct)).Select(x => x.Step).ToArray();

    private IQueryable<UserAccount> Eligible => db.UserAccounts.Where(u => u.Status == UserStatus.Active && !u.MustChangePassword);
    private IQueryable<T> Share<T>(IQueryable<T> query) => db.Database.CurrentTransaction is not null ? query.ForShare() : query;

    public async Task<string?> ManagedApprovalDepartment(Guid actor, CancellationToken ct) =>
        (await Share(from u in Eligible
                     join d in db.Departments on u.DepartmentId equals d.DepartmentId
                     where u.UserId == actor && d.ManagerId == actor &&
                         ((d.Code == "KTOAN" && u.Role == UserRole.AccountingManager) ||
                          (d.Code == "BGD" && u.Role == UserRole.BoardChair)) &&
                         db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.assign") &&
                         db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "payments.view")
                     select d.Code).ToListAsync(ct)).SingleOrDefault();

    public async Task<IReadOnlyList<Assignee>> Candidates(string department, Guid creator, Guid submitter, Guid? candidate, CancellationToken ct)
    {
        if (department == "KTOAN")
        {
            return await Share(PaymentEligibility.AccountingReviewers(db, creator, submitter)
                .Where(u => candidate == null || u.UserId == candidate)
                .OrderBy(u => u.FullName).ThenBy(u => u.UserId)
                .Select(u => new Assignee(u.UserId, u.FullName, u.Role.ToString()))).ToListAsync(ct);
        }

        return await Share(from u in Eligible
                           join d in db.Departments on u.DepartmentId equals d.DepartmentId
                           where d.Code == department && u.UserId != creator && u.UserId != submitter && (candidate == null || u.UserId == candidate) &&
                               department == "BGD" && (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) &&
                               db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "approvals.approve") &&
                               db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "payments.view")
                           orderby u.FullName, u.UserId
                           select new Assignee(u.UserId, u.FullName, u.Role.ToString())).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentHeader>> AssignmentQueue(string department, CancellationToken ct)
    {
        var pendingCancellations = Requests.Where(r =>
            r.RequestType == ChangeRequestType.Cancellation && r.Status == ChangeRequestStatus.Pending);
        var headers = await Headers(Statements.Where(p => p.Status == PaymentStatus.Submitted &&
            !pendingCancellations.Any(request => request.StatementId == p.StatementId) &&
            Rounds.Any(r => r.StatementId == p.StatementId && r.Result == ApprovalResult.Running))).ToListAsync(ct);
        return (await Summaries(headers, ct)).Where(r => r.Progress?.AssigningDepartment == department)
            .OrderBy(r => r.Progress!.WaitingSince).ThenBy(r => r.Id).ToArray();
    }

    public async Task<ApprovalRound?> RunningRound(Guid statement, CancellationToken ct)
    {
        var query = Rounds.Where(r => r.StatementId == statement && r.Result == ApprovalResult.Running);
        return db.Database.CurrentTransaction is null ? await query.AsNoTracking().SingleOrDefaultAsync(ct)
            : (await query.ForUpdate().ToListAsync(ct)).SingleOrDefault();
    }

    public async Task<IReadOnlyList<ApprovalStep>> Steps(Guid round, CancellationToken ct)
    {
        var query = ApprovalSteps.Where(s => s.RoundId == round).OrderBy(s => s.StepOrder);
        return await (db.Database.CurrentTransaction is null ? query.AsNoTracking() : query).ToListAsync(ct);
    }

    public async Task<T> WithLock<T>(Guid statement, Func<PaymentStatement, Task<T>> work, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        await using (transaction)
        {
            var row = (await Statements.Where(p => p.StatementId == statement).ForUpdate().ToListAsync(ct)).SingleOrDefault()
                ?? throw new BusinessException("NOT_FOUND", 404);
            var result = await work(row);
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
            return result;
        }
    }

    public async Task<bool> HasPermission(Guid user, string permission, CancellationToken ct) =>
        (await Share(from u in Eligible
                     join p in db.Set<RolePermission>() on u.Role equals p.Role
                     where u.UserId == user && p.PermissionCode == permission
                     select u.UserId).ToListAsync(ct)).Count > 0;

    public void Notify(Guid statement, Guid recipient, string eventKey, string message, DateTime at) => db.Notifications.Add(new Notification
    {
        RecipientId = recipient, RecordType = RecordType.PaymentStatement, RecordId = statement, SourceEventKey = eventKey,
        Content = message, SendStatus = SendStatus.Pending, CreatedAt = at
    });

    public void Audit(Guid statement, Guid? actor, string action, DateTime at, string? before, string? after,
        string? note = null, object? details = null) => db.Add(new AuditLog
    {
        EntityType = "PaymentStatement", EntityId = statement, ActorId = actor, Action = action, ActedAt = at,
        StatusBefore = before, StatusAfter = after, Note = note, ValueAfter = details is null ? null : JsonSerializer.Serialize(details)
    });
}
