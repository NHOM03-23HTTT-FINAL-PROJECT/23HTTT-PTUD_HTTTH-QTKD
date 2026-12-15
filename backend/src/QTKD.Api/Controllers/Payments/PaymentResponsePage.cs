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
        string Number(decimal? value, string suffix = "") => value is decimal number ? number.ToString("#,##0.######", vi) + suffix : "—";
        var rows = string.Concat(view.Lines.Select(l =>
            $"<tr><td>{E(l.ServiceName)}</td><td>{E(l.AreaCode ?? "—")}</td><td>{E(l.Unit)}</td><td>{Number(l.Quantity)}</td><td>{Number(l.UnitPrice, " ₫")}</td><td>{Number(l.Amount, " ₫")}</td><td>{Number(l.TaxRate, "%")}</td><td>{Number(l.TaxAmount, " ₫")}</td></tr>"));
        var period = $"{view.BillingPeriod[5..]}/{view.BillingPeriod[..4]}";
        var answer = view.Result != null
            ? $"<h2>Đã ghi nhận: {(view.Result == "Agreed" ? "Đồng ý" : "Không đồng ý")}</h2>{(view.Reason == null ? "" : $"<p>Lý do: {E(view.Reason)}</p>")}"
            : PriceResponsePage.Answer("X-QTKD-Payment", "Xác nhận đồng ý số liệu thanh toán này?");
        return PriceResponsePage.Shell($"Số liệu thanh toán {E(view.Code)}", $"""
            <h1>Số liệu thanh toán {E(view.Code)}</h1>
            <p>{E(view.CustomerName)} · Hợp đồng {E(view.ContractCode)} · Kỳ thanh toán {period}</p>
            <p>Mã số thuế: {E(view.TaxCode ?? "—")} · Đại diện khách hàng: {E(view.Representative ?? "—")}</p>
            <p>Địa chỉ: {E(view.Address ?? "—")}</p>
            <div class="wrap"><table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Đơn vị</th><th>Sản lượng tính phí</th>
            <th>Đơn giá</th><th>Thành tiền</th><th>Thuế suất</th><th>Tiền thuế</th></tr></thead><tbody>{rows}</tbody>
            <tfoot><tr><td colspan="7">Cộng tiền dịch vụ</td><td>{Number(view.Subtotal, " ₫")}</td></tr>
            <tr><td colspan="7">Thuế GTGT</td><td>{Number(view.TaxAmount, " ₫")}</td></tr>
            <tr><th colspan="7">Tổng tiền thanh toán</th><th>{Number(view.TotalAmount, " ₫")}</th></tr></tfoot></table></div>
            {answer}
            """);
    }
}
