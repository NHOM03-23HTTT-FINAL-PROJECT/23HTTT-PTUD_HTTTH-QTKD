using System.Net;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentSigningHtmlTests
{
    [Theory]
    [InlineData(UserRole.BoardMember, "Phó Giám đốc")]
    [InlineData(UserRole.BoardChair, "Tổng Giám đốc")]
    public void SignedDocumentShowsApprovedAmountsAndSimulatedSigningEvidence(UserRole role, string roleLabel)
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
        var signedHtml = PaymentSigningHtml.Render(document, session, "Giám đốc Demo", customerSignedAt, companySignerRole: role);

        Assert.Contains("Kỳ 11/2026", signedHtml);
        Assert.Contains("Phiên bản sản lượng: 2 · Phiên bản bảng giá: 1", signedHtml);
        Assert.Contains("<th>Tiền thuế (₫)</th>", signedHtml);
        Assert.Contains("<td>1.000.000</td><td>10</td>", signedHtml);
        Assert.Contains("<td>100.000</td>", signedHtml);
        Assert.Contains("Tổng tiền thanh toán: 1.100.000 ₫", signedHtml);
        Assert.DoesNotContain("Ký điện tử mô phỏng", unsignedHtml);
        Assert.Contains("Ký điện tử mô phỏng", signedHtml);
        Assert.Contains(roleLabel, WebUtility.HtmlDecode(signedHtml));
        Assert.Contains("Giám đốc Demo · Ký lúc 12/12/2026 10:10", WebUtility.HtmlDecode(signedHtml));
        Assert.Contains("Người ký <khách hàng> · Ký lúc 12/12/2026 11:20", WebUtility.HtmlDecode(signedHtml));
        Assert.DoesNotContain("<khách hàng>", signedHtml);

        var review = PaymentSigningHtml.RenderReviewDocument(new(document, "Giám đốc Demo", session.CustomerSignerName,
            session.CompanySignedAt, customerSignedAt, "BG-DEMO", role));
        Assert.Contains(roleLabel, WebUtility.HtmlDecode(review));
        Assert.Contains("Bảng giá áp dụng: BG-DEMO", review);
        Assert.Contains("<th>Sản lượng tính phí</th>", review);
        Assert.Contains("<td>100.000</td>", review);
        Assert.Contains("Đã ký lúc 12/12/2026 10:10", review);
        Assert.DoesNotContain("<form", review);
        Assert.DoesNotContain("<khách hàng>", review);
    }

    [Theory]
    [InlineData("legacy", "text/plain", "<!doctype html><html>đã ký</html>", "legacy.html", "text/html; charset=utf-8")]
    [InlineData("BTT-901.pdf", "application/pdf", "\uFEFF \n<!DOCTYPE HTML><html></html>", "BTT-901.html", "text/html; charset=utf-8")]
    [InlineData("BTT-902.html", "text/html", "%PDF-1.7", "BTT-902.pdf", "application/pdf")]
    public void Download_metadata_matches_content_without_changing_the_original(string name, string type, string content, string expectedName, string expectedType)
    {
        var file = new QTKD.Application.Features.Contracts.FileMetadata(Guid.NewGuid(), name, content.Length, type, "storage-key");
        var normalized = PaymentSignedFileMetadata.Normalize(file, System.Text.Encoding.UTF8.GetBytes(content));
        Assert.Equal(expectedName, normalized.Name);
        Assert.Equal(expectedType, normalized.ContentType);
        Assert.Equal(file.StorageKey, normalized.StorageKey);
        Assert.Equal(file.Id, normalized.Id);
        Assert.Equal(name, file.Name);
        Assert.Equal(type, file.ContentType);
    }

    [Fact]
    public void Signing_and_figures_links_keep_the_same_public_origin_and_proxy_prefix()
    {
        var options = new SigningOptions { PublicBaseUrl = " https://qa.example.test:8443/gateway/// " };
        var id = Guid.NewGuid();
        var token = new string('A', 64);
        var signing = PaymentPublicLinks.Invitation(options, id, token);
        var figures = PaymentPublicLinks.Figures(options, id, DateTime.UtcNow);

        const string prefix = "https://qa.example.test:8443/gateway/api/v1/";
        Assert.StartsWith("https://qa.example.test:8443/gateway/ky/bang-thanh-toan/", signing);
        var key = signing.Split('/')[^1];
        Assert.Equal(64, key.Length);
        Assert.Equal((id, token), PaymentPublicLinks.ReadCustomerPath(key));
        Assert.StartsWith(prefix + "payment-responses/public/", figures.Url);
        Assert.True(ResponseLinks.Matches(figures.Url.Split('/')[^1], figures.TokenHash));
        Assert.True(PaymentPublicLinks.MatchesOrigin(options, "https://qa.example.test:8443"));
        Assert.False(PaymentPublicLinks.MatchesOrigin(options, "https://qa.example.test"));
        Assert.False(PaymentPublicLinks.MatchesOrigin(options, "https://other.example.test:8443"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://test.example.invalid?next=/foo")]
    [InlineData("https://test.example.invalid/#fragment")]
    [InlineData("https://person@test.example.invalid")]
    public void Both_payment_links_reject_an_invalid_public_base(string baseUrl)
    {
        var options = new SigningOptions { PublicBaseUrl = baseUrl };
        Assert.Equal("SIGNING_PUBLIC_URL_NOT_CONFIGURED",
            Assert.Throws<BusinessException>(() => PaymentPublicLinks.Figures(options, Guid.NewGuid(), DateTime.UtcNow)).Code);
        Assert.Equal("SIGNING_PUBLIC_URL_NOT_CONFIGURED",
            Assert.Throws<BusinessException>(() => PaymentPublicLinks.Invitation(options, Guid.NewGuid(), new string('A', 64))).Code);
    }
}
