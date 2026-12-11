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
        static string Amount(decimal? value) => value?.ToString("N2", CultureInfo.GetCultureInfo("vi-VN")) ?? "";
        var rows = string.Join("", document.Lines.Select(l => $"""
            <tr><td>{Text(l.Service)}</td><td>{Text(l.Area)}</td><td>{Text(l.Unit)}</td>
            <td>{Amount(l.Quantity)}</td><td>{Amount(l.UnitPrice)}</td><td>{Amount(l.TaxRate)}</td><td>{Amount(l.Amount)}</td></tr>
            """));
        var verification = signing is null ? "" : $"""
            <h2>Ký điện tử mô phỏng</h2>
            <p>Mã phiên: {signing.SigningSessionId:D}</p>
            <p>Đại diện công ty: {Text(companySigner)} ({signing.CompanySignedAt:O})</p>
            <p>Đại diện khách hàng: {Text(signing.CustomerSignerName)} ({signedAt:O})</p>
            """;
        return $"""
            <!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
            <title>Bảng thanh toán {Text(document.Code)}</title><body>
            <h1>Bảng thanh toán {Text(document.Code)}</h1>
            <p>Hợp đồng {Text(document.Contract)} · Kỳ {Text(document.Period)} · Bản trình {document.Version}</p>
            <p>{Text(document.Customer)} · MST {Text(document.TaxCode)}</p><p>{Text(document.Address)}</p>
            <p>Đại diện: {Text(document.Representative)}</p>
            <table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Đơn vị</th><th>Sản lượng</th>
            <th>Đơn giá</th><th>Thuế suất (%)</th><th>Thành tiền</th></tr></thead><tbody>{rows}</tbody></table>
            <p>Tạm tính: {Amount(document.Subtotal)} · Thuế: {Amount(document.Tax)} · Tổng cộng: {Amount(document.Total)}</p>
            {verification}
            """;
    }
}
