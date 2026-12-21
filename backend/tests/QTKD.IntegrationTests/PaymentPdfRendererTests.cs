using System.Text;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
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
    public void Signed_payment_document_renders_with_both_signer_cards()
    {
        const string canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAPAAAABkCAYAAAC4or3HAAADUklEQVR42u3dwXHbMBAFUEHDe47pIf3X4h58dAXJSRPbY0qiSIC7i/cKsAUQH1hAJHW5AAAAAAAAAAAAAAAAAAAAAAAAvf36/eevXoB1LUt4P97fmssFX111AQhw99JZOQ0JAiyokDTAP4X3895XuCHRHtjBFSQJsFNnSBrgR+FVRkPQAAskFNoDr5XOmVfh2+c1WVEqwDPse7+HV4gpEWCHVpA0wK+uQtnK6LXPaBWm1B64cul89CQGpwZ4b+mcYRV+dEcZ//vJRJYowLPue2/t/N7emQfv57bfgizMgQM8y8XZOknNOGjvtVmYk+yB96y+UcvoZ8I7eym9tr34qV8E+bEWZWDv+ZsRQrF13zvjdmJLH60F11nC4AD3HKiRQnxE6Vx5cL7a3nsrsDBfLot97zmT1Mf7W5u1f7aE7952KVoVVm4F7l0mRriAe9tYvZTuVWlYmTsHeNTAPDPERwzOyqX0qLbNvF9eMoc3mlfaWbWUHjkxrZXZM5TYLfOFO/NCHT1JVZr0IlQVs5TYS+9/MMN9zr3Kwox9F2VLMMvh15JtYEccoEcNuOyldNT9fOUwtyrhHXUhRp6sZxpUGQ/jKhx+LT07Quk8Rymd9SS9wuFXyzqwR6/CI9uYaRWu9jVYtsOvVmmw9Qrw2SfrUQdP9dtBM4R5qT7IepdeIwdTpP6d4V7uDIdfrdoFPLpjz5ykok6Qs79xJNLhV6s8uCrcXBGtn70uKFaYW6XwHhniKAM1UmCEN95+eakW3kr73tv/jfA1nfDG3C+XfHJmb4dFnKQi7cWFN87KXPbZ1VdD7OBIeDPtl5eK4e0xW0Yo0UZ/PuEdU2bvqRhb5fBu7ZiMN0+MeFGC8MYtsa9bZ45ZOjLzQwTCm2tVXnut7jOuW/7RLKVz5DaOvoVTeGOHeaqVde3l4RkHbO93bQtvDlddUGPA7i2lhVeAwwfy3hfs2QZs9qetEOBp9r3PhviVVVh4BXi6crNK24RXgNOX0dkHbfaHNRDgMHvJLKW08ApwiaDO9muAwivAJK4khLeeKS9e1l89eGXlvbVTeAWYxKWz8CqhKVJKC68AkzTEwivAFF6dgWD74Vl+uwoAAAAAAAAAAAAAAAAAAAAAAAAAAACC+we8JzHFL4IQPgAAAABJRU5ErkJggg==";
        var line = new PaymentLine(Guid.NewGuid(), "Cập cầu tàu Demo", "DEMO-CB01", "Lượt", 150, 1_000_000, 150_000_000, 8);
        var document = new PaymentSigningDocument(Guid.NewGuid(), 1, Guid.NewGuid(), "BTT-2026-817021", "HD-000132",
            "2026-12", "Công ty TNHH MHV Hà Tiên", "0858493937574", "Khuông Việt 2C, phường Tân Phú, TPHCM", "Phạm Thanh Châu",
            Guid.NewGuid(), 1, Guid.NewGuid(), 1, 150_000_000, 12_000_000, 162_000_000, [line]);
        var session = new SigningSession { SigningSessionId = Guid.NewGuid(), CompanySignedAt = DateTime.UtcNow, CustomerSignerName = "Phạm Thanh Châu" };
        var html = PaymentSigningHtml.Render(document, session, "Hoàng Minh Demo", DateTime.UtcNow, "BG-000168",
            UserRole.BoardMember, canvas, canvas, "Giám đốc");
        var pdf = new PaymentPdfRenderer().Render(html);
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "payment-sample.pdf"), pdf);
    }

    [Fact]
    public void External_signature_image_is_rejected_without_network_access()
    {
        var exception = Assert.Throws<BusinessException>(() => new PaymentPdfRenderer()
            .Render("<html><body><img src=\"http://localhost/private\"></body></html>"));
        Assert.Equal("INVALID_SIGNATURE_CANVAS", exception.Code);
    }
}
