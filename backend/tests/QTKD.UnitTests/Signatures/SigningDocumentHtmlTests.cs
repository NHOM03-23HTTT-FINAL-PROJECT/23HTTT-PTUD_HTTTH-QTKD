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

    [Fact]
    public void Price_lists_signed_with_the_document_are_rendered_with_their_lines()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"ContractCode":"HD-2026-001"},
         "priceLists":[{"Code":"BG-000001","VersionNo":2,"EffectiveFrom":"2026-01-01","EffectiveTo":"2026-12-31",
           "Lines":[{"Service":"Lau kính","Area":null,"Unit":"m2","UnitPrice":1250000,"TaxRate":8}]}]}
        """);
        Assert.Contains(System.Net.WebUtility.HtmlEncode("Bảng giá áp dụng"), html);
        Assert.Contains("BG-000001", html);
        Assert.Contains("01/01/2026", html);
        Assert.Contains("1.250.000", html);
        Assert.Contains("8%", html);
        Assert.DoesNotContain("<th>Khu vực</th>", html);
        Assert.DoesNotContain(System.Net.WebUtility.HtmlEncode("Toàn hợp đồng"), html);
    }

    [Fact]
    public void Older_price_lists_keep_the_area_of_their_lines()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"ContractCode":"HD-2026-001"},
         "priceLists":[{"Code":"BG-000001","VersionNo":1,"Lines":[{"Service":"S","Area":"Kho A","Unit":"m2","UnitPrice":1,"TaxRate":8}]}]}
        """);
        Assert.Contains("<th>Khu vực</th>", html);
        Assert.Contains("Kho A", html);
    }

    [Fact]
    public void Exit_documents_do_not_show_price_lists()
    {
        var html = SigningDocumentHtml.RenderSnapshot("""
        {"document":{"Content":"Kết thúc"},"exit":"TerminationRecord","priceLists":[{"Code":"BG-000001","Lines":[]}]}
        """);
        Assert.DoesNotContain("BG-000001", html);
    }
}
