using System.Net.Mail;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

public sealed partial class PaymentService
{
    private const string Unchecked = "Unchecked", Matched = "Matched", Mismatched = "Mismatched";

    public async Task<PaymentReconcileView> GetReconciliation(Actor actor, string code, CancellationToken ct)
    {
        var (record, source) = await LoadStatement(code, false, ct);
        RequireCreator(actor, record.Statement);
        var current = await repository.ReconciliationAsync(record.Statement.StatementId, false, ct);
        return await ReconcileView(record, source, current, ct);
    }

    public Task<PaymentReconcileView> ConfirmPrices(Actor actor, string code, CancellationToken ct) =>
        Reconcile(actor, code, (record, source, row) =>
        {
            RequirePriceOpen(row);
            var mismatched = PriceLines(record, source).Where(l => !l.Matched).ToList();
            if (mismatched.Count > 0)
                throw new BusinessException("PRICE_MISMATCH", 409, new
                {
                    message = $"Còn {mismatched.Count} dòng có đơn giá khác bảng giá có hiệu lực của kỳ. Hãy ghi nhận đơn giá không khớp.",
                    lineIds = mismatched.Select(l => l.LineId),
                });
            row.PriceConfirmedAt = Now;
            row.PriceCheckedBy = actor.Id;
            return "PAYMENT_PRICE_CONFIRM";
        }, ct);

    public Task<PaymentReconcileView> RecordPriceMismatch(Actor actor, string code, PaymentPriceMismatch request, CancellationToken ct)
    {
        var note = Required(request.Note, "note", "Vui lòng nhập nội dung sai lệch đơn giá.");
        return Reconcile(actor, code, (_, _, row) =>
        {
            RequirePriceOpen(row);
            row.PriceMismatchNote = note;
            row.PriceMismatchAt = Now;
            row.PriceCheckedBy = actor.Id;
            return "PAYMENT_PRICE_MISMATCH";
        }, ct);
    }

    public Task<PaymentReconcileView> CompleteReconciliation(Actor actor, string code, PaymentReconcileComplete request, CancellationToken ct)
    {
        var note = request.Note?.Trim();
        if (note?.Length > 2000)
            throw new BusinessException("VALIDATION", 400, new { field = "note", message = "Ghi chú đối soát tối đa 2000 ký tự." });
        return Reconcile(actor, code, (record, _, row) =>
        {
            var missing = Missing(row, true);
            if (missing.Count > 0)
                throw new BusinessException("RECONCILIATION_INCOMPLETE", 409, new { message = $"Còn thiếu: {string.Join("; ", missing)}.", missing });
            var s = record.Statement;
            row.ReconciledBy = actor.Id;
            row.CompletedAt = Now;
            row.ReconcileNote = string.IsNullOrEmpty(note) ? null : note;
            s.Status = PaymentStatus.Reconciled;
            repository.AddHistory(s.StatementId, actor.Id, "PAYMENT_RECONCILE", PaymentStatus.Calculated, PaymentStatus.Reconciled);
            return null;
        }, ct);
    }

    private Task<PaymentReconcileView> Reconcile(Actor actor, string code,
        Func<PaymentStatementRecord, PaymentSource, Reconciliation, string?> act, CancellationToken ct) =>
        ReconcileAsync(actor, code, (record, source, row) => Task.FromResult(act(record, source, row)), ct);

    private async Task<PaymentReconcileView> ReconcileAsync(Actor actor, string code,
        Func<PaymentStatementRecord, PaymentSource, Reconciliation, Task<string?>> act, CancellationToken ct)
    {
        await Step(actor, actor.Id, code, act, ct);
        return await GetReconciliation(actor, code, ct);
    }

    /// <summary>Runs one reconciliation step under the statement lock; the step returns the history action, if any. Only the creator acts unless actor is null (the customer's own link).</summary>
    private async Task Step(Actor? actor, Guid historyBy, string code,
        Func<PaymentStatementRecord, PaymentSource, Reconciliation, Task<string?>> act, CancellationToken ct) =>
        await repository.WriteAsync(async () =>
        {
            var (record, source) = await LoadStatement(code, true, ct);
            var s = record.Statement;
            if (actor is not null) RequireCreator(actor, s);
            var current = await repository.ReconciliationAsync(s.StatementId, true, ct);
            var change = SourceChange(record, source);
            var blocker = ReconcileBlocker(s, change, VolumeResult(current, s, change));
            if (blocker is not null) throw new BusinessException("PAYMENT_NOT_RECONCILABLE", 409, new { message = blocker });
            if (await act(record, source, current!.Row) is { } action) repository.AddHistory(s.StatementId, historyBy, action, s.Status, s.Status);
            await repository.SaveAsync(ct);
            return true;
        }, ct);

