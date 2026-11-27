using QTKD.Application.Features.ContractApprovals;
using Xunit;

namespace QTKD.UnitTests.ContractApprovals;

public sealed class AppendixReviewRulesTests
{
    private static DateOnly D(string value) => DateOnly.Parse(value);

    [Theory]
    [InlineData("2027-01-01", "2027-06-30", "2027-06-01", "2027-12-31", true)]  // partial overlap
    [InlineData("2027-01-01", "2027-06-30", "2027-06-30", "2027-12-31", true)]  // same boundary day counts
    [InlineData("2027-01-01", "2027-06-30", "2027-07-01", "2027-12-31", false)] // adjacent, no overlap
    [InlineData("2027-07-01", "2027-12-31", "2027-01-01", "2027-06-30", false)] // order does not matter
    [InlineData("2027-01-01", null, "2030-01-01", "2030-12-31", true)]          // open-ended A
    [InlineData("2027-01-01", "2027-06-30", "2026-01-01", null, true)]          // open-ended B started earlier
    public void Overlaps_uses_inclusive_ranges_and_open_ends(string fromA, string? untilA, string fromB, string? untilB, bool expected) =>
        Assert.Equal(expected, AppendixReviewRules.Overlaps(D(fromA), untilA is null ? null : D(untilA), D(fromB), untilB is null ? null : D(untilB)));

    private static (ReviewDocument Document, ReviewActor Actor, ReviewRequest Request) SalesStep(string state, string status, ReviewAppendix? appendix)
    {
        var actor = new ReviewActor(Guid.NewGuid(), "TP_KD", "KD", "approvals.approve");
        var document = AssignmentRulesTests.Document("KD", (state, null, true), ("waiting", null, false), ("waiting", null, false));
        var steps = document.Steps.Select(s => s.Key == "sales" ? s with { AssigneeId = actor.Id } : s).ToArray();
        document = document with { Steps = steps, Status = status, DocumentType = "appendix", Appendix = appendix };
        var sales = steps.Single(s => s.Key == "sales");
        return (document, actor, new ReviewRequest(document.RoundId, sales.Id, document.Version, "sales"));
    }

    [Theory]
    [InlineData("approve")]
    [InlineData("revision")]
    [InlineData("reject")]
    public void Sales_decision_on_an_appendix_without_parent_data_is_refused(string decision)
    {
        var (document, actor, request) = SalesStep("reviewing", "under-review", null);
        var failure = Assert.Throws<ReviewFailure>(() => ContractApprovalService.Validate(actor, document, request, accept: false, decision: decision));
        Assert.Equal("APPENDIX_PARENT_UNAVAILABLE", failure.Code);
    }

    private static (ReviewDocument Document, ReviewActor Actor, ReviewRequest Request) LegalStep(ReviewAppendix? appendix)
    {
        var actor = new ReviewActor(Guid.NewGuid(), "NV_PC", "PC", "approvals.legal");
        var document = AssignmentRulesTests.Document("KD", ("done", "approve", true), ("reviewing", null, false), ("waiting", null, false));
        var steps = document.Steps.Select(s => s.Key == "legal" ? s with { AssigneeId = actor.Id } : s).ToArray();
        document = document with { Steps = steps, DocumentType = "appendix", Appendix = appendix };
        var legal = steps.Single(s => s.Key == "legal");
        return (document, actor, new ReviewRequest(document.RoundId, legal.Id, document.Version, "legal"));
    }

    [Fact]
    public void Legal_cannot_approve_an_appendix_without_parent_data()
    {
        var (document, actor, request) = LegalStep(null);
        var failure = Assert.Throws<ReviewFailure>(() => ContractApprovalService.Validate(actor, document, request, accept: false, decision: "approve"));
        Assert.Equal("APPENDIX_PARENT_UNAVAILABLE", failure.Code);
    }

    [Theory]
    [InlineData("revision")]
    [InlineData("reject")]
    public void Legal_can_return_or_reject_an_appendix_without_parent_data(string decision)
    {
        var (document, actor, request) = LegalStep(null);
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: decision);
    }

    [Fact]
    public void Accepting_an_appendix_without_parent_data_is_still_allowed()
    {
        var (document, actor, request) = SalesStep("pending-accept", "submitted", null);
        ContractApprovalService.Validate(actor, document, request, accept: true);
    }

    [Fact]
    public void Decision_on_an_appendix_with_parent_data_passes()
    {
        var parent = new ReviewParent(Guid.NewGuid(), "HD-1", "Hợp đồng gốc", "active", D("2026-01-01"), D("2028-12-31"), 1000, "", []);
        var appendix = new ReviewAppendix(parent, ["terms"], D("2027-01-01"), null, null, null, [],
            null, "Điều khoản mới", null, null, null, "Lý do", []);
        var (document, actor, request) = SalesStep("reviewing", "under-review", appendix);
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: "approve");
    }

    private static (ReviewDocument Document, ReviewActor Actor, ReviewRequest Request) BoardStep(string parentStatus)
    {
        var actor = new ReviewActor(Guid.NewGuid(), "GD", "BGD", "approvals.approve");
        var document = AssignmentRulesTests.Document("KD", ("done", "approve", true), ("done", "approve", true), ("reviewing", null, false));
        var steps = document.Steps.Select(s => s.Key == "board" ? s with { AssigneeId = actor.Id } : s).ToArray();
        var parent = new ReviewParent(Guid.NewGuid(), "HD-1", "Hợp đồng gốc", parentStatus, D("2026-01-01"), D("2028-12-31"), 1000, "", []);
        var appendix = new ReviewAppendix(parent, ["terms"], D("2027-01-01"), null, null, null, [], null, "Điều khoản mới", null, null, null, "Lý do", []);
        document = document with { Steps = steps, DocumentType = "appendix", Appendix = appendix };
        return (document, actor, new ReviewRequest(document.RoundId, steps.Single(s => s.Key == "board").Id, document.Version, "board"));
    }

    [Theory]
    [InlineData("approved")]
    [InlineData("signed")]
    [InlineData("active")]
    public void Board_approves_an_appendix_of_a_live_parent(string parentStatus)
    {
        var (document, actor, request) = BoardStep(parentStatus);
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: "approve");
    }

    [Theory]
    [InlineData("cancelled")]
    [InlineData("expired")]
    public void Board_cannot_approve_an_appendix_of_an_ended_parent_but_can_close_it(string parentStatus)
    {
        var (document, actor, request) = BoardStep(parentStatus);
        var failure = Assert.Throws<ReviewFailure>(() => ContractApprovalService.Validate(actor, document, request, accept: false, decision: "approve"));
        Assert.Equal("PARENT_STATUS", failure.Code);
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: "reject");
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: "revision");
    }
}
