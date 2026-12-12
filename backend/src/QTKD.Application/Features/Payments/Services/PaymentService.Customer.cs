using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

/// <summary>Sending the statement figures to the customer (email link or handed over in person) and recording the customer's answer.</summary>
public sealed partial class PaymentService
{
    public const string FiguresPurpose = "PaymentFigures";
    private const string LinkRoute = "api/v1/payment-responses/public";
    private static readonly string[] DocumentTypes = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".eml", ".msg"];

    private IContractFileStorage Storage => files ?? throw new BusinessException("STORAGE_NOT_CONFIGURED", 503);

    /// <summary>A send or answer counts only for the figures confirmed since the prices were last confirmed.</summary>
    private static bool IsCurrent(DateTime at, Reconciliation? row) => row?.PriceConfirmedAt is { } confirmed && at >= confirmed;

    private static long? ContentStamp(Reconciliation? row) =>
        row?.PriceConfirmedAt is { } at ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : null;

    private static string? JsonField(string? json, string name)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.TryGetProperty(name, out var v) ? v.ToString() : null; }
        catch (JsonException) { return null; }
    }

    // ---- send ---------------------------------------------------------------------------------------------------------

    public async Task<PaymentReconcileView> SendToCustomer(Actor actor, string code, PaymentSendToCustomer request, CancellationToken ct, Guid? handoverId = null)
    {
        var channel = string.IsNullOrWhiteSpace(request.Channel) ? "Email" : request.Channel.Trim();
        var name = (request.Name ?? "").Trim();
        if (name.Length is 0 or > 200)
            throw new BusinessException("VALIDATION", 400, new { field = "name", message = "Vui lòng nhập người nhận (tối đa 200 ký tự)." });
        var email = (request.Email ?? "").Trim();
        DateOnly handover = default;
        switch (channel)
        {
            case "Email":
                if (!IsEmail(email))
                    throw new BusinessException("VALIDATION", 400, new { field = "email", message = "Email người nhận không hợp lệ." });
                break;
            case "ExportFile":
                email = "";
                if ((request.Format ?? "").Trim().ToLowerInvariant() != "docx")
                    throw new BusinessException("VALIDATION", 400, new { field = "format", message = "Chọn định dạng file." });
                if (!DateOnly.TryParseExact(request.HandoverDate, "yyyy-MM-dd", out handover))
                    throw new BusinessException("VALIDATION", 400, new { field = "handoverDate", message = "Nhập ngày trao theo định dạng yyyy-MM-dd." });
                if (handover > ContractCalendar.Today(clock))
                    throw new BusinessException("VALIDATION", 400, new { field = "handoverDate", message = "Ngày trao không được sau hôm nay." });
                if (handoverId is null || request.ContentStamp is null) throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
                break;
            default:
                throw new BusinessException("VALIDATION", 400, new { field = "channel", message = "Chọn hình thức gửi: Gửi qua email hoặc Trao trực tiếp." });
        }
        var handoverText = channel == "ExportFile" ? handover.ToString("yyyy-MM-dd") : null;
        return await ReconcileAsync(actor, code, async (record, _, row) =>
        {
            var s = record.Statement;
            var activity = await repository.CustomerActivityAsync(s.StatementId, ct);
            // A lost acknowledgement of a handover can be replayed without a second log row.
            if (channel == "ExportFile" && activity.Sends.FirstOrDefault(x => x.Id == handoverId) is { } prior)
            {
                if (prior.Channel != "ExportFile" || prior.Recipient != name || JsonField(prior.Payload, "handoverDate") != handoverText)
                    throw new BusinessException("IDEMPOTENCY_KEY_REUSED", 409);
                return null;
            }
            if (row.PriceConfirmedAt is null)
                throw new BusinessException("PRICE_NOT_CONFIRMED", 409, new { message = "Cần xác nhận đơn giá khớp trước khi gửi số liệu cho khách hàng." });
            RequireCustomerOpen(row);
            if (channel == "ExportFile" && request.ContentStamp != ContentStamp(row))
                throw new BusinessException("PAYMENT_CHANGED", 409, new { message = "Số liệu đã thay đổi sau khi tải file. Hãy tải lại file trước khi xác nhận đã trao." });

            var now = Now;
            var sendId = handoverId ?? Guid.NewGuid();
            var fileName = $"{s.Code}_{s.BillingPeriod}.docx";
            var link = channel == "Email" ? ResponseLinks.Create(links, LinkRoute, sendId, now) : null;
            var subject = $"Số liệu thanh toán {s.Code} · kỳ {PeriodLabel(s.BillingPeriod)}";
            if (channel == "Email")
            {
                try
                {
                    await Mailer.Send(email, subject, CustomerText(record, name, link), CustomerHtml(record, name, link), fileName, BuildFigures(record), ct);
                }
                catch (BusinessException) { throw; }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch
                {
                    throw new BusinessException("MAIL_FAILED", 502, new { message = "Không gửi được email cho khách hàng. Vui lòng thử lại." });
                }
            }
            repository.AddCustomerSend(new MailOutbox
            {
                Id = sendId, RecordType = DocumentRecordType.PaymentStatement, PaymentStatementId = s.StatementId, Purpose = FiguresPurpose, Channel = channel,
                Party = "customer", Recipient = channel == "Email" ? email : name, Subject = channel == "Email" ? subject : null, Body = "",
                Payload = JsonSerializer.Serialize(new
                {
                    fileName, contactName = name, total = s.TotalAmount, handoverDate = handoverText, tokenHash = link?.TokenHash, expiresAt = link?.ExpiresAt
                }),
                ContentVersion = s.Version, State = "Sent", Attempts = channel == "Email" ? 1 : 0, NextAttemptAt = now, SentAt = now, CreatedBy = actor.Id, CreatedAt = now,
            });
            row.SentToCustomerAt = now;
            row.CustomerContactName = name;
            row.CustomerEmail = channel == "Email" ? email : null;
            return "PAYMENT_SEND_CUSTOMER";
        }, ct);
    }

    private byte[] BuildFigures(PaymentStatementRecord record) =>
        PaymentFiguresDocx.Build(record, TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).ToString("dd/MM/yyyy HH:mm"));

    private IPriceMailSender Mailer => mail ?? throw new BusinessException("MAIL_NOT_CONFIGURED", 503);

    /// <summary>The figures file to hand over, with the stamp that ties the handover record to exactly these figures.</summary>
    public async Task<(byte[] Content, string Name, long Stamp)> Export(Actor actor, string code, CancellationToken ct)
    {
        var (record, source) = await LoadStatement(code, false, ct);
        var s = record.Statement;
        RequireCreator(actor, s);
        var current = await repository.ReconciliationAsync(s.StatementId, false, ct);
        var change = SourceChange(record, source);
        if (ReconcileBlocker(s, change, VolumeResult(current, s, change)) is { } blocker)
            throw new BusinessException("PAYMENT_NOT_RECONCILABLE", 409, new { message = blocker });
        var stamp = ContentStamp(current?.Row)
            ?? throw new BusinessException("PRICE_NOT_CONFIRMED", 409, new { message = "Cần xác nhận đơn giá khớp trước khi gửi số liệu cho khách hàng." });
        return (BuildFigures(record), $"{s.Code}_{s.BillingPeriod}.docx", stamp);
    }

    // ---- record the answer --------------------------------------------------------------------------------------------

    public async Task<PaymentReconcileView> RecordCustomerResponse(Actor actor, string code, PaymentCustomerResponse request, Stream? content,
        string? filename, long length, CancellationToken ct)
    {
        if (!Enum.TryParse<CustomerResult>(request.Result, out var result) || !Enum.IsDefined(result))
            throw new BusinessException("VALIDATION", 400, new { field = "result", message = "Chọn khách hàng đồng ý hoặc chưa đồng ý số liệu." });
        if (!DateOnly.TryParseExact(request.ResponseDate, "yyyy-MM-dd", out var date))
            throw new BusinessException("VALIDATION", 400, new { field = "responseDate", message = "Nhập ngày phản hồi theo định dạng yyyy-MM-dd." });
        if (date > ContractCalendar.Today(clock))
            throw new BusinessException("VALIDATION", 400, new { field = "responseDate", message = "Ngày phản hồi không được sau hôm nay." });
        var feedback = request.Feedback?.Trim();
        if (string.IsNullOrEmpty(feedback)) feedback = null;
        if (result == CustomerResult.Disagreed && feedback is null)
            throw new BusinessException("VALIDATION", 400, new { field = "feedback", message = "Vui lòng nhập nội dung chênh lệch khách hàng phản hồi." });
        if (feedback?.Length > 2000)
            throw new BusinessException("VALIDATION", 400, new { field = "feedback", message = "Nội dung phản hồi tối đa 2000 ký tự." });
        if (content is null || string.IsNullOrWhiteSpace(filename) || length <= 0)
            throw new BusinessException("DOCUMENT_REQUIRED", 400, new { field = "document", message = "Vui lòng đính kèm tài liệu xác nhận (email hoặc văn bản có chữ ký)." });
        if (!DocumentTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()))
            throw new BusinessException("VALIDATION", 400, new { field = "document", message = $"Chỉ nhận tệp {string.Join(", ", DocumentTypes)}." });
        if (length > 20 * 1024 * 1024)
            throw new BusinessException("VALIDATION", 400, new { field = "document", message = "Tệp tối đa 20 MB." });

        var name = Path.GetFileName(filename.Trim());
        var staged = await Storage.StageAsync(content, name, length, ct);
        var keep = false;
        try
        {
            await Step(actor, actor.Id, code, async (record, _, row) =>
            {
                if (row.SentToCustomerAt is null)
                    throw new BusinessException("NOT_SENT_TO_CUSTOMER", 409, new { message = "Chưa gửi số liệu cho khách hàng." });
                RequireCustomerOpen(row);
                var activity = await repository.CustomerActivityAsync(record.Statement.StatementId, ct);
                var send = activity.Sends.LastOrDefault(x => IsCurrent(x.At, row))
                    ?? throw new BusinessException("NOT_SENT_TO_CUSTOMER", 409, new { message = "Chưa gửi số liệu cho khách hàng." });
                AddAnswer(record, row, send.Id, result, feedback, date, name, staged, ContentTypeOf(name), actor.Id);
                return "PAYMENT_CUSTOMER_RESPONSE";
            }, ct);
            keep = true;
        }
        finally { if (!keep) Storage.Discard(staged); }
        return await GetReconciliation(actor, code, ct);
    }

    private void AddAnswer(PaymentStatementRecord record, Reconciliation row, Guid sendId, CustomerResult result, string? feedback, DateOnly date,
        string documentName, StagedContractFile staged, string contentType, Guid by)
    {
        var now = Now;
        repository.AddCustomerResponse(new CustomerResponse
        {
            CustomerResponseId = Guid.NewGuid(), StatementId = record.Statement.StatementId, MailOutboxId = sendId, Result = result,
            DocumentName = documentName, DocumentPath = staged.StorageKey, DocumentContentType = contentType, DocumentSize = staged.Size,
            Snapshot = Snapshot(record, date, feedback), RecordedBy = by, RecordedAt = now,
        });
        row.CustomerResult = result;
        row.CustomerFeedback = feedback;
        row.CustomerResultBy = by;
        row.CustomerResultAt = now;
    }

    private static string Snapshot(PaymentStatementRecord record, DateOnly date, string? note)
    {
        var s = record.Statement;
        return JsonSerializer.Serialize(new
        {
            responseDate = date.ToString("yyyy-MM-dd"), note,
            content = new
            {
                s.Code, s.BillingPeriod, s.Subtotal, s.TaxAmount, s.TotalAmount,
                lines = record.Lines.Select(l => new { l.ServiceName, area = l.AreaCode, l.Unit, l.Line.Quantity, l.Line.UnitPrice, l.Line.Amount }),
            },
        });
    }

    private static string ContentTypeOf(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".eml" => "message/rfc822",
        ".doc" => "application/msword", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => "application/octet-stream",
    };

    public async Task<(string Name, Stream Content)> CustomerDocument(Actor actor, string code, Guid responseId, CancellationToken ct)
    {
        var (record, _) = await LoadStatement(code, false, ct);
        RequireCreator(actor, record.Statement);
        var r = (await repository.CustomerActivityAsync(record.Statement.StatementId, ct)).Responses.SingleOrDefault(x => x.Id == responseId)
            ?? throw new BusinessException("NOT_FOUND", 404);
        return (r.DocumentName, Storage.Open(new FileMetadata(r.Id, r.DocumentName, r.DocumentSize, r.DocumentContentType, r.DocumentPath)));
    }

    // ---- history shown on the reconciliation screen -------------------------------------------------------------------

    private static IReadOnlyList<PaymentCustomerHistory> CustomerHistory(PaymentCustomerActivity activity, Reconciliation? row)
    {
        var sends = activity.Sends.ToList();
        int Round(Guid? id) => id is null ? 0 : sends.FindIndex(x => x.Id == id) + 1;
        var rows = sends.Select((x, i) => (x.At, Row: new PaymentCustomerHistory(x.Id, i + 1, "Send", x.Channel, x.At, x.By, x.Recipient,
                x.Channel == "ExportFile"
                    ? $"Trao trực tiếp cho {x.Recipient} ngày {JsonField(x.Payload, "handoverDate")}"
                    : $"Đến {x.Recipient}", !IsCurrent(x.At, row), null)))
            .Concat(activity.Responses.Select(r => (At: r.At, Row: new PaymentCustomerHistory(r.Id, Round(r.SendId), r.Result.ToString(), null, r.At,
                r.DocumentContentType == "text/plain" ? "Khách hàng (qua liên kết)" : r.By, null, JsonField(r.Snapshot, "note"), !IsCurrent(r.At, row), r.DocumentName))));
        return rows.OrderBy(x => x.At).Select(x => x.Row).ToList();
    }

    // ---- the customer's own link --------------------------------------------------------------------------------------

    public async Task<PublicPaymentView> PublicView(string token, CancellationToken ct) => (await ResolveLink(token, ct)).View;

    public async Task<PublicPaymentView> PublicRespond(string token, PublicPaymentAnswer answer, CancellationToken ct)
    {
        var (view, sendId, link, record) = await ResolveLink(token, ct);
        if (view.Result != null) return view;
        var reason = (answer.Reason ?? "").Trim();
        var errors = new Dictionary<string, string>();
        if (!Enum.TryParse<CustomerResult>(answer.Result, out var result) || !Enum.IsDefined(result)) errors["result"] = "Chọn Đồng ý hoặc Không đồng ý.";
        if (reason.Length > 2000) errors["reason"] = "Lý do tối đa 2000 ký tự.";
        else if (reason.Length == 0 && result == CustomerResult.Disagreed) errors["reason"] = "Nhập lý do không đồng ý.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var now = Now;
        var s = record.Statement;
        var receipt = Encoding.UTF8.GetBytes(
            $"Biên nhận phản hồi số liệu thanh toán {s.Code} (kỳ {PeriodLabel(s.BillingPeriod)})\n" +
            $"Khách hàng: {s.CustomerNameSnapshot}\nNgười nhận liên kết: {view.Recipient}\n" +
            $"Kết quả: {(result == CustomerResult.Agreed ? "Đồng ý" : "Không đồng ý")}\n" +
            $"Lý do: {(reason.Length == 0 ? "—" : reason)}\nThời điểm (UTC): {now:yyyy-MM-dd HH:mm:ss}\n");
        var name = $"bien-nhan-{s.Code}_{s.BillingPeriod}.txt";
        var staged = await Storage.StageAsync(new MemoryStream(receipt), name, receipt.Length, ct);
        var keep = false;
        try
        {
            try
            {
                await Step(null, link.SenderId, link.Code, async (locked, _, row) =>
                {
                    var activity = await repository.CustomerActivityAsync(locked.Statement.StatementId, ct);
                    var send = activity.Sends.SingleOrDefault(x => x.Id == sendId);
                    if (send is null || !IsCurrent(send.At, row) || activity.Sends[^1].Id != sendId || activity.Responses.Any(x => x.SendId == sendId))
                        throw new BusinessException("LINK_CLOSED", 410);
                    AddAnswer(locked, row, sendId, result, reason.Length == 0 ? null : reason, ContractCalendar.Today(clock), name, staged, "text/plain", link.SenderId);
                    repository.Notify(link.SenderId, locked.Statement.StatementId, result == CustomerResult.Agreed
                        ? $"Khách hàng đã đồng ý số liệu thanh toán {s.Code}."
                        : $"Khách hàng không đồng ý số liệu thanh toán {s.Code}. Lý do: {reason}", now);
                    return "PAYMENT_CUSTOMER_RESPONSE";
                }, ct);
            }
            catch (BusinessException e) when (e.Code == "PAYMENT_NOT_RECONCILABLE") { throw new BusinessException("LINK_CLOSED", 410); }
            keep = true;
        }
        finally { if (!keep) Storage.Discard(staged); }
        return view with { Result = result.ToString(), Reason = reason.Length == 0 ? null : reason };
    }

    /// <summary>An answered link keeps showing the answer; an unanswered one dies with an edit, a new reconciliation round, a resend or expiry.</summary>
    private async Task<(PublicPaymentView View, Guid SendId, PaymentCustomerLink Link, PaymentStatementRecord Record)> ResolveLink(string token, CancellationToken ct)
    {
        var missing = new BusinessException("NOT_FOUND", 404);
        if (!ResponseLinks.TryParse(token, out var sendId)) throw missing;
        var link = await repository.CustomerLinkAsync(sendId, ct) ?? throw missing;
        var record = await repository.FindAsync(link.Code, false, ct) ?? throw missing;
        var s = record.Statement;
        var activity = await repository.CustomerActivityAsync(s.StatementId, ct);
        var send = activity.Sends.SingleOrDefault(x => x.Id == sendId) ?? throw missing;
        if (!ResponseLinks.Matches(token, JsonField(send.Payload, "tokenHash"))) throw missing;

        var response = activity.Responses.LastOrDefault(x => x.SendId == sendId);
        var expires = DateTime.Parse(JsonField(send.Payload, "expiresAt")!, null, DateTimeStyles.AdjustToUniversal);
        var row = (await repository.ReconciliationAsync(s.StatementId, false, ct))?.Row;
        if (response is null && (s.Status != PaymentStatus.Calculated || !IsCurrent(send.At, row) || activity.Sends[^1].Id != sendId || expires < Now))
            throw new BusinessException("LINK_CLOSED", 410);
        var lines = record.Lines.Select(l => new PublicPaymentLine(l.ServiceName, l.AreaCode, l.Unit, l.Line.Quantity, l.Line.UnitPrice, l.Line.Amount)).ToList();
        var view = new PublicPaymentView(s.Code, s.CustomerNameSnapshot, record.ContractCode, s.BillingPeriod, lines, s.Subtotal, s.TaxAmount, s.TotalAmount,
            send.Recipient, expires, response?.Result.ToString(), response is null ? null : JsonField(response.Snapshot, "note"));
        return (view, sendId, link, record);
    }

    // ---- email --------------------------------------------------------------------------------------------------------

    private static string CustomerText(PaymentStatementRecord record, string name, ResponseLink? link)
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
            link is null
                ? "Vui lòng trả lời email này để xác nhận đồng ý số liệu hoặc nêu nội dung chênh lệch (nếu có)."
                : $"Xem và trả lời Đồng ý hoặc Không đồng ý tại: {link.Url}\nLiên kết riêng, vui lòng không chia sẻ.",
        ]);
    }

    /// <summary>HTML body: a summary, the statement lines and totals, and the private answer link.</summary>
    private static string CustomerHtml(PaymentStatementRecord record, string name, ResponseLink? link)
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
        var answer = link is null
            ? "<p>Vui lòng trả lời email này để xác nhận đồng ý số liệu hoặc nêu nội dung chênh lệch (nếu có).</p>"
            : $"""
              <p>Vui lòng mở liên kết riêng dưới đây để xem số liệu và trả lời Đồng ý hoặc Không đồng ý.</p>
              <p><a href="{H(link.Url)}" style="background:#1d4ed8;color:#fff;padding:10px 20px;border-radius:6px;text-decoration:none;font-weight:600">Xem và trả lời số liệu thanh toán</a></p>
              <p style="color:#475569">Không chia sẻ liên kết này.</p>
              """;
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
              {{answer}}
            </div>
            """;
    }
}
