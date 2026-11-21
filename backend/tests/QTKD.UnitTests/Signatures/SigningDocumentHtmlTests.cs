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
