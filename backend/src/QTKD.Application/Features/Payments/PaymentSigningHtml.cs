using System.Globalization;
using System.Net;
using QTKD.Domain.Entities;

namespace QTKD.Application.Features.Payments;

public static class PaymentSigningHtml
{
    public static string Render(PaymentSigningDocument document, SigningSession? signing = null,
        string? companySigner = null, DateTime? signedAt = null)
    {
        static string Text(string? value) => WebUtility.HtmlEncode(value) ?? "";
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        string Number(decimal? value, string format) => value?.ToString(format, culture) ?? "—";
        string SignedTime(DateTime? time) => time is { } utc
            ? new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(7))
                .ToString("dd/MM/yyyy HH:mm", culture)
            : "—";
        var period = DateOnly.TryParseExact(document.Period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
            ? month.ToString("MM/yyyy", culture)
            : document.Period;
        var rows = string.Join("", document.Lines.Select(l => $"""
            <tr><td>{Text(l.Service)}</td><td>{Text(l.Area)}</td><td>{Text(l.Unit)}</td>
            <td>{Number(l.Quantity, "#,0.######")}</td><td>{Number(l.UnitPrice, "N2")}</td>
            <td>{Number(l.Amount, "N2")}</td><td>{Number(l.TaxRate, "0.##")}</td>
            <td>{Number(l.TaxRate is { } rate ? PaymentService.LineTax(l.Amount, rate) : null, "N2")}</td></tr>
            """));
        var verification = signing is null ? "" : $"""
            <h2>Ký điện tử mô phỏng</h2>
            <p>Mã phiên: {signing.SigningSessionId:D}</p>
            <p>Đại diện công ty: {Text(companySigner)} · Ký lúc {SignedTime(signing.CompanySignedAt)} (giờ Việt Nam)</p>
            <p>Đại diện khách hàng: {Text(signing.CustomerSignerName)} · Ký lúc {SignedTime(signedAt)} (giờ Việt Nam)</p>
            """;
        return $"""
            <!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
            <title>Bảng thanh toán {Text(document.Code)}</title><body>
            <h1>Bảng thanh toán {Text(document.Code)}</h1>
            <p>Hợp đồng {Text(document.Contract)} · Kỳ {Text(period)} · Bản trình {document.Version}</p>
            <p>{Text(document.Customer)} · MST {Text(document.TaxCode)}</p><p>{Text(document.Address)}</p>
            <p>Đại diện theo hồ sơ khách hàng: {Text(document.Representative)}</p>
            <p>Phiên bản sản lượng: {document.VolumeRevision} · Phiên bản bảng giá: {document.PriceVersion}</p>
            <table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Đơn vị</th><th>Sản lượng</th>
            <th>Đơn giá (₫)</th><th>Thành tiền (₫)</th><th>Thuế suất (%)</th><th>Tiền thuế (₫)</th></tr></thead><tbody>{rows}</tbody></table>
            <p>Cộng tiền dịch vụ: {Number(document.Subtotal, "N2")} ₫</p>
            <p>Thuế GTGT: {Number(document.Tax, "N2")} ₫</p>
            <p><strong>Tổng tiền thanh toán: {Number(document.Total, "N2")} ₫</strong></p>
            {verification}
            """;
    }
}
