using System.Globalization;
using System.Net;
using System.Text.Json;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Payments;

public static class PaymentSigningHtml
{
    private static string Text(string? value) => WebUtility.HtmlEncode(value) ?? "";
    private static string LocalTime(DateTime? time) => time is { } utc
        ? new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(7))
            .ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
        : "—";

    private static string CompanyLabel(UserRole? role) => role is { } signerRole
        ? $"Đại diện công ty · {BoardApprovalPolicy.RoleLabel(signerRole)}" : "Đại diện công ty";

    private static string Signature(string? canvas, string party) => string.IsNullOrEmpty(canvas) ? "" :
        $"""<img alt="Chữ ký đại diện {party}" src="{Text(canvas)}" width="240" />""";

    private static string CustomerLabel(string? title) => "Đại diện khách hàng" +
        (string.IsNullOrWhiteSpace(title) ? "" : $" · {title}");

    public static string Render(PaymentSigningDocument document, SigningSession? signing = null,
        string? companySigner = null, DateTime? signedAt = null, string? priceListCode = null, UserRole? companySignerRole = null,
        string? companySignatureCanvas = null, string? customerSignatureCanvas = null, string? customerSignerTitle = null)
    {
        var verification = signing is null ? "" : $"""
            <h2>Ký điện tử mô phỏng</h2>
            <p>Mã phiên: {signing.SigningSessionId:D}</p>
            <p>{Text(CompanyLabel(companySignerRole))}: {Text(companySigner)} · Ký lúc {LocalTime(signing.CompanySignedAt)} (giờ Việt Nam)</p>
            {Signature(companySignatureCanvas, "công ty")}
            <p>{Text(CustomerLabel(customerSignerTitle))}: {Text(signing.CustomerSignerName)} · Ký lúc {LocalTime(signedAt)} (giờ Việt Nam)</p>
            {Signature(customerSignatureCanvas, "khách hàng")}
            """;
        return RenderDocument(document, priceListCode, verification);
    }

    public static string RenderReviewDocument(PaymentSigningPreview preview)
    {
        var companyStatus = preview.CompanySignedAt.HasValue ? $"Đã ký lúc {LocalTime(preview.CompanySignedAt)}" : "Chờ ký";
        return DocumentContent(preview.Document, preview.PriceListCode, $"""
            <p>{Text(CompanyLabel(preview.CompanySignerRole))}: {Text(preview.CompanySigner)} · {companyStatus}</p>
            {Signature(preview.CompanySignatureCanvas, "công ty")}
            <p>{Text(CustomerLabel(preview.CustomerSignerTitle))}: {Text(preview.CustomerSigner)} · Chờ ký</p>
            """);
    }

    public static string RenderApprovalDocument(PaymentDetail payment, PaymentApprovalRoundView round)
    {
        static JsonElement Field(JsonElement input, string key) =>
            input.ValueKind == JsonValueKind.Object && input.TryGetProperty(key, out var value) ? value : default;
        static string StringField(JsonElement input, string key)
        {
            var field = Field(input, key);
            return field.ValueKind == JsonValueKind.String ? field.GetString() ?? "" : "";
        }
        static Guid IdField(JsonElement input, string key) =>
            Guid.TryParse(StringField(input, key), out var id) ? id : Guid.Empty;

        var snapshot = round.Snapshot ?? default;
        var customer = Field(snapshot, "customer");
        var price = Field(snapshot, "priceList");
        var version = Field(price, "versionNo");
        var lines = payment.Lines.Select(line => new PaymentLine(line.LineId, line.ServiceName, line.AreaCode,
            line.Unit, line.Quantity, line.UnitPrice, line.Amount, line.TaxRate)).ToArray();
        var document = new PaymentSigningDocument(round.Id, round.RecordVersion, payment.Id, payment.Code,
            payment.ContractCode, payment.BillingPeriod, payment.CustomerName, payment.Source.TaxCode,
            StringField(customer, "address"), StringField(customer, "representative"), IdField(price, "priceListId"),
            version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var priceVersion) ? priceVersion : 0,
            IdField(Field(snapshot, "volume"), "volumePeriodId"), payment.Source.VolumeRevision,
            payment.Subtotal, payment.TaxAmount, payment.TotalAmount, lines);
        return DocumentContent(document, payment.Source.PriceList, "");
    }

    public static string Message(string title, string message) =>
        Shell(title, $"<h1>{Text(title)}</h1><p>{Text(message)}</p>");

    private static string RenderDocument(PaymentSigningDocument document, string? priceListCode, string details) =>
        Shell($"Bảng thanh toán {document.Code}", DocumentContent(document, priceListCode, details));

    private static string DocumentContent(PaymentSigningDocument document, string? priceListCode, string details)
    {
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        static string Number(decimal? value) => value is { } number ? PaymentService.FigureNumber(number) : "—";
        static string Money(decimal? value) => value is { } amount ? PaymentService.FigureMoney(amount) : "—";
        var period = DateOnly.TryParseExact(document.Period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
            ? month.ToString("MM/yyyy", culture)
            : document.Period;
        var rows = string.Join("", document.Lines.Select(l => $"""
            <tr><td>{Text(l.Service)}</td><td>{Text(l.Area)}</td><td>{Text(l.Unit)}</td>
            <td>{Number(l.Quantity)}</td><td>{Money(l.UnitPrice)}</td>
            <td>{Money(l.Amount)}</td><td>{Number(l.TaxRate)}</td>
            <td>{Money(l.TaxRate is { } rate ? PaymentService.LineTax(l.Amount, rate) : null)}</td></tr>
            """));
        var priceList = string.IsNullOrEmpty(priceListCode) ? "" : $"<p>Bảng giá áp dụng: {Text(priceListCode)}</p>";
        return $"""
            <h1>Bảng thanh toán {Text(document.Code)}</h1>
            <p>Khách hàng: {Text(document.Customer)} · MST {Text(document.TaxCode)}</p>
            <p>Địa chỉ: {Text(document.Address)}</p>
            <p>Đại diện theo hồ sơ khách hàng: {Text(document.Representative)}</p>
            <p>Hợp đồng {Text(document.Contract)} · Kỳ {Text(period)} · Bản trình {document.Version}</p>
            {priceList}
            <p>Phiên bản sản lượng: {document.VolumeRevision} · Phiên bản bảng giá: {document.PriceVersion}</p>
            <div class="table" tabindex="0" role="region" aria-label="Chi tiết bảng thanh toán">
              <table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Đơn vị</th><th>Sản lượng tính phí</th>
              <th>Đơn giá (₫)</th><th>Thành tiền (₫)</th><th>Thuế suất (%)</th><th>Tiền thuế (₫)</th></tr></thead>
              <tbody>{rows}</tbody></table>
            </div>
            <div class="totals">
              <p>Cộng tiền dịch vụ: {Money(document.Subtotal)} ₫</p>
              <p>Thuế GTGT: {Money(document.Tax)} ₫</p>
              <p><strong>Tổng tiền thanh toán: {Money(document.Total)} ₫</strong></p>
            </div>
            {details}
            """;
    }

    private static string Shell(string title, string content) => $$"""
        <!doctype html>
        <html lang="vi">
        <head>
          <meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
          <title>{{Text(title)}}</title>
          <style>
            * { box-sizing: border-box; }
            body { margin: 0; background: #f1f5f9; color: #172033; font: 16px/1.5 system-ui, sans-serif; }
            main { max-width: 1080px; margin: 24px auto; padding: clamp(16px, 4vw, 36px); background: white; }
            h1, h2 { line-height: 1.25; }
            .table { overflow-x: auto; margin-top: 24px; }
            table { width: 100%; min-width: 730px; border-collapse: collapse; }
            th, td { border: 1px solid #cbd5e1; padding: 10px; text-align: left; }
            th { background: #eaf0f8; }
            td:nth-child(n+4), th:nth-child(n+4) { text-align: right; font-variant-numeric: tabular-nums; }
            .totals { text-align: right; }
            section { border-top: 1px solid #cbd5e1; margin-top: 24px; }
            button { padding: 10px 16px; color: white; background: #1e40af; border: 0; border-radius: 6px; font: inherit; cursor: pointer; }
            details, details form { margin-top: 16px; }
            summary { cursor: pointer; }
            textarea { display: block; width: min(100%, 480px); margin: 6px 0 12px; padding: 8px; font: inherit; }
          </style>
        </head>
        <body><main>{{content}}</main></body>
        </html>
        """;
}
