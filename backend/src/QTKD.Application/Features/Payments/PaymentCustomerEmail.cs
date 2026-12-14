using System.Globalization;
using System.Net;

namespace QTKD.Application.Features.Payments;

internal sealed record PaymentEmailContent(string Text, string Html);

internal static class PaymentCustomerEmail
{
    public static PaymentEmailContent Render(
        string recipient, string introduction, string code, string customer, string contract, string period,
        decimal total, DateTime expiresAt, string url, string button,
        IReadOnlyList<string>? detailLines = null, string detailHtml = "")
    {
        var billingPeriod = DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date.ToString("MM/yyyy", CultureInfo.InvariantCulture) : period;
        var expiry = new DateTimeOffset(DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc))
            .ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + " (giờ Việt Nam)";
        var details = new (string Label, string Value)[]
        {
            ("Bảng thanh toán", code), ("Khách hàng", customer), ("Hợp đồng", contract),
            ("Kỳ thanh toán", billingPeriod), ("Tổng tiền thanh toán", PaymentService.FigureMoney(total) + " ₫"),
            ("Hạn mở liên kết", expiry)
        };
        var text = string.Join('\n', new[] { $"Kính gửi {recipient},", "", introduction, "" }
            .Concat(details.Select(field => $"{field.Label}: {field.Value}"))
            .Concat(detailLines ?? [])
            .Concat(["", button, url, "Vui lòng không chia sẻ liên kết này."]));
        var summary = string.Concat(details.Select(field => $"""
            <tr><td style="padding:4px 12px 4px 0;color:#475569">{Encode(field.Label)}</td>
            <td style="padding:4px 0">{Encode(field.Value)}</td></tr>
            """));
        var html = $$"""
            <div style="max-width:640px;color:#0f172a;font:14px/1.5 Arial,sans-serif">
              <p style="font-weight:700;color:#0f172a">ABC Logistics</p>
              <p>Kính gửi {{Encode(recipient)}},</p>
              <p>{{Encode(introduction)}}</p>
              <table style="border-collapse:collapse;font-size:13px">{{summary}}</table>
              {{detailHtml}}
              <p style="margin-top:20px"><a href="{{Encode(url)}}" style="background:#1d4ed8;color:#fff;padding:10px 20px;border-radius:6px;text-decoration:none;font-weight:600;display:inline-block">{{Encode(button)}}</a></p>
              <p style="font-size:12px;color:#475569;overflow-wrap:anywhere;word-break:break-word">{{Encode(url)}}</p>
              <p style="color:#475569">Vui lòng không chia sẻ liên kết này.</p>
            </div>
            """;
        return new(text, html);
    }

    private static string Encode(string text) => WebUtility.HtmlEncode(text);
}
