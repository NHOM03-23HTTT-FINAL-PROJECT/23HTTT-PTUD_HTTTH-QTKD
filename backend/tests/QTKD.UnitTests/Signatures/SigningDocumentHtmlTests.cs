using QTKD.Application.Features.Signatures;
using Xunit;

namespace QTKD.UnitTests.Signatures;

public sealed class SigningDocumentHtmlTests
{
    [Fact]
    public void Appendix_uses_structured_fields_instead_of_internal_serialized_draft()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"Content":"INTERNAL-DRAFT-JSON"},"appendix":{"TermsBefore":"Original","TermsAfter":"Amended"}}
        """);
        Assert.DoesNotContain("INTERNAL-DRAFT-JSON", html);
        Assert.Contains("Original", html);
        Assert.Contains("Amended", html);
    }

    [Fact]
    public void Contract_renders_as_formal_document_with_parties_articles_and_signature_blocks()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"ContractCode":"HD-2026-001","Title":"Vệ sinh","StartDate":"2026-01-01","EndDate":"2026-12-31","ContractValue":120000000,
          "CustomerSnapshot":"{\"name\":\"Công ty B\",\"taxCode\":\"0312\"}"},
         "services":[{"ServiceCode":"DV01","ServiceName":"Lau kính","Unit":"m2","AreaNameSnapshot":"Q1"}],
         "signingParties":{"customer":{"name":"Nguyễn B","title":"Giám đốc"},"company":{"name":"Trần A","identity":{"Name":"Công ty A"}}}}
        """);
        Assert.Contains("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM", html);
        Assert.Contains("Số: HD-2026-001", html);
        Assert.Contains("BÊN A", html);
        Assert.Contains(": 0312</p>", html);
        Assert.Contains("Điều 1. Phạm vi dịch vụ", html);
        Assert.Contains("01/01/2026", html);
        Assert.Contains(System.Net.WebUtility.HtmlEncode("Đại diện Bên B"), html);
        Assert.Contains(System.Net.WebUtility.HtmlEncode("Nguyễn B"), html);
    }

    [Fact]
    public void Contract_text_and_signer_values_are_encoded_in_public_page_and_signed_evidence()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"Content":"<script>alert(1)</script>"},"signingParties":{"customer":{"name":"<img src=x>"}}}
        """);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img src=x>", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}
