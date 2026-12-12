using System.Globalization;
using System.Net;
using QTKD.Api.Controllers.Pricing;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

internal static class PaymentResponsePage
{
    public static string Unavailable() => PriceResponsePage.Shell("Liên kết không khả dụng",
        "<h1>Liên kết không còn khả dụng</h1><p>Liên kết đã hết hạn hoặc số liệu thanh toán đã được thay đổi. Vui lòng liên hệ nhân viên kế toán phụ trách.</p>");

    public static string Render(PublicPaymentView view)
    {
        static string E(string? v) => WebUtility.HtmlEncode(v ?? "");
        var vi = CultureInfo.GetCultureInfo("vi-VN");
        static string Money(decimal v, CultureInfo c) => v.ToString("#,##0.####", c);
        var rows = string.Concat(view.Lines.Select(l =>
            $"<tr><td>{E(l.ServiceName)}</td><td>{E(l.AreaCode ?? "—")}</td><td>{Money(l.Quantity, vi)} {E(l.Unit)}</td><td>{Money(l.UnitPrice, vi)} ₫</td><td>{Money(l.Amount, vi)} ₫</td></tr>"));
        var period = $"{view.BillingPeriod[5..]}/{view.BillingPeriod[..4]}";
        var answer = view.Result != null
            ? $"<h2>Đã ghi nhận: {(view.Result == "Agreed" ? "Đồng ý" : "Không đồng ý")}</h2>{(view.Reason == null ? "" : $"<p>Lý do: {E(view.Reason)}</p>")}"
            : PriceResponsePage.Answer("X-QTKD-Payment", "Xác nhận đồng ý số liệu thanh toán này?");
        return PriceResponsePage.Shell($"Số liệu thanh toán {E(view.Code)}", $"""
            <h1>Số liệu thanh toán {E(view.Code)}</h1>
            <p>{E(view.CustomerName)} · Hợp đồng {E(view.ContractCode)} · Kỳ thanh toán {period}</p>
            <div class="wrap"><table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Sản lượng</th><th>Đơn giá</th><th>Thành tiền</th></tr></thead><tbody>{rows}</tbody>
            <tfoot><tr><td colspan="4">Cộng tiền dịch vụ</td><td>{Money(view.Subtotal, vi)} ₫</td></tr>
            <tr><td colspan="4">Tiền thuế</td><td>{Money(view.TaxAmount, vi)} ₫</td></tr>
            <tr><th colspan="4">Tổng tiền thanh toán</th><th>{Money(view.TotalAmount, vi)} ₫</th></tr></tfoot></table></div>
            {answer}
            """);
    }
}
