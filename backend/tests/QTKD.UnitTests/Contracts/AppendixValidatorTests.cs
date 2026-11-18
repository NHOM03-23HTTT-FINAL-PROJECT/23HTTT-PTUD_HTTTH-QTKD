using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class AppendixValidatorTests
{
    private static AppendixDraft Extension() => new()
    {
        Title = "Gia hạn", Reason = "Tiếp tục dịch vụ", AdjustmentTypes = ["extension"],
        EffectiveFrom = "2026-11-15", ExtensionBaseEndDate = "2026-12-31", NewContractEndDate = "2027-12-31"
    };
    [Fact]
    public void ExtensionRequiresNoGenericBeforeAfterText() => AppendixValidator.Validate(Extension());
    [Fact]
    public void ExtensionRequiresExplicitReservedBase()
    {
        var draft = Extension(); draft.ExtensionBaseEndDate = null;
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
    }
    [Fact]
    public void MultipleTypesRequireTheirOwnConditionalFields()
    {
        var draft = Extension(); draft.AdjustmentTypes = ["extension", "terms"];
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
        draft.TermsBefore = "Điều khoản cũ"; draft.TermsAfter = "Điều khoản mới";
        AppendixValidator.Validate(draft);
    }
    [Fact]
    public void DuplicateServiceAreaRejectedRegardlessOfOperation()
    {
        var draft = Services();
        draft.ServiceChanges = [new() { ServiceCode = "S1", AreaCode = "A1", Operation = "add" }, new() { ServiceCode = "S1", AreaCode = "A1", Operation = "remove" }];
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
    }
    [Fact]
    public void SameServiceAtDifferentAreasAllowed()
    {
        var draft = Services();
        draft.ServiceChanges = [new() { ServiceCode = "S1", AreaCode = "A1" }, new() { ServiceCode = "S1", AreaCode = "A2" }];
        AppendixValidator.Validate(draft);
    }
    [Fact]
    public void TemporaryRemovalAllowsAnEndDate()
    {
        var draft = Services(); draft.ApplicableUntil = "2026-12-31";
        draft.ServiceChanges = [new() { ServiceCode = "S1", AreaCode = "A1", Operation = "remove" }];
        AppendixValidator.Validate(draft);
    }
    [Theory]
    [InlineData("2026-11-14")]
    [InlineData("15/11/2026")]
    public void InvalidApplicationEndRejected(string end)
    {
        var draft = Extension(); draft.ApplicableUntil = end;
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
    }
    [Fact]
    public void UnselectedAdjustmentPayloadRejected()
    {
        var draft = Extension(); draft.OtherAfter = "Unselected data";
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
    }
    [Fact]
    public void DuplicateTypesRejected()
    {
        var draft = Extension(); draft.AdjustmentTypes = ["extension", "extension"];
        Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft));
    }
    [Theory]
    [InlineData("terms", null)]
    [InlineData("terms", "")]
    [InlineData("terms", " \t\n")]
    [InlineData("other", null)]
    [InlineData("other", "")]
    [InlineData("other", " \t\n")]
    public void BeforeContentIsOptional(string type, string? before) =>
        AppendixValidator.Validate(TextAdjustment(type, before, "Nội dung sau điều chỉnh"));

    [Theory]
    [InlineData("terms", null)]
    [InlineData("terms", "")]
    [InlineData("terms", " \t\n")]
    [InlineData("other", null)]
    [InlineData("other", "")]
    [InlineData("other", " \t\n")]
    public void AfterContentRemainsRequired(string type, string? after)
    {
        var error = Assert.Throws<BusinessException>(() => AppendixValidator.Validate(TextAdjustment(type, null, after)));
        AssertField(error, type == "terms" ? "termsAfter" : "otherAfter");
    }

    [Theory]
    [InlineData("terms")]
    [InlineData("other")]
    public void OversizeBeforeContentRejected(string type)
    {
        var error = Assert.Throws<BusinessException>(() => AppendixValidator.Validate(TextAdjustment(type, new string('a', 100001), "After")));
        AssertField(error, type == "terms" ? "termsBefore" : "otherBefore");
    }

    [Theory]
    [InlineData("terms")]
    [InlineData("other")]
    public void BeforeContentAtMaximumLengthAccepted(string type) =>
        AppendixValidator.Validate(TextAdjustment(type, new string('a', 100000), "After"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n")]
    public void OtherNameRemainsRequired(string? name)
    {
        var draft = TextAdjustment("other", null, "After"); draft.OtherName = name;
        AssertField(Assert.Throws<BusinessException>(() => AppendixValidator.Validate(draft)), "otherName");
    }

    private static AppendixDraft TextAdjustment(string type, string? before, string? after) => new()
    {
        Title = "Điều chỉnh", Reason = "Nội dung mới", AdjustmentTypes = [type], EffectiveFrom = "2026-11-18",
        TermsBefore = type == "terms" ? before : null, TermsAfter = type == "terms" ? after : null,
        OtherName = type == "other" ? "Nội dung khác" : null,
        OtherBefore = type == "other" ? before : null, OtherAfter = type == "other" ? after : null
    };

    private static void AssertField(BusinessException error, string field)
    {
        Assert.Equal("VALIDATION", error.Code);
        Assert.Equal(422, error.Status);
        var details = System.Text.Json.JsonSerializer.SerializeToElement(error.Details);
        Assert.True(details.GetProperty("fieldErrors").TryGetProperty(field, out _));
    }
    private static AppendixDraft Services() => new() { Title = "Thay đổi dịch vụ", Reason = "Phạm vi mới", AdjustmentTypes = ["services"], EffectiveFrom = "2026-11-15" };
}