    private async Task<PaymentReconcileView> ReconcileView(PaymentStatementRecord record, PaymentSource source, PaymentReconciliationRecord? current,
        CancellationToken ct)
    {
        var s = record.Statement;
        var change = s.Status == PaymentStatus.Calculated ? SourceChange(record, source) : null;
        var volume = VolumeResult(current, s, change);
        var row = current?.Row;
        var price = row switch
        {
            { PriceConfirmedAt: { } at } => new PaymentPriceResult(Matched, current!.PriceByName, at, null),
            { PriceMismatchAt: { } at } => new PaymentPriceResult(Mismatched, current!.PriceByName, at, row.PriceMismatchNote),
            _ => new PaymentPriceResult(Unchecked, null, null, null),
        };
        var activity = await repository.CustomerActivityAsync(s.StatementId, ct);
        var latestSend = activity.Sends.LastOrDefault(x => IsCurrent(x.At, row));
        var customer = new PaymentCustomerAnswer(row?.SentToCustomerAt, row?.CustomerContactName, row?.CustomerEmail, row?.CustomerResult?.ToString(),
            row?.CustomerFeedback, current?.CustomerByName, row?.CustomerResultAt, latestSend?.Channel);
        var missing = s.Status == PaymentStatus.Reconciled ? [] : Missing(row, volume is { Status: Confirmed });
        return new PaymentReconcileView(s.Code, s.Status.ToString(), record.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod,
            $"{record.PriceListCode} · phiên bản {record.PriceListVersionNo} · hiệu lực từ {record.PriceListFrom:dd/MM/yyyy}",
            s.Subtotal, s.TaxAmount, s.TotalAmount, volume, price, PriceLines(record, source), customer,
            await repository.ContactsAsync(source.Contract.Customer.Id, ct), missing,
            s.Status == PaymentStatus.Reconciled ? null : ReconcileBlocker(s, change, volume),
            row?.ReconcileNote, current?.ReconciledByName, row?.CompletedAt, CustomerHistory(activity, row), ContentStamp(row));
    }

    private static List<PaymentPriceLine> PriceLines(PaymentStatementRecord record, PaymentSource source)
    {
        var prices = source.Lines.ToDictionary(l => l.VolumeLineId, l => l.Price?.UnitPrice);
        return record.Lines.Select(l =>
        {
            var list = prices.GetValueOrDefault(l.Line.VolumeLineId);
            return new PaymentPriceLine(l.Line.LineId, l.ServiceName, l.AreaCode, l.Unit, l.Line.Quantity, l.Line.UnitPrice, list, list == l.Line.UnitPrice);
        }).ToList();
    }

    private static List<string> Missing(Reconciliation? row, bool volumeConfirmed)
    {
        var missing = new List<string>();
        if (!volumeConfirmed) missing.Add("Phòng Khai thác xác nhận sản lượng");
        if (row?.PriceConfirmedAt is null) missing.Add("Xác nhận đơn giá khớp");
        if (row?.CustomerResult != CustomerResult.Agreed) missing.Add("Khách hàng đồng ý số liệu");
        return missing;
    }

    private static string? ReconcileBlocker(PaymentStatement statement, PaymentSourceChange? change, PaymentVolumeResult? volume) =>
        statement.Status != PaymentStatus.Calculated ? "Bảng thanh toán không ở trạng thái Đã tính tiền."
        : change is { PeriodUnlocked: true } ? change.Message
        : change is not null ? $"{change.Message} Cần xử lý thay đổi dữ liệu nguồn và chỉnh sửa bảng trước khi đối soát."
        : volume is not { Status: Confirmed } ? "Sản lượng chưa được Phòng Khai thác xác nhận. Hãy gửi xác nhận sản lượng trước khi đối soát."
        : null;

    private static void RequireCreator(Actor actor, PaymentStatement statement)
    {
        if (statement.CreatedBy != actor.Id)
            throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người lập bảng thanh toán được đối soát bảng này." });
    }

    private static void RequirePriceOpen(Reconciliation row)
    {
        if (row.PriceConfirmedAt is not null)
            throw new BusinessException("PRICE_ALREADY_CHECKED", 409, new { message = "Đơn giá đã được xác nhận khớp." });
        if (row.PriceMismatchAt is not null)
            throw new BusinessException("PRICE_ALREADY_CHECKED", 409, new { message = "Đã ghi nhận đơn giá không khớp. Cần chỉnh sửa bảng thanh toán trước khi đối soát lại." });
    }

    private static void RequireCustomerOpen(Reconciliation row)
    {
        if (row.CustomerResult is { } result)
            throw new BusinessException("CUSTOMER_ALREADY_ANSWERED", 409, new
            {
                message = result == CustomerResult.Agreed
                    ? "Đã ghi nhận khách hàng đồng ý số liệu."
                    : "Đã ghi nhận khách hàng chưa đồng ý số liệu. Cần chỉnh sửa bảng thanh toán trước khi đối soát lại.",
            });
    }

    /// <summary>Clears the price and customer results: they no longer apply once volume confirmation is sent again.</summary>
    private static void ResetPriceAndCustomer(Reconciliation row)
    {
        row.PriceConfirmedAt = null;
        row.PriceMismatchAt = null;
        row.PriceMismatchNote = null;
        row.PriceCheckedBy = null;
        row.SentToCustomerAt = null;
        row.CustomerContactName = null;
        row.CustomerEmail = null;
        row.CustomerResult = null;
        row.CustomerFeedback = null;
        row.CustomerResultBy = null;
        row.CustomerResultAt = null;
    }

    private static string Required(string? value, string field, string message)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw new BusinessException("VALIDATION", 400, new { field, message });
        if (text.Length > 2000) throw new BusinessException("VALIDATION", 400, new { field, message = "Nội dung tối đa 2000 ký tự." });
        return text;
    }

    private static bool IsEmail(string value) =>
        value.Length <= 254 && MailAddress.TryCreate(value, out var a) && a.Address == value && value.Split('@')[^1].Contains('.');
}
