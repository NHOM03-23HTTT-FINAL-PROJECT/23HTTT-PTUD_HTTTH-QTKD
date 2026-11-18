using QTKD.Application.Features.Areas;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Areas;

public sealed class AreaValidatorTests
{
    [Fact]
    public void Search_normalizes_keyword_and_parent_code_and_falls_back_to_default_paging()
    {
        var query = AreaValidator.Search(new AreaFilterQuery { Keyword = "  KV-Cang ", ParentCode = " KV-A ", PageNumber = 0, PageSize = -1 });

        Assert.Equal(("kv-cang", "kv-a", 1, 20), (query.Keyword, query.ParentCode, query.Page, query.PageSize));
        Assert.Null(query.Types);
    }

    [Theory]
    [InlineData("bai_phu", new[] { "BAI_PHU", "Bãi phụ", "Block" })]
    [InlineData("CANG", new[] { "CANG", "Cảng" })]
    [InlineData(" Kho riêng ", new[] { "Kho riêng" })]
    public void Search_expands_a_type_code_to_every_stored_spelling(string type, string[] expected) =>
        Assert.Equal(expected, AreaValidator.Search(new AreaFilterQuery { AreaType = type }).Types);

    [Fact]
    public void Code_is_upper_cased_and_blank_means_generated()
    {
        Assert.Equal("KV-BEN-01", AreaValidator.Code(" kv-ben-01 "));
        Assert.Null(AreaValidator.Code("  "));
    }

    [Fact]
    public void Code_with_other_characters_is_validation()
    {
        var error = Assert.Throws<BusinessException>(() => AreaValidator.Code("KV 01"));
        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
    }

    [Theory]
    [InlineData(" ", "CANG", 10, 10)]
    [InlineData("Cảng A", "", 10, 10)]
    [InlineData("Cảng A", "CANG", 0, 10)]
    [InlineData("Cảng A", "CANG", 10, -1)]
    public void Technical_fields_are_required_and_positive(string name, string type, decimal areaM2, decimal capacity)
    {
        var error = Assert.Throws<BusinessException>(() => AreaValidator.Technical(name, type, areaM2, capacity));
        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
    }
}
