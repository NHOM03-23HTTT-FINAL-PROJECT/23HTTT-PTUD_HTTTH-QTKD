using System.Text;
using QTKD.Application.Common;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Reports;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class SigningPdfRendererTests
{
    private const string Pixel = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    private const string Snapshot = """
    {"document":{"ContractCode":"HD-2026-001","Title":"Dịch vụ vệ sinh công nghiệp","StartDate":"2026-01-01","EndDate":"2026-12-31","ContractValue":120000000,
      "PaymentTerms":"Thanh toán trong 30 ngày.\nThanh toán chuyển khoản.","Content":"Điều khoản khác: ặ ỳ ữ ẫ ợ ế ễ ỷ ố ử ằ.",
      "CustomerSnapshot":"{\"name\":\"Công ty TNHH Minh Ân\",\"taxCode\":\"0312345678\",\"address\":\"Quận 1, TP. Hồ Chí Minh\"}"},
     "services":[{"ServiceCode":"DV01","ServiceName":"Lau kính cao tầng","Unit":"m2","AreaNameSnapshot":"Cảng Cát Lái"}],
     "priceLists":[{"Code":"BG-1","VersionNo":2,"EffectiveFrom":"2026-01-01","EffectiveTo":"2026-12-31",
       "Lines":[{"Service":"Lau kính cao tầng","Unit":"m2","UnitPrice":15000,"TaxRate":8}]}],
     "attachments":[{"FileName":"phu-luc-bang-gia.pdf"}],
     "signingParties":{"customer":{"name":"Nguyễn Văn B","title":"Giám đốc"},"company":{"name":"Trần Thị A","identity":{"Name":"Công ty ABC Logistics"}}}}
    """;

    private static string Evidence()
    {
        static string Sign(string name, bool seal) =>
            $"<div style=\"position:relative\"><img alt=\"Chữ ký {name}\" src=\"{Pixel}\"><br><small>2026-12-21T04:20:11.0000000Z</small>" +
            (seal ? $"<img alt=\"Dấu công ty\" src=\"{CompanySeal.DataUri}\" style=\"position:absolute\">" : "") + "</div>";
        var body = SigningDocumentHtml.Render(Snapshot, Sign("công ty", true), Sign("khách hàng", false));
        return "<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><title>HD-2026-001</title><style>body{margin:0}.doc{max-width:880px}</style>" +
               $"<p class=\"evidence\">Bằng chứng ký mô phỏng trên bảng trắng.</p>{body}</html>";
    }

    [Fact]
    public void Signed_contract_evidence_becomes_a_pdf_with_tables_and_both_signatures()
    {
        var pdf = new SigningPdfRenderer().Render(Evidence());
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
        Assert.True(pdf.Length > 5_000);
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "signing-sample.pdf"), pdf);
    }

    [Fact]
    public void Plain_legacy_html_is_still_exported()
    {
        var pdf = new SigningPdfRenderer().Render("<!doctype html><meta charset='utf-8'><h1>Tệp thử</h1><p>Dữ liệu giả lập.</p>");
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
    }

    [Fact]
    public void Html_without_document_blocks_is_rejected()
    {
        var error = Assert.Throws<BusinessException>(() => new SigningPdfRenderer().Render("<html><title>x</title></html>"));
        Assert.Equal("SIGNED_FILE_FORMAT_UNSUPPORTED", error.Code);
    }

    [Fact]
    public void A_signature_that_is_not_an_embedded_image_is_rejected()
    {
        var html = Evidence().Replace(Pixel, "https://example.test/x.png");
        Assert.Equal("INVALID_SIGNATURE_CANVAS", Assert.Throws<BusinessException>(() => new SigningPdfRenderer().Render(html)).Code);
    }
}
