using System.Net;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentSigningHtmlTests
{
    [Fact]
    public void SignedDocumentShowsApprovedAmountsAndSimulatedSigningEvidence()
    {
        var line = new PaymentLine(Guid.NewGuid(), "Nâng hạ container", "DEMO-B03", "TEU",
            10, 100_000, 1_000_000, 10);
        var document = new PaymentSigningDocument(Guid.NewGuid(), 1, Guid.NewGuid(), "BTT-DEMO", "HD-DEMO",
            "2026-11", "Công ty Demo", "0000000000", "Địa chỉ Demo", "Đại diện hồ sơ", Guid.NewGuid(), 1,
            Guid.NewGuid(), 2, 1_000_000, 100_000, 1_100_000, [line]);
        var session = new SigningSession
        {
            SigningSessionId = Guid.NewGuid(),
            CompanySignedAt = new DateTime(2026, 12, 12, 3, 10, 0, DateTimeKind.Utc),
            CustomerSignerName = "Người ký <khách hàng>",
        };
        var customerSignedAt = new DateTime(2026, 12, 12, 4, 20, 0, DateTimeKind.Utc);

        var unsignedHtml = PaymentSigningHtml.Render(document);
        var signedHtml = PaymentSigningHtml.Render(document, session, "Giám đốc Demo", customerSignedAt);

        Assert.Contains("Kỳ 11/2026", signedHtml);
        Assert.Contains("Phiên bản sản lượng: 2 · Phiên bản bảng giá: 1", signedHtml);
        Assert.Contains("<th>Tiền thuế (₫)</th>", signedHtml);
        Assert.Contains("<td>1.000.000,00</td><td>10</td>", signedHtml);
        Assert.Contains("<td>100.000,00</td>", signedHtml);
        Assert.Contains("Tổng tiền thanh toán: 1.100.000,00 ₫", signedHtml);
        Assert.DoesNotContain("Ký điện tử mô phỏng", unsignedHtml);
        Assert.Contains("Ký điện tử mô phỏng", signedHtml);
        Assert.Contains("Giám đốc Demo · Ký lúc 12/12/2026 10:10", WebUtility.HtmlDecode(signedHtml));
        Assert.Contains("Người ký <khách hàng> · Ký lúc 12/12/2026 11:20", WebUtility.HtmlDecode(signedHtml));
        Assert.DoesNotContain("<khách hàng>", signedHtml);
    }
}
