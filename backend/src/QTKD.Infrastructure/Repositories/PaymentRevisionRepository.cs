using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class PaymentRevisionRepository(QtkdDbContext db, IHttpContextAccessor? http = null) : IPaymentRevisionRepository
{
    public const string Requested = "PAYMENT_REVISION_REQUESTED";
    public const string Withdrawn = "PAYMENT_REVISION_WITHDRAWN";
    public const string Approved = "PAYMENT_REVISION_APPROVED";
    public const string Rejected = "PAYMENT_REVISION_REJECTED";
    public const string Closed = "PAYMENT_REVISION_CLOSED";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly PaymentStatus[] Finished = [PaymentStatus.Issued, PaymentStatus.Rejected, PaymentStatus.Cancelled];

    public async Task<IReadOnlyList<PaymentRevisionRow>> RequestsAsync(Guid statementId, CancellationToken ct)
    {
        var rows = await (from r in db.Set<ChangeRequest>().AsNoTracking()
                          where r.StatementId == statementId && r.RequestType == ChangeRequestType.Revision
                          join u in db.UserAccounts on r.RequestedBy equals u.UserId
                          from d in db.UserAccounts.Where(d => d.UserId == r.ApprovedBy).DefaultIfEmpty()
                          from a in db.Set<Attachment>().Where(a => a.ChangeRequestId == r.RequestId).DefaultIfEmpty()
                          orderby r.RequestedAt descending, r.RequestId descending
                          select new { Request = r, By = u.FullName, DecidedBy = d == null ? null : d.FullName, File = a }).ToListAsync(ct);
        return rows.Select(x => new PaymentRevisionRow(x.Request.RequestId, x.Request.Source ?? "Review", x.Request.StatementStatus, x.Request.LineIds,
            x.Request.Description ?? x.Request.Reason, x.Request.Reason, x.Request.Status, x.Request.RequestedBy, x.By, x.Request.RequestedAt,
            x.DecidedBy, x.Request.ApproverComment, x.Request.DecidedAt, x.Request.WithdrawnReason, x.Request.WithdrawnAt,
            x.File is null ? null : new FileMetadata(x.File.AttachmentId, x.File.FileName, x.File.FileSize, x.File.ContentType, x.File.FilePath)))
            .ToList();
    }

    public async Task<IReadOnlyList<PendingRevisionRow>> PendingAsync(CancellationToken ct) =>
        await (from r in db.Set<ChangeRequest>().AsNoTracking()
               where r.RequestType == ChangeRequestType.Revision && r.Status == ChangeRequestStatus.Pending
               join s in db.Set<PaymentStatement>() on r.StatementId equals (Guid?)s.StatementId
               join c in db.Contracts on s.ContractId equals c.ContractId
               join u in db.UserAccounts on r.RequestedBy equals u.UserId
               orderby r.RequestedAt, r.RequestId
               select new PendingRevisionRow(r.RequestId, s.Code, c.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod, s.Status, s.TotalAmount,
                   r.Source ?? "Review", r.Reason, u.FullName, r.RequestedAt)).ToListAsync(ct);

    public Task<string?> AdjustmentInProgressAsync(Guid statementId, CancellationToken ct) =>
        db.Set<PaymentStatement>().AsNoTracking().Where(s => s.OriginalStatementId == statementId && !Finished.Contains(s.Status))
            .OrderByDescending(s => s.CreatedAt).Select(s => s.Code).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PaymentAdjustmentRow>> AdjustmentsAsync(Guid statementId, CancellationToken ct) =>
        await db.Set<PaymentStatement>().AsNoTracking().Where(s => s.OriginalStatementId == statementId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new PaymentAdjustmentRow(s.Code, s.Status, s.TotalAmount, s.VolumeRevision, s.CreatedAt)).ToListAsync(ct);

    public async Task<Guid?> RequestAsync(Actor actor, Guid statementId, PaymentStatus[] from, string code, NewPaymentRevision request,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var statement = await db.Set<PaymentStatement>().Where(s => s.StatementId == statementId).ForUpdate().SingleOrDefaultAsync(ct);
        if (statement is null || !from.Contains(statement.Status)) return null;
        if (await db.Set<ChangeRequest>().AnyAsync(r => r.StatementId == statementId && r.Status == ChangeRequestStatus.Pending
                && (r.RequestType == ChangeRequestType.Cancellation || r.RequestType == ChangeRequestType.Revision), ct))
            return null;
        if (statement.Status is PaymentStatus.Signed or PaymentStatus.Issued && await AdjustmentInProgressAsync(statementId, ct) is not null) return null;

        var now = await db.ClockTimestampAsync(ct);
        var id = Guid.NewGuid();
        db.Add(new ChangeRequest
        {
            RequestId = id, RequestType = ChangeRequestType.Revision, RecordType = DocumentRecordType.PaymentStatement, StatementId = statementId,
            Reason = request.Reason, Description = request.Description, Source = request.Source, StatementStatus = statement.Status,
            LineIds = request.LineIds.ToList(), Status = ChangeRequestStatus.Pending, RequestedBy = actor.Id, RequestedAt = now,
        });
        // The request row must exist before the attachment that points to it.
        await db.SaveChangesAsync(ct);
        if (request.File is { } file)
            db.Add(new Attachment
            {
                AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, StatementId = statementId, ChangeRequestId = id,
                FileName = request.FileName!, FilePath = file.StorageKey, ContentType = request.FileContentType!, FileSize = file.Size,
                UploadedBy = actor.Id, UploadedAt = now,
            });

        var board = await Board(ct);
        foreach (var member in board) Notify(member, statementId, NotificationKinds.PaymentRevisionSubmitted(code, actor.Name, request.Reason), now);
        foreach (var assignee in await OpenStepAssignees(statementId, ct))
            if (!board.Contains(assignee)) Notify(assignee, statementId, NotificationKinds.PaymentRevisionPaused(code), now);
        Audit(actor, statementId, Requested, now, statement.Status,
            new { requestId = id, request.Source, request.LineIds, request.Description, file = request.FileName }, request.Reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> WithdrawAsync(Actor actor, Guid statementId, Guid requestId, string code, string reason, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var statement = await db.Set<PaymentStatement>().Where(s => s.StatementId == statementId).ForUpdate().SingleOrDefaultAsync(ct);
        var pending = statement is null ? null : await db.Set<ChangeRequest>().SingleOrDefaultAsync(r => r.RequestId == requestId
            && r.StatementId == statementId && r.RequestType == ChangeRequestType.Revision && r.Status == ChangeRequestStatus.Pending
            && r.RequestedBy == actor.Id, ct);
        if (statement is null || pending is null) return false;

        var now = await db.ClockTimestampAsync(ct);
        pending.Status = ChangeRequestStatus.Withdrawn;
        pending.WithdrawnReason = reason;
        pending.WithdrawnAt = now;
        foreach (var member in await Board(ct)) Notify(member, statementId, NotificationKinds.PaymentRevisionWithdrawn(code, actor.Name, reason), now);
        Audit(actor, statementId, Withdrawn, now, statement.Status, new { requestId }, reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<RevisionDecisionOutcome> DecideAsync(Actor actor, Guid statementId, Guid requestId, string code, bool approve,
        string comment, bool confirmSigned, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var statement = await db.Set<PaymentStatement>().Where(s => s.StatementId == statementId).ForUpdate().SingleOrDefaultAsync(ct);
        var pending = statement is null ? null : await db.Set<ChangeRequest>().SingleOrDefaultAsync(r => r.RequestId == requestId
            && r.StatementId == statementId && r.RequestType == ChangeRequestType.Revision && r.Status == ChangeRequestStatus.Pending, ct);
        if (statement is null || pending is null) return RevisionDecisionOutcome.Decided;

        var now = await db.ClockTimestampAsync(ct);
        var before = statement.Status;
        var signed = before is PaymentStatus.Signed or PaymentStatus.Issued;
        RevisionDecisionOutcome outcome;
        if (before is PaymentStatus.Rejected or PaymentStatus.Cancelled)
        {
            var status = before == PaymentStatus.Rejected ? "bị từ chối" : "bị hủy";
            Decide(pending, actor, ChangeRequestStatus.Rejected, $"Yêu cầu được đóng vì bảng đã {status}.", now);
            Notify(pending.RequestedBy, statementId, NotificationKinds.PaymentRevisionClosed(code, status), now);
            Audit(actor, statementId, Closed, now, before, new { requestId }, comment);
            outcome = RevisionDecisionOutcome.Closed;
        }
        else if (approve && signed && pending.StatementStatus is not (PaymentStatus.Signed or PaymentStatus.Issued) && !confirmSigned)
            return RevisionDecisionOutcome.SignedConfirm;
        else if (!approve)
        {
            Decide(pending, actor, ChangeRequestStatus.Rejected, comment, now);
            Notify(pending.RequestedBy, statementId, NotificationKinds.PaymentRevisionRejected(code, comment), now);
            Audit(actor, statementId, Rejected, now, before, new { requestId }, comment);
            outcome = RevisionDecisionOutcome.Done;
        }
        else if (signed)
        {
            Decide(pending, actor, ChangeRequestStatus.Approved, comment, now);
            foreach (var accountant in new[] { pending.RequestedBy, statement.CreatedBy }.Distinct())
                Notify(accountant, statementId, NotificationKinds.PaymentRevisionAdjust(code, comment), now);
            Audit(actor, statementId, Approved, now, before, new { requestId }, comment);
            outcome = RevisionDecisionOutcome.Done;
        }
        else
        {
            Decide(pending, actor, ChangeRequestStatus.Approved, comment, now);
            var assignees = await PaymentWorkflow.StopAsync(db, statementId, ApprovalResult.RevisionRequested, "RevisionApproved", pending.Reason, now, ct);
            if (before is PaymentStatus.Submitted or PaymentStatus.Approved or PaymentStatus.Signing) statement.Status = PaymentStatus.Revision;
            var accountants = new[] { pending.RequestedBy, statement.CreatedBy }.Distinct().ToList();
            foreach (var accountant in accountants) Notify(accountant, statementId, NotificationKinds.PaymentRevisionApproved(code, comment), now);
            foreach (var assignee in assignees.Except(accountants))
                Notify(assignee, statementId, NotificationKinds.PaymentRevisionStopped(code), now);
            Audit(actor, statementId, Approved, now, before, statement.Status, new { requestId }, comment);
            outcome = RevisionDecisionOutcome.Done;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return outcome;
    }

    private static void Decide(ChangeRequest request, Actor actor, ChangeRequestStatus status, string comment, DateTime now)
    {
        request.Status = status;
        request.ApprovedBy = actor.Id;
        request.ApproverComment = comment;
        request.DecidedAt = now;
    }

    private Task<List<Guid>> Board(CancellationToken ct) =>
        db.UserAccounts.Where(u => (u.Role == UserRole.BoardMember || u.Role == UserRole.BoardChair) && u.Status == UserStatus.Active)
            .Select(u => u.UserId).ToListAsync(ct);

    private Task<List<Guid>> OpenStepAssignees(Guid statementId, CancellationToken ct)
    {
        var rounds = db.Set<ApprovalRound>().Where(r => r.StatementId == statementId && r.Result == ApprovalResult.Running);
        return db.Set<ApprovalStep>().Where(s => rounds.Any(r => r.RoundId == s.RoundId) && s.Decision == null && s.AssigneeId != null)
            .Select(s => s.AssigneeId!.Value).Distinct().ToListAsync(ct);
    }

    // Queued in the same transaction and published by the delivery worker, which retries; a delivery failure never undoes the request.
    private void Notify(Guid recipient, Guid statement, string content, DateTime now) =>
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.PaymentStatement, RecordId = statement,
            Content = content, IsRead = false, SendStatus = SendStatus.Pending, CreatedAt = now
        });

    private void Audit(Actor actor, Guid id, string action, DateTime now, PaymentStatus status, object value, string note) =>
        Audit(actor, id, action, now, status, status, value, note);

    private void Audit(Actor actor, Guid id, string action, DateTime now, PaymentStatus status, PaymentStatus after, object value, string note) =>
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "PaymentStatement", EntityId = id, Action = action, ActorId = actor.Id, ActedAt = now,
            StatusBefore = status.ToString(), StatusAfter = after.ToString(), ValueAfter = JsonSerializer.Serialize(value, Web), Note = note,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
}
