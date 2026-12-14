using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;

namespace QTKD.Application.Features.Payments;

public sealed partial class PaymentService
{
    private const string Pending = "Pending", Confirmed = "Confirmed", Discrepancy = "Discrepancy", Stale = "Stale";

    public async Task<PaymentDetail> SendVolume(Actor actor, string code, CancellationToken ct)
    {
        await repository.WriteAsync(async () =>
        {
            var (record, source) = await LoadStatement(code, true, ct);
            var s = record.Statement;
            if (s.CreatedBy != actor.Id)
                throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người lập bảng thanh toán được gửi xác nhận sản lượng." });
            var blocker = VolumeBlocker(s, SourceChange(record, source));
            if (blocker is not null) throw new BusinessException("PAYMENT_NOT_RECONCILABLE", 409, new { message = blocker });

            var current = await repository.ReconciliationAsync(s.StatementId, true, ct);
            var result = VolumeResult(current, s, null);
            if (result is { Status: Pending or Confirmed })
                throw new BusinessException("VOLUME_RECONCILIATION_EXISTS", 409, new
                {
                    message = result.Status == Pending
                        ? "Bảng đã có yêu cầu xác nhận sản lượng đang chờ Phòng Khai thác xác nhận."
                        : "Sản lượng của bảng đã được Phòng Khai thác xác nhận.",
                });

            var row = current?.Row;
            if (row is null)
            {
                row = new Reconciliation { ReconciliationId = Guid.NewGuid(), StatementId = s.StatementId };
                repository.AddReconciliation(row);
            }
            var now = Now;
            row.VolumeStatus = Pending;
            row.VolumeRequestedBy = actor.Id;
            row.VolumeRequestedAt = now;
            row.VolumeRevision = s.VolumeRevision;
            row.VolumeConfirmedBy = null;
            row.VolumeConfirmedAt = null;
            row.DiscrepancyNote = null;
            row.DiscrepancyLineIds = [];
            ResetPriceAndCustomer(row);
            foreach (var reviewer in await repository.VolumeReviewersAsync(s.StatementId, now, ct))
                repository.Notify(reviewer, s.StatementId, NotificationKinds.VolumeRequested(s.Code, PeriodLabel(s.BillingPeriod), actor.Name), now);
            repository.AddHistory(s.StatementId, actor.Id, "PAYMENT_VOLUME_SEND", s.Status, s.Status);
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await Get(actor, code, ct);
    }

    public async Task<PaymentVolumePage> VolumeQueue(Actor actor, PaymentVolumeQuery request, CancellationToken ct)
    {
        RequireOperationsVolumeReviewer(actor);
        if (request.Page < 1 || request.PageSize is < 1 or > 100 || request.Tab is not (null or "" or "pending" or "done"))
            throw new BusinessException("VALIDATION", 400);
        var query = request with { Search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim() };
        var (items, total, pending, done) = await repository.VolumeQueueAsync(query, AssigneeOnly(actor), Now, ct);
        return new PaymentVolumePage(items, total, query.Page, query.PageSize, pending, done);
    }

    public async Task<PaymentVolumeReview> VolumeReview(Actor actor, string code, CancellationToken ct)
    {
        RequireOperationsVolumeReviewer(actor);
        var (record, source) = await LoadStatement(code, false, ct);
        await EnsureVolumeScope(actor, record.Statement.StatementId, ct);
        var reconciliation = await repository.ReconciliationAsync(record.Statement.StatementId, false, ct);
        return await Review(record, source, reconciliation, ct);
    }

    public Task<PaymentVolumeReview> ConfirmVolume(Actor actor, string code, PaymentVolumeConfirm request, CancellationToken ct) =>
        Answer(actor, code, request.Revision, review =>
        {
            var differing = review.Lines.Where(l => l.Difference != 0).ToList();
            if (differing.Count > 0)
                throw new BusinessException("VOLUME_DIFFERENCE", 409, new
                {
                    message = $"Còn {differing.Count} dòng chênh lệch giữa sản lượng tính phí và dữ liệu vận hành. Hãy báo sai lệch để Kế toán xử lý.",
                    lineIds = differing.Select(l => l.LineId),
                });
            return (Confirmed, null, []);
        }, (s, by) => NotificationKinds.VolumeConfirmed(s.Code, by, s.VolumeRevision), ct);

    public Task<PaymentVolumeReview> ReportVolume(Actor actor, string code, PaymentVolumeReport request, CancellationToken ct)
    {
        RequireOperationsVolumeReviewer(actor);
        var note = request.Note?.Trim();
        if (string.IsNullOrEmpty(note))
            throw new BusinessException("VALIDATION", 400, new { field = "note", message = "Vui lòng nhập ghi chú sai lệch." });
        if (note.Length > 2000)
            throw new BusinessException("VALIDATION", 400, new { field = "note", message = "Ghi chú tối đa 2000 ký tự." });
        var lineIds = request.LineIds?.Distinct().ToList() ?? [];
        if (lineIds.Count == 0)
            throw new BusinessException("VALIDATION", 400, new { field = "lineIds", message = "Vui lòng chọn dòng sai lệch." });
        return Answer(actor, code, request.Revision, review =>
        {
            if (lineIds.Any(id => review.Lines.All(l => l.LineId != id)))
                throw new BusinessException("VALIDATION", 400, new { field = "lineIds", message = "Dòng sai lệch không thuộc bảng thanh toán." });
            return (Discrepancy, note, lineIds);
        }, (s, by) => NotificationKinds.VolumeDiscrepancy(s.Code, by, note), ct);
    }

    private async Task<PaymentVolumeReview> Answer(Actor actor, string code, int revision,
        Func<PaymentVolumeReview, (string Status, string? Note, List<Guid> LineIds)> decide, Func<PaymentStatement, string, string> message,
        CancellationToken ct)
    {
        RequireOperationsVolumeReviewer(actor);
        await repository.WriteAsync(async () =>
        {
            var (record, source) = await LoadStatement(code, true, ct);
            var s = record.Statement;
            await EnsureVolumeScope(actor, s.StatementId, ct);
            var current = await repository.ReconciliationAsync(s.StatementId, true, ct);
            if (current is not { Row.VolumeStatus: not null }) throw new BusinessException("NOT_FOUND", 404);
            var review = await Review(record, source, current, ct);
            if (review.Result.Status is Confirmed or Discrepancy)
                throw new BusinessException("VOLUME_ALREADY_PROCESSED", 409, new { message = Processed(review.Result) });
            if (!review.CanAct) throw new BusinessException("VOLUME_SOURCE_CHANGED", 409, new { message = review.Blocker });
            if (revision != s.VolumeRevision)
                throw new BusinessException("VOLUME_SOURCE_CHANGED", 409, new { message = "Bảng thanh toán đã thay đổi. Vui lòng tải lại trước khi xác nhận sản lượng." });

            var (status, note, lineIds) = decide(review);
            var row = current.Row;
            var now = Now;
            row.VolumeStatus = status;
            row.VolumeConfirmedBy = actor.Id;
            row.VolumeConfirmedAt = now;
            row.DiscrepancyNote = note;
            row.DiscrepancyLineIds = lineIds;
            if (row.VolumeRequestedBy is { } requester) repository.Notify(requester, s.StatementId, message(s, actor.Name), now);
            repository.AddHistory(s.StatementId, actor.Id, status == Confirmed ? "PAYMENT_VOLUME_CONFIRM" : "PAYMENT_VOLUME_DISCREPANCY",
                s.Status, s.Status);
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await VolumeReview(actor, code, ct);
    }

    private static void RequireOperationsVolumeReviewer(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.OperationsStaff) or nameof(UserRole.OperationsManager)))
            throw new BusinessException("FORBIDDEN", 403, new
            {
                message = "Chỉ Phòng Khai thác mới có quyền xem và xác nhận sản lượng trên bảng thanh toán.",
            });
    }

    /// <summary>Operations staff work only on statements with a line in an area currently assigned to them; managers see all.</summary>
    private static Guid? AssigneeOnly(Actor actor) => actor.Role == nameof(UserRole.OperationsManager) ? null : actor.Id;

    private async Task EnsureVolumeScope(Actor actor, Guid statementId, CancellationToken ct)
    {
        if (AssigneeOnly(actor) is { } user && !await repository.AssignedToStatementAsync(user, statementId, Now, ct))
            throw new BusinessException("NOT_FOUND", 404);
    }

    private async Task<(PaymentStatementRecord, PaymentSource)> LoadStatement(string code, bool forUpdate, CancellationToken ct)
    {
        var record = await repository.FindAsync(code, forUpdate, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        return (record, await Load(s.ContractId, s.BillingPeriod, forUpdate, ct));
    }

    private async Task<PaymentVolumeReview> Review(PaymentStatementRecord record, PaymentSource source, PaymentReconciliationRecord? reconciliation,
        CancellationToken ct)
    {
        var s = record.Statement;
        var change = SourceChange(record, source);
        var result = VolumeResult(reconciliation, s, change) ?? throw new BusinessException("NOT_FOUND", 404);
        var locked = source.Lines.ToDictionary(l => l.VolumeLineId);
        var operational = await repository.OperationalAsync(record.Lines.Select(l => l.Line.VolumeLineId).ToList(), ct);
        var lines = record.Lines.Select(l =>
        {
            decimal? lockedQuantity = locked.TryGetValue(l.Line.VolumeLineId, out var v) ? v.Quantity : null;
            var actual = operational.TryGetValue(l.Line.VolumeLineId, out var o) ? o : null;
            var quantity = actual?.Quantity ?? lockedQuantity ?? 0;
            return new PaymentVolumeLine(l.Line.LineId, l.ServiceName, l.AreaCode, l.Unit, l.Line.Quantity, lockedQuantity, quantity, actual?.Document,
                quantity - l.Line.Quantity);
        }).ToList();
        var blocker = result.Status == Stale
            ? "Sản lượng của kỳ đã được khóa lại với phiên bản mới. Yêu cầu xác nhận này không còn hiệu lực; Kế toán sẽ xử lý và gửi lại."
            : VolumeBlocker(s, change);
        return new PaymentVolumeReview(s.Code, s.Status.ToString(), record.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod, s.VolumeRevision,
            result, lines, blocker, result.Status == Pending && blocker is null);
    }

    private static string? VolumeBlocker(PaymentStatement statement, PaymentSourceChange? change) =>
        statement.Status != PaymentStatus.Calculated ? "Bảng thanh toán không ở trạng thái Đã tính tiền."
        : change is { PeriodUnlocked: true } ? change.Message
        : change is not null ? $"{change.Message} Cần xử lý thay đổi dữ liệu nguồn trước khi xác nhận sản lượng."
        : null;

    internal static PaymentVolumeResult? VolumeResult(PaymentReconciliationRecord? reconciliation, PaymentStatement statement,
        PaymentSourceChange? change)
    {
        if (reconciliation is not { Row: { VolumeStatus: { } status } row }) return null;
        var stale = status != Discrepancy && (row.VolumeRevision != statement.VolumeRevision || change is { NewVolumeRevision: not null });
        return new PaymentVolumeResult(stale ? Stale : status, reconciliation.RequestedByName, row.VolumeRequestedAt, reconciliation.ActorName,
            row.VolumeConfirmedAt, row.VolumeRevision ?? statement.VolumeRevision, row.DiscrepancyNote, row.DiscrepancyLineIds);
    }

    private static string Processed(PaymentVolumeResult result) =>
        $"Yêu cầu đã được {result.ActorName} {(result.Status == Confirmed ? "xác nhận sản lượng" : "báo sai lệch")} lúc {LocalDate(result.ActedAt!.Value):HH:mm dd/MM/yyyy}.";
}
