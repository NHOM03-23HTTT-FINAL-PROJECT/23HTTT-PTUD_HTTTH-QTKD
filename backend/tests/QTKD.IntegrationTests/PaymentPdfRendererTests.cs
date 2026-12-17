using System.Text;
using QTKD.Infrastructure.Reports;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PaymentPdfRendererTests
{
    [Fact]
    public void Signed_payment_renders_real_pdf_with_embedded_signature_images_and_long_table()
    {
        const string canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a4u8AAAAASUVORK5CYII=";
        var rows = string.Concat(Enumerable.Range(1, 100).Select(i => $"<tr><td>Dịch vụ {i}</td><td>1.080.000 ₫</td></tr>"));
        var html = $"""
            <!doctype html><html><body><h1>Bảng thanh toán thử</h1>
            <table><thead><tr><th>Dịch vụ</th><th>Tổng tiền</th></tr></thead><tbody>{rows}</tbody></table>
            <p>Đại diện công ty · Tổng Giám đốc: Lý Tâm · Ký lúc 17/12/2026 21:24</p><img src="{canvas}" />
            <p>Đại diện khách hàng · Giám đốc: Lộc · Ký lúc 17/12/2026 21:30</p><img src="{canvas}" />
            </body></html>
            """;
        var pdf = new PaymentPdfRenderer().Render(html);
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
        Assert.Contains("/Subtype /Image", Encoding.Latin1.GetString(pdf));
        Assert.Contains("%%EOF", Encoding.Latin1.GetString(pdf));
    }

    [Fact]
    public void External_signature_image_is_rejected_without_network_access()
    {
        var exception = Assert.Throws<BusinessException>(() => new PaymentPdfRenderer()
            .Render("<html><body><img src=\"http://localhost/private\"></body></html>"));
        Assert.Equal("INVALID_SIGNATURE_CANVAS", exception.Code);
    }
}
