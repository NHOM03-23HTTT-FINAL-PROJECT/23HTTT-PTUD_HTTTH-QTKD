using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class ContractEffectivityTests
{
    [Fact]
    public void Expired_unsigned_appendix_never_changes_contract_effects()
    {
        var unsigned = Effect(status: "Expired", previousEnd: "2026-12-31", newEnd: "2027-03-31") with { HasSignature = false };
        Assert.Equal(OriginalEnd, ContractEffectivity.End(OriginalEnd, [unsigned], Day("2026-11-15")));
        Assert.Empty(ContractEffectivity.Applicable([unsigned], Day("2026-11-15"), OriginalEnd));
    }

    [Fact]
    public void Opposite_changes_on_same_day_have_no_arbitrary_document_id_precedence()
    {
        var first = Effect(status: "Draft", changes: [AddStorage]);
        var second = Effect("PL-2", status: "Draft", changes: [RemoveStorage]);
        Assert.Equal("SERVICE_CHANGE_CONFLICT", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckServiceWindows([], [first], second, OriginalEnd)).Code);
    }
    private static DateOnly Day(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd");
    private static readonly DateOnly OriginalEnd = Day("2026-12-31");
    private static readonly ServiceAdjustment AddStorage = new("STORAGE", "PORT-A", "add");
    private static readonly ServiceAdjustment RemoveStorage = new("STORAGE", "PORT-A", "remove");

    private static AppendixEffect Effect(string code = "PL-1", string status = "Signed",
        string from = "2026-11-01", string? until = null, string? previousEnd = null, string? newEnd = null,
        params ServiceAdjustment[] changes) =>
        new(Guid.NewGuid(), code, status, Day(from), until is null ? null : Day(until),
            previousEnd is null ? null : Day(previousEnd), newEnd is null ? null : Day(newEnd), changes);

    [Theory]
    [InlineData("Draft")]
    [InlineData("Submitted")]
    [InlineData("UnderReview")]
    [InlineData("RevisionRequested")]
    [InlineData("Approved")]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public void Unfinished_or_rejected_extension_does_not_change_real_end(string status)
    {
        var draft = Effect(status: status, previousEnd: "2026-12-31", newEnd: "2027-03-31");

        Assert.Equal(OriginalEnd, ContractEffectivity.End(OriginalEnd, [draft], Day("2026-11-15")));
    }

    [Fact]
    public void Future_signed_extension_waits_until_its_effective_date()
    {
        var extension = Effect(from: "2026-12-01", previousEnd: "2026-12-31", newEnd: "2027-03-31");

        Assert.Equal(OriginalEnd, ContractEffectivity.End(OriginalEnd, [extension], Day("2026-11-30")));
        Assert.Equal(Day("2027-03-31"), ContractEffectivity.End(OriginalEnd, [extension], Day("2026-12-01")));
    }

    [Fact]
    public void Consecutive_signed_extensions_lengthen_original_end_without_mutating_input()
    {
        var first = Effect(previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var second = Effect("PL-2", previousEnd: "2027-03-31", newEnd: "2027-06-30");
        var input = new[] { second, first };

        Assert.Equal(Day("2027-06-30"), ContractEffectivity.End(OriginalEnd, input, Day("2026-11-15")));
        Assert.Equal(OriginalEnd, Day("2026-12-31"));
        Assert.Equal(second, input[0]);
        Assert.Equal(first, input[1]);
    }

    [Fact]
    public void An_unsigned_link_in_extension_chain_cannot_make_later_extension_effective()
    {
        var first = Effect(status: "Draft", previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var second = Effect("PL-2", previousEnd: "2027-03-31", newEnd: "2027-06-30");

        Assert.Equal(OriginalEnd, ContractEffectivity.End(OriginalEnd, [first, second], Day("2026-11-15")));
    }

    [Fact]
    public void Expired_extension_remains_part_of_historical_continuous_chain()
    {
        var first = Effect(status: "Expired", until: "2027-03-31", previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var second = Effect("PL-2", previousEnd: "2027-03-31", newEnd: "2027-06-30");

        Assert.Equal(Day("2027-06-30"), ContractEffectivity.End(OriginalEnd, [first, second], Day("2027-05-01")));
    }

    [Fact]
    public void Extension_cannot_end_its_own_application_before_new_contract_end()
    {
        var invalid = Effect(until: "2027-02-28", previousEnd: "2026-12-31", newEnd: "2027-03-31");

        var error = Assert.Throws<BusinessException>(() => ContractEffectivity.CheckExtension(OriginalEnd, [], invalid));

        Assert.Equal("INVALID_EXTENSION", error.Code);
        Assert.Equal(OriginalEnd, ContractEffectivity.End(OriginalEnd, [invalid], Day("2026-11-15")));
    }

    [Fact]
    public void Draft_extension_reserves_its_extra_period_and_blocks_overlap()
    {
        var draft = Effect(status: "Draft", previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var overlap = Effect("PL-2", previousEnd: "2026-12-31", newEnd: "2027-06-30");

        var error = Assert.Throws<BusinessException>(() => ContractEffectivity.CheckExtension(OriginalEnd, [draft], overlap));

        Assert.Equal("EXTENSION_OVERLAP", error.Code);
    }

    [Fact]
    public void Adjacent_extra_periods_are_allowed_even_if_appendix_application_dates_overlap()
    {
        var draft = Effect(status: "Draft", previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var next = Effect("PL-2", from: "2026-11-15", previousEnd: "2027-03-31", newEnd: "2027-06-30");

        ContractEffectivity.CheckExtension(OriginalEnd, [draft], next);
    }

    [Theory]
    [InlineData("Cancelled")]
    [InlineData("Rejected")]
    public void Cancelled_and_rejected_drafts_release_extension_reservations(string status)
    {
        var released = Effect(status: status, previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var replacement = Effect("PL-2", previousEnd: "2026-12-31", newEnd: "2027-06-30");

        ContractEffectivity.CheckExtension(OriginalEnd, [released], replacement);
    }

    [Fact]
    public void Extension_must_continue_current_reserved_end_without_a_gap()
    {
        var gap = Effect(previousEnd: "2027-03-31", newEnd: "2027-06-30");

        Assert.Equal("EXTENSION_BASE_CHANGED", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckExtension(OriginalEnd, [], gap)).Code);
    }

    [Fact]
    public void New_extension_can_follow_chain_containing_an_expired_historical_extension()
    {
        var first = Effect(status: "Expired", until: "2027-03-31", previousEnd: "2026-12-31", newEnd: "2027-03-31");
        var second = Effect("PL-2", previousEnd: "2027-03-31", newEnd: "2027-06-30");
        var third = Effect("PL-3", from: "2027-05-01", previousEnd: "2027-06-30", newEnd: "2027-09-30");

        ContractEffectivity.CheckExtension(OriginalEnd, [first, second], third);
    }

    [Fact]
    public void Applicability_includes_both_endpoints_and_excludes_unsigned_records()
    {
        var signed = Effect(from: "2026-11-01", until: "2026-11-30");
        var unsigned = Effect("PL-2", status: "Approved");

        Assert.Empty(ContractEffectivity.Applicable([signed], Day("2026-10-31"), OriginalEnd));
        Assert.Equal([signed], ContractEffectivity.Applicable([signed, unsigned], Day("2026-11-01"), OriginalEnd));
        Assert.Equal([signed], ContractEffectivity.Applicable([signed], Day("2026-11-30"), OriginalEnd));
        Assert.Empty(ContractEffectivity.Applicable([signed], Day("2026-12-01"), OriginalEnd));
    }

    [Fact]
    public void Missing_application_end_follows_effective_parent_end_and_parent_expiry_caps_all_appendices()
    {
        var inherited = Effect();
        var explicitLonger = Effect("PL-2", until: "2027-12-31");
        var extendedEnd = Day("2027-06-30");

        Assert.Equal([inherited], ContractEffectivity.Applicable([inherited], extendedEnd, extendedEnd));
        Assert.Empty(ContractEffectivity.Applicable([inherited, explicitLonger], extendedEnd.AddDays(1), extendedEnd));
    }

    [Fact]
    public void Temporary_removal_restores_original_service_when_appendix_expires()
    {
        var original = new[] { RemoveStorage.Key };
        var removal = Effect(from: "2026-11-01", until: "2026-11-30", changes: [RemoveStorage]);

        Assert.Empty(ContractEffectivity.Services(original,
            ContractEffectivity.Applicable([removal], Day("2026-11-30"), OriginalEnd)));
        Assert.Equal(original, ContractEffectivity.Services(original,
            ContractEffectivity.Applicable([removal], Day("2026-12-01"), OriginalEnd)));
        Assert.Equal([RemoveStorage.Key], original);
    }

    [Fact]
    public void Expired_addition_disappears_while_other_active_addition_remains()
    {
        var other = new ServiceAdjustment("HANDLING", "PORT-A", "add");
        var temporary = Effect(until: "2026-11-30", changes: [AddStorage]);
        var lasting = Effect("PL-2", changes: [other]);

        var result = ContractEffectivity.Services([], ContractEffectivity.Applicable(
            [temporary, lasting], Day("2026-12-01"), OriginalEnd));

        Assert.Equal([other.Key], result);
    }

    [Fact]
    public void Same_service_in_different_areas_is_a_distinct_selection()
    {
        var otherArea = AddStorage with { AreaCode = "PORT-B" };
        var candidate = Effect(status: "Draft", changes: [otherArea]);

        ContractEffectivity.CheckServiceWindows([AddStorage.Key], [], candidate, OriginalEnd);
        Assert.Equal(2, ContractEffectivity.Services([AddStorage.Key], [candidate]).Count);
    }

    [Theory]
    [InlineData("add", true)]
    [InlineData("remove", false)]
    public void Adding_existing_or_removing_missing_service_is_rejected(string operation, bool initiallyPresent)
    {
        var change = AddStorage with { Operation = operation };
        var candidate = Effect(status: "Draft", changes: [change]);
        var original = initiallyPresent ? new[] { change.Key } : [];

        Assert.Equal("SERVICE_CHANGE_CONFLICT", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckServiceWindows(original, [], candidate, OriginalEnd)).Code);
    }

    [Fact]
    public void Draft_service_addition_reserves_key_against_an_overlapping_addition()
    {
        var first = Effect(status: "Draft", until: "2026-11-30", changes: [AddStorage]);
        var second = Effect("PL-2", status: "Draft", from: "2026-11-15", changes: [AddStorage]);

        Assert.Equal("SERVICE_CHANGE_CONFLICT", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckServiceWindows([], [first], second, OriginalEnd)).Code);
    }

    [Fact]
    public void Service_additions_may_reuse_key_in_nonoverlapping_periods()
    {
        var first = Effect(status: "Draft", until: "2026-11-30", changes: [AddStorage]);
        var second = Effect("PL-2", status: "Draft", from: "2026-12-01", changes: [AddStorage]);

        ContractEffectivity.CheckServiceWindows([], [first], second, OriginalEnd);
    }

    [Fact]
    public void Validation_checks_restoration_boundary_not_only_candidate_start()
    {
        var removal = Effect(status: "Draft", until: "2026-11-30", changes: [RemoveStorage]);
        var addition = Effect("PL-2", status: "Draft", from: "2026-11-15", changes: [AddStorage]);

        // On November 15 the add is valid after the removal. On December 1 the original
        // service returns, so the still-active add would be invalid.
        Assert.Equal("SERVICE_CHANGE_CONFLICT", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckServiceWindows([AddStorage.Key], [removal], addition, OriginalEnd)).Code);
    }

    [Fact]
    public void Removal_cannot_outlive_the_addition_it_depends_on()
    {
        var addition = Effect(status: "Draft", until: "2026-11-30", changes: [AddStorage]);
        var removal = Effect("PL-2", status: "Draft", from: "2026-11-15", changes: [RemoveStorage]);

        Assert.Equal("SERVICE_CHANGE_CONFLICT", Assert.Throws<BusinessException>(() =>
            ContractEffectivity.CheckServiceWindows([], [addition], removal, OriginalEnd)).Code);
    }

    [Fact]
    public void Terms_are_returned_as_manual_review_content_without_automatic_conflict_resolution()
    {
        var first = Effect() with { TermsBefore = "Original", TermsAfter = "First amendment" };
        var second = Effect("PL-2") with { TermsBefore = "Original", TermsAfter = "Different amendment" };

        var applicable = ContractEffectivity.Applicable([first, second], Day("2026-11-15"), OriginalEnd);

        Assert.Equal(2, applicable.Count);
        Assert.Contains(applicable, a => a.TermsAfter == "First amendment");
        Assert.Contains(applicable, a => a.TermsAfter == "Different amendment");
        ContractEffectivity.CheckServiceWindows([], [first], second, OriginalEnd);
    }

    [Theory]
    [InlineData("2026-11-14T16:59:59Z", "2026-11-14")]
    [InlineData("2026-11-14T17:00:00Z", "2026-11-15")]
    public void Calendar_uses_Vietnam_midnight_instead_of_host_timezone(string utc, string expected)
    {
        var clock = new FixedClock(DateTimeOffset.Parse(utc));

        Assert.Equal(Day(expected), ContractCalendar.Today(clock));
    }

    private sealed class FixedClock(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
