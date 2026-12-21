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
        const string Dong = "\u00A0₫";
        var rows = string.Concat(view.Lines.Select(l =>
            $"<tr><td>{E(l.ServiceName)}</td><td>{E(l.AreaCode ?? "—")}</td><td>{E(l.Unit)}</td><td class=\"n\">{Number(l.Quantity)}</td><td class=\"n\">{Number(l.UnitPrice, Dong)}</td><td class=\"n\">{Number(l.Amount, Dong)}</td><td class=\"n\">{Number(l.TaxRate, "%")}</td><td class=\"n\">{Number(l.TaxAmount, Dong)}</td></tr>"));
        var period = $"{view.BillingPeriod[5..]}/{view.BillingPeriod[..4]}";
        var answer = view.Result != null
            ? $"<h2>Đã ghi nhận: {(view.Result == "Agreed" ? "Đồng ý" : "Không đồng ý")}</h2>{(view.Reason == null ? "" : $"<p>Lý do: {E(view.Reason)}</p>")}"
            : PriceResponsePage.Answer("X-QTKD-Payment", "Xác nhận đồng ý số liệu thanh toán này?");
        return PriceResponsePage.Shell($"Số liệu thanh toán {E(view.Code)}", $"""
            <h1>Số liệu thanh toán {E(view.Code)}</h1>
            <dl class="info">
            <div><dt>Khách hàng</dt><dd>{E(view.CustomerName)}</dd></div>
            <div><dt>Hợp đồng</dt><dd>{E(view.ContractCode)}</dd></div>
            <div><dt>Kỳ thanh toán</dt><dd>{period}</dd></div>
            <div><dt>Mã số thuế</dt><dd>{E(view.TaxCode ?? "—")}</dd></div>
            <div><dt>Đại diện khách hàng</dt><dd>{E(view.Representative ?? "—")}</dd></div>
            <div class="wide"><dt>Địa chỉ</dt><dd>{E(view.Address ?? "—")}</dd></div>
            </dl>
            <div class="wrap"><table><thead><tr><th>Dịch vụ</th><th>Khu vực</th><th>Đơn vị</th><th class="n">Sản lượng tính phí</th>
            <th class="n">Đơn giá</th><th class="n">Thành tiền</th><th class="n">Thuế suất</th><th class="n">Tiền thuế</th></tr></thead><tbody>{rows}</tbody>
            <tfoot><tr><td colspan="7">Cộng tiền dịch vụ</td><td class="n">{Number(view.Subtotal, Dong)}</td></tr>
            <tr><td colspan="7">Thuế GTGT</td><td class="n">{Number(view.TaxAmount, Dong)}</td></tr>
            <tr><th colspan="7">Tổng tiền thanh toán</th><th class="n">{Number(view.TotalAmount, Dong)}</th></tr></tfoot></table></div>
            {answer}
            """);
    }
}
