using QTKD.Application.Features.ContractApprovals;
using Xunit;

namespace QTKD.UnitTests.ContractApprovals;

public sealed class ExitApprovalRouteTests
{
    [Theory]
    [InlineData("exit", null)]
    [InlineData("contract", "STEP_NOT_READY")]
    public void Board_only_route_is_accepted_only_for_exit_documents(string type, string? error)
    {
        var actor = new ReviewActor(Guid.NewGuid(), "GD", "BGD", "approvals.approve");
        var template = AssignmentRulesTests.Document("KD", ("done", "approve", true), ("done", "approve", true), ("pending-accept", null, true));
        var board = template.Steps.Single(s => s.Key == "board") with { Order = 1, AssigneeId = actor.Id };
        var document = template with { Steps = [board], Status = "under-review", DocumentType = type };
        var request = new ReviewRequest(document.RoundId, board.Id, document.Version, "board");
        if (error is null) ContractApprovalService.Validate(actor, document, request, accept: true);
        else Assert.Equal(error, Assert.Throws<ReviewFailure>(() => ContractApprovalService.Validate(actor, document, request, accept: true)).Code);
    }

    [Fact]
    public void Board_cannot_request_revision_of_an_exit_document()
    {
        var actor = new ReviewActor(Guid.NewGuid(), "GD", "BGD", "approvals.approve");
        var template = AssignmentRulesTests.Document("KD", ("done", "approve", true), ("done", "approve", true), ("reviewing", null, true));
        var board = template.Steps.Single(s => s.Key == "board") with { Order = 1, AssigneeId = actor.Id };
        var document = template with { Steps = [board], Status = "under-review", DocumentType = "exit" };
        var request = new ReviewRequest(document.RoundId, board.Id, document.Version, "board");
        Assert.Equal("VALIDATION", Assert.Throws<ReviewFailure>(() =>
            ContractApprovalService.Validate(actor, document, request, accept: false, decision: "revision")).Code);
        ContractApprovalService.Validate(actor, document, request, accept: false, decision: "reject");
    }
}
