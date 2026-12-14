using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class PaymentCancellationRepository(QtkdDbContext db, IHttpContextAccessor? http = null) : IPaymentCancellationRepository
{
    public const string Requested = "PAYMENT_CANCEL_REQUESTED";
    public const string Approved = "PAYMENT_CANCEL_APPROVED";
    public const string Rejected = "PAYMENT_CANCEL_REJECTED";
    public const string Cancelled = "PAYMENT_CANCELLED";
    public const string CustomerNotice = "PaymentStatementCancelled";
    private const string EntityType = "PaymentStatement";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private IQueryable<ChangeRequest> PendingOf(ChangeRequestType type) =>
        db.Set<ChangeRequest>().Where(r => r.RequestType == type && r.Status == ChangeRequestStatus.Pending && r.StatementId != null);

    private IQueryable<PaymentStatementRow> Rows(IQueryable<PaymentStatement> statements) =>
        from s in statements
        join c in db.Contracts on s.ContractId equals c.ContractId
        select new PaymentStatementRow(s.StatementId, c.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod, s.TotalAmount, s.Status,
            s.CreatedAt, s.IssuedAt,
            PendingOf(ChangeRequestType.Cancellation).Any(r => r.StatementId == s.StatementId),
            PendingOf(ChangeRequestType.Revision).Any(r => r.StatementId == s.StatementId),
            db.Set<Reconciliation>().Where(r => r.StatementId == s.StatementId).Max(r => r.SentToCustomerAt));

    public async Task<(PaymentStatementRow[] Items, int Total)> SearchAsync(PaymentStatementFilter f, CancellationToken ct)
    {
        var statements = f.Accountant is { } accountant ? AccountantScope(accountant) : db.Set<PaymentStatement>().AsNoTracking();
        if (f.Status is { } status) statements = statements.Where(s => s.Status == status);
        if (f.Statuses is { Length: > 0 } statuses) statements = statements.Where(s => statuses.Contains(s.Status));
        if (f.Period is { } period) statements = statements.Where(s => s.BillingPeriod == period);
        if (f.Term.Length > 0)
            statements = statements.Where(s => s.CustomerNameSnapshot.ToLower().Contains(f.Term)
                || db.Contracts.Any(c => c.ContractId == s.ContractId && c.ContractCode.ToLower().Contains(f.Term)));
        var total = await statements.CountAsync(ct);
        var ordered = f.Sort switch
        {
            "contract" => SortBy(s => db.Contracts.Where(c => c.ContractId == s.ContractId).Select(c => c.ContractCode).FirstOrDefault()),
            "period" => SortBy(s => s.BillingPeriod),
            "customer" => SortBy(s => s.CustomerNameSnapshot),
            "total" => SortBy(s => s.TotalAmount),
            "date" => SortBy(s => s.CreatedAt),
            "status" => SortBy(s => s.Status),
            _ => statements.OrderByDescending(s => s.CreatedAt),
        };
        IOrderedQueryable<PaymentStatement> SortBy<T>(System.Linq.Expressions.Expression<Func<PaymentStatement, T>> key) =>
            f.Descending ? statements.OrderByDescending(key) : statements.OrderBy(key);
        var items = await Rows(ordered.ThenBy(s => s.StatementId).Skip((f.Page - 1) * f.Size).Take(f.Size)).ToArrayAsync(ct);
        return (items, total);
    }

    public Task<bool> HasPermissionAsync(Guid user, string permission, CancellationToken ct) =>
        (from u in db.UserAccounts
         join p in db.Set<RolePermission>() on u.Role equals p.Role
         where u.UserId == user && u.Status == UserStatus.Active && p.PermissionCode == permission
         select u.UserId).AnyAsync(ct);

    public Task<bool> InScopeAsync(Guid accountantId, Guid id, CancellationToken ct) =>
        AccountantScope(accountantId).AnyAsync(s => s.StatementId == id, ct);

    // An accountant works on the statements they created and those assigned to them in the latest approval round.
    private IQueryable<PaymentStatement> AccountantScope(Guid accountantId)
    {
        var rounds = db.Set<ApprovalRound>();
        var steps = db.Set<ApprovalStep>();
        return db.Set<PaymentStatement>().AsNoTracking().Where(s => s.CreatedBy == accountantId || rounds.Any(r =>
            r.StatementId == s.StatementId && !rounds.Any(later => later.StatementId == s.StatementId && later.RoundNo > r.RoundNo) &&
            steps.Any(step => step.RoundId == r.RoundId && step.AssigneeId == accountantId)));
    }

    public Task<PaymentStatementRow?> FindAsync(Guid id, CancellationToken ct) =>
        Rows(db.Set<PaymentStatement>().AsNoTracking().Where(s => s.StatementId == id)).SingleOrDefaultAsync(ct);

    public Task<CancellationRequestRow[]> RequestsAsync(Guid id, CancellationToken ct) =>
        (from r in db.Set<ChangeRequest>().AsNoTracking()
         where r.StatementId == id && r.RequestType == ChangeRequestType.Cancellation
         join u in db.UserAccounts on r.RequestedBy equals u.UserId
         join d in db.UserAccounts on r.ApprovedBy equals (Guid?)d.UserId into decided
         from d in decided.DefaultIfEmpty()
         orderby r.RequestedAt descending, r.RequestId descending
         select new CancellationRequestRow(r.RequestId, r.Reason, r.Status, u.FullName, r.RequestedAt,
             d == null ? null : d.FullName, r.ApproverComment, r.DecidedAt)).ToArrayAsync(ct);

    public async Task<PendingCancellationRow[]> PendingAsync(CancellationToken ct)
    {
        var requests = await (from r in PendingOf(ChangeRequestType.Cancellation).AsNoTracking()
                              join u in db.UserAccounts on r.RequestedBy equals u.UserId
                              orderby r.RequestedAt, r.RequestId
                              select new { r.RequestId, Statement = r.StatementId!.Value, r.Reason, u.FullName, r.RequestedAt }).ToArrayAsync(ct);
        var ids = requests.Select(r => r.Statement).ToArray();
        var rows = await Rows(db.Set<PaymentStatement>().AsNoTracking().Where(s => ids.Contains(s.StatementId))).ToDictionaryAsync(r => r.Id, ct);
        return requests.Where(r => rows.ContainsKey(r.Statement))
            .Select(r => new PendingCancellationRow(r.RequestId, rows[r.Statement], r.Reason, r.FullName, r.RequestedAt)).ToArray();
    }

    public Task<RunningStepRow?> RunningStepAsync(Guid id, CancellationToken ct) =>
        (from s in db.Set<ApprovalStep>().AsNoTracking()
         join r in db.Set<ApprovalRound>() on s.RoundId equals r.RoundId
         where r.StatementId == id && r.Result == ApprovalResult.Running && s.Decision == null
             && (s.StepStatus == ApprovalStepStatus.Pending || s.StepStatus == ApprovalStepStatus.Reviewing)
         join u in db.UserAccounts on s.AssigneeId equals (Guid?)u.UserId into assigned
         from u in assigned.DefaultIfEmpty()
         orderby s.StepOrder
         select new RunningStepRow(s.StepName, u == null ? null : u.FullName, s.StepStatus)).FirstOrDefaultAsync(ct);

    public Task<RunningSigningRow?> RunningSigningAsync(Guid id, CancellationToken ct) =>
        db.Set<SigningSession>().AsNoTracking().Where(s => s.StatementId == id && Active.Contains(s.Status))
            .OrderByDescending(s => s.SentAt)
            .Select(s => new RunningSigningRow(s.Status, s.SentAt, s.CustomerSignerName, s.CompanySignedAt)).FirstOrDefaultAsync(ct);

    public Task<bool> HasPendingCancellationAsync(Guid id, CancellationToken ct) =>
        PendingOf(ChangeRequestType.Cancellation).AnyAsync(r => r.StatementId == id, ct);

    private static readonly SigningStatus[] Active = [SigningStatus.Signing, SigningStatus.PendingSend];

    public async Task<Guid?> RequestAsync(Actor actor, Guid id, PaymentStatus[] from, string code, string reason, CancellationToken ct,
        Guid? scopedAccountant = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var statement = await Lock(id, from, ct);
        // A new approval round may have been submitted since the service's check; decide the scope on the locked row.
        if (statement is not null && scopedAccountant is { } accountant && !await InScopeAsync(accountant, id, ct))
            throw new BusinessException("NOT_FOUND", 404);
        if (statement is null || await db.Set<ChangeRequest>().AnyAsync(r => r.StatementId == id && r.Status == ChangeRequestStatus.Pending
                && (r.RequestType == ChangeRequestType.Cancellation || r.RequestType == ChangeRequestType.Revision), ct))
            return null;
        var now = await db.ClockTimestampAsync(ct);
        var request = Guid.NewGuid();
        db.Add(new ChangeRequest
        {
            RequestId = request, RequestType = ChangeRequestType.Cancellation, RecordType = DocumentRecordType.PaymentStatement,
            StatementId = id, Reason = reason, Status = ChangeRequestStatus.Pending, RequestedBy = actor.Id, RequestedAt = now
        });
        var board = await db.UserAccounts.Where(u => (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) && u.Status == UserStatus.Active)
            .Select(u => u.UserId).ToArrayAsync(ct);
        foreach (var member in board) Notify(member, id, NotificationKinds.PaymentCancellationSubmitted($"bảng thanh toán {code}", reason), now);
        Audit(actor, id, Requested, now, statement.Status, statement.Status, new { requestId = request, reason }, reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return request;
    }

    public async Task<bool> DecideAsync(Actor actor, Guid id, Guid request, PaymentStatus[] from, bool approve, string code, string comment,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var statement = await Lock(id, from, ct);
        var pending = statement is null ? null : await db.Set<ChangeRequest>().SingleOrDefaultAsync(r => r.RequestId == request
            && r.StatementId == id && r.RequestType == ChangeRequestType.Cancellation && r.Status == ChangeRequestStatus.Pending, ct);
        if (statement is null || pending is null) return false;
        var now = await db.ClockTimestampAsync(ct);
        pending.Status = approve ? ChangeRequestStatus.Approved : ChangeRequestStatus.Rejected;
        pending.ApprovedBy = actor.Id;
        pending.ApproverComment = comment;
        pending.DecidedAt = now;
        Audit(actor, id, approve ? Approved : Rejected, now, statement.Status, statement.Status, new { requestId = request, comment }, comment);
        var decided = NotificationKinds.CancellationDecided($"bảng thanh toán {code}", approve, comment);
        // The requester and the statement's creator always hear the result; open-step assignees only when it was cancelled.
        var recipients = new HashSet<Guid> { pending.RequestedBy, statement.CreatedBy };
        if (approve)
        {
            recipients.UnionWith(await CancelStatement(actor, statement, request, pending.Reason, now, ct));
            await QueueCustomerNotice(actor, statement, now, ct);
        }
        foreach (var recipient in recipients) Notify(recipient, id, decided, now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <returns>Assignees of the approval steps that were still open.</returns>
    private async Task<List<Guid>> CancelStatement(Actor actor, PaymentStatement statement, Guid request, string reason, DateTime now, CancellationToken ct)
    {
        var id = statement.StatementId;
        var assignees = await PaymentWorkflow.StopAsync(db, id, ApprovalResult.Withdrawn, "StatementCancelled", reason, now, ct);
        var before = statement.Status;
        statement.Status = PaymentStatus.Cancelled;
        Audit(actor, id, Cancelled, now, before, PaymentStatus.Cancelled, new { requestId = request, reason }, reason);
        return assignees;
    }

    // Only customers who already received the figures are told; the worker sends it after commit and retries on failure.
    private async Task QueueCustomerNotice(Actor actor, PaymentStatement statement, DateTime now, CancellationToken ct)
    {
        var sent = await db.Set<Reconciliation>().AsNoTracking()
            .Where(r => r.StatementId == statement.StatementId && r.SentToCustomerAt != null && r.CustomerEmail != null && r.CustomerEmail != "")
            .Select(r => new { r.CustomerEmail, r.CustomerContactName }).FirstOrDefaultAsync(ct);
        if (sent is null) return;
        var period = statement.BillingPeriod.Length == 7 ? $"{statement.BillingPeriod[5..]}/{statement.BillingPeriod[..4]}" : statement.BillingPeriod;
        db.Add(new MailOutbox
        {
            Id = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, PaymentStatementId = statement.StatementId,
            Purpose = CustomerNotice, Channel = "Email", Party = "customer", Recipient = sent.CustomerEmail!,
            Subject = $"Hủy bảng thanh toán {statement.Code} · kỳ {period}",
            Body = string.Join('\n',
                $"Kính gửi {(string.IsNullOrWhiteSpace(sent.CustomerContactName) ? "Quý khách" : sent.CustomerContactName)},", "",
                $"Bảng thanh toán {statement.Code} kỳ {period} của {statement.CustomerNameSnapshot} đã bị hủy.",
                "Số liệu chúng tôi đã gửi trước đó cho bảng này không còn hiệu lực. Chúng tôi sẽ liên hệ khi có bảng thanh toán thay thế."),
            State = "Pending", NextAttemptAt = now, CreatedBy = actor.Id, CreatedAt = now
        });
    }

    private async Task<PaymentStatement?> Lock(Guid id, PaymentStatus[] from, CancellationToken ct)
    {
        var statement = await db.Set<PaymentStatement>().Where(s => s.StatementId == id).ForUpdate().SingleOrDefaultAsync(ct);
        return statement is not null && from.Contains(statement.Status) ? statement : null;
    }

    // Queued in the same transaction and published by the delivery worker, which retries; a delivery failure never undoes the request.
    private void Notify(Guid recipient, Guid statement, string content, DateTime now) =>
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.PaymentStatement, RecordId = statement,
            Content = content, IsRead = false, SendStatus = SendStatus.Pending, CreatedAt = now
        });

    private void Audit(Actor actor, Guid id, string action, DateTime now, PaymentStatus before, PaymentStatus after, object value, string? note) =>
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = EntityType, EntityId = id, Action = action, ActorId = actor.Id, ActedAt = now,
            StatusBefore = before.ToString(), StatusAfter = after.ToString(), ValueAfter = JsonSerializer.Serialize(value, Web), Note = note,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
}
