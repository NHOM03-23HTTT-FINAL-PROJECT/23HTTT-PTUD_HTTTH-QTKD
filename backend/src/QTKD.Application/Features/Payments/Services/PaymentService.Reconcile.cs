using System.Net;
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

    public async Task<PaymentReconcileView> SendToCustomer(Actor actor, string code, PaymentSendToCustomer request, CancellationToken ct)
    {
        var name = (request.Name ?? "").Trim();
        var email = (request.Email ?? "").Trim();
        if (name.Length is 0 or > 200)
            throw new BusinessException("VALIDATION", 400, new { field = "name", message = "Vui lòng nhập người nhận (tối đa 200 ký tự)." });
        if (!IsEmail(email))
            throw new BusinessException("VALIDATION", 400, new { field = "email", message = "Email người nhận không hợp lệ." });
        return await ReconcileAsync(actor, code, async (record, _, row) =>
        {
            if (row.PriceConfirmedAt is null)
                throw new BusinessException("PRICE_NOT_CONFIRMED", 409, new { message = "Cần xác nhận đơn giá khớp trước khi gửi số liệu cho khách hàng." });
            RequireCustomerOpen(row);
            var s = record.Statement;
            var subject = $"Số liệu thanh toán {s.Code} · kỳ {PeriodLabel(s.BillingPeriod)}";
            try { await mail.Send(email, subject, CustomerText(record, name), CustomerHtml(record, name), "", [], ct); }
            catch (BusinessException) { throw; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch
            {
                throw new BusinessException("MAIL_FAILED", 502, new { message = "Không gửi được email cho khách hàng. Vui lòng thử lại." });
            }
            row.SentToCustomerAt = Now;
            row.CustomerContactName = name;
            row.CustomerEmail = email;
            return "PAYMENT_SEND_CUSTOMER";
        }, ct);
    }

    public Task<PaymentReconcileView> RecordCustomerResponse(Actor actor, string code, PaymentCustomerResponse request, CancellationToken ct)
    {
        if (!Enum.TryParse<CustomerResult>(request.Result, out var result) || !Enum.IsDefined(result))
            throw new BusinessException("VALIDATION", 400, new { field = "result", message = "Chọn khách hàng đồng ý hoặc chưa đồng ý số liệu." });
        var feedback = request.Feedback?.Trim();
        if (string.IsNullOrEmpty(feedback)) feedback = null;
        if (result == CustomerResult.Disagreed && feedback is null)
            throw new BusinessException("VALIDATION", 400, new { field = "feedback", message = "Vui lòng nhập nội dung chênh lệch khách hàng phản hồi." });
        if (feedback?.Length > 2000)
            throw new BusinessException("VALIDATION", 400, new { field = "feedback", message = "Nội dung phản hồi tối đa 2000 ký tự." });
        return Reconcile(actor, code, (_, _, row) =>
        {
            if (row.SentToCustomerAt is null)
                throw new BusinessException("NOT_SENT_TO_CUSTOMER", 409, new { message = "Chưa gửi số liệu cho khách hàng." });
            RequireCustomerOpen(row);
            row.CustomerResult = result;
            row.CustomerFeedback = feedback;
            row.CustomerResultBy = actor.Id;
            row.CustomerResultAt = Now;
            return "PAYMENT_CUSTOMER_RESPONSE";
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

    /// <summary>Runs one reconciliation step under the statement lock; the step returns the history action, if any.</summary>
    private async Task<PaymentReconcileView> ReconcileAsync(Actor actor, string code,
        Func<PaymentStatementRecord, PaymentSource, Reconciliation, Task<string?>> act, CancellationToken ct)
    {
        await repository.WriteAsync(async () =>
        {
            var (record, source) = await LoadStatement(code, true, ct);
            var s = record.Statement;
            RequireCreator(actor, s);
            var current = await repository.ReconciliationAsync(s.StatementId, true, ct);
            var change = SourceChange(record, source);
            var blocker = ReconcileBlocker(s, change, VolumeResult(current, s, change));
            if (blocker is not null) throw new BusinessException("PAYMENT_NOT_RECONCILABLE", 409, new { message = blocker });
            if (await act(record, source, current!.Row) is { } action) repository.AddHistory(s.StatementId, actor.Id, action, s.Status, s.Status);
            await repository.SaveAsync(ct);
            return true;
        }, ct);
        return await GetReconciliation(actor, code, ct);
    }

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
        var customer = new PaymentCustomerAnswer(row?.SentToCustomerAt, row?.CustomerContactName, row?.CustomerEmail, row?.CustomerResult?.ToString(),
            row?.CustomerFeedback, current?.CustomerByName, row?.CustomerResultAt);
        var missing = s.Status == PaymentStatus.Reconciled ? [] : Missing(row, volume is { Status: Confirmed });
        return new PaymentReconcileView(s.Code, s.Status.ToString(), record.ContractCode, s.CustomerNameSnapshot, s.BillingPeriod,
            $"{record.PriceListCode} · phiên bản {record.PriceListVersionNo} · hiệu lực từ {record.PriceListFrom:dd/MM/yyyy}",
            s.Subtotal, s.TaxAmount, s.TotalAmount, volume, price, PriceLines(record, source), customer,
            await repository.ContactsAsync(source.Contract.Customer.Id, ct), missing,
            s.Status == PaymentStatus.Reconciled ? null : ReconcileBlocker(s, change, volume),
            row?.ReconcileNote, current?.ReconciledByName, row?.CompletedAt);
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

    private static string CustomerText(PaymentStatementRecord record, string name)
    {
        var s = record.Statement;
        var lines = record.Lines.Select((l, i) =>
            $"{i + 1}. {l.ServiceName}{(l.AreaCode is null ? "" : $" ({l.AreaCode})")}: {Money(l.Line.Quantity)} {l.Unit} × {Money(l.Line.UnitPrice)} = {Money(l.Line.Amount)} ₫");
        return string.Join('\n', [
            $"Kính gửi {name},", "",
            $"Chúng tôi gửi số liệu thanh toán kỳ {PeriodLabel(s.BillingPeriod)} để Quý khách đối chiếu và xác nhận.", "",
            $"Bảng thanh toán: {s.Code}", $"Khách hàng: {s.CustomerNameSnapshot}", $"Hợp đồng: {record.ContractCode}", $"Kỳ thanh toán: {PeriodLabel(s.BillingPeriod)}", "",
            .. lines, "",
            $"Cộng tiền dịch vụ: {Money(s.Subtotal)} ₫", $"Tiền thuế: {Money(s.TaxAmount)} ₫", $"Tổng tiền thanh toán: {Money(s.TotalAmount)} ₫", "",
            "Vui lòng trả lời email này để xác nhận đồng ý số liệu hoặc nêu nội dung chênh lệch (nếu có).",
        ]);
    }

    /// <summary>HTML body: a summary, the statement lines and totals.</summary>
    private static string CustomerHtml(PaymentStatementRecord record, string name)
    {
        static string H(string? v) => WebUtility.HtmlEncode(v ?? "");
        const string label = "padding:4px 16px 4px 0;color:#475569";
        const string cell = "padding:8px 10px;border-bottom:1px solid #e2e8f0";
        const string head = "padding:8px 10px;border-bottom:1px solid #cbd5e1;color:#475569;font-weight:600";
        var s = record.Statement;
        var rows = string.Concat(record.Lines.Select(l => $"""
            <tr><td style="{cell}">{H(l.ServiceName)}{(l.AreaCode is null ? "" : $"<br><span style=\"color:#64748b;font-size:12px\">{H(l.AreaCode)}</span>")}</td>
            <td style="{cell};text-align:right;white-space:nowrap">{Money(l.Line.Quantity)} {H(l.Unit)}</td>
            <td style="{cell};text-align:right;white-space:nowrap">{Money(l.Line.UnitPrice)}</td>
            <td style="{cell};text-align:right;white-space:nowrap">{Money(l.Line.Amount)}</td></tr>
            """));
        return $$"""
            <div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#0f172a;max-width:640px">
              <p>Kính gửi {{H(name)}},</p>
              <p>Chúng tôi gửi số liệu thanh toán kỳ {{PeriodLabel(s.BillingPeriod)}} để Quý khách đối chiếu và xác nhận.</p>
              <table style="border-collapse:collapse;margin:16px 0;font-size:13px">
                <tr><td style="{{label}}">Bảng thanh toán</td><td><b>{{H(s.Code)}}</b></td></tr>
                <tr><td style="{{label}}">Khách hàng</td><td>{{H(s.CustomerNameSnapshot)}}</td></tr>
                <tr><td style="{{label}}">Hợp đồng</td><td>{{H(record.ContractCode)}}</td></tr>
                <tr><td style="{{label}}">Kỳ thanh toán</td><td>{{PeriodLabel(s.BillingPeriod)}}</td></tr>
              </table>
              <table style="border-collapse:collapse;width:100%;font-size:13px">
                <tr><th style="{{head}};text-align:left">Dịch vụ</th><th style="{{head}};text-align:right">Sản lượng</th>
                <th style="{{head}};text-align:right">Đơn giá (₫)</th><th style="{{head}};text-align:right">Thành tiền (₫)</th></tr>
                {{rows}}
              </table>
              <table style="border-collapse:collapse;margin:12px 0 16px auto;font-size:13px">
                <tr><td style="{{label}}">Cộng tiền dịch vụ</td><td style="text-align:right">{{Money(s.Subtotal)}} ₫</td></tr>
                <tr><td style="{{label}}">Tiền thuế</td><td style="text-align:right">{{Money(s.TaxAmount)}} ₫</td></tr>
                <tr><td style="padding:8px 16px 4px 0;font-weight:600">Tổng tiền thanh toán</td>
                <td style="padding-top:8px;text-align:right;font-size:15px"><b>{{Money(s.TotalAmount)}} ₫</b></td></tr>
              </table>
              <p>Vui lòng trả lời email này để xác nhận đồng ý số liệu hoặc nêu nội dung chênh lệch (nếu có).</p>
            </div>
            """;
    }
}
