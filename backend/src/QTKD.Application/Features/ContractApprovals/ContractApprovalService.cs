using QTKD.Application.Features.Identity;
using QTKD.Application.Features.Signatures;

namespace QTKD.Application.Features.ContractApprovals;

public sealed class ContractApprovalService(IContractApprovalEngine engine, IIdentityService identity, SigningService? signing = null)
{
    public static string Permission(string step) => step switch
    {
        "sales" or "board" => "approvals.approve", "legal" => "approvals.review-legal",
        _ => throw new ReviewFailure(400, "VALIDATION")
    };

    public static IReadOnlyList<string> RoleCodes(string step) => step switch
    {
        "sales" => ["TP_KD"], "legal" => ["NV_PC", "TP_PC"], "board" => ["GD", "TGD"],
        _ => throw new ReviewFailure(400, "VALIDATION")
    };
    private Task<ReviewActor> Actor(Guid id, string step, CancellationToken ct) => ResolveActor(identity, id, step, ct);
    internal static async Task<ReviewActor> ResolveActor(IIdentityService identity, Guid id, string step, CancellationToken ct)
    {
        var permission = Permission(step);
        var user = await identity.User(id, ct);
        var role = user.Roles.FirstOrDefault(RoleCodes(step).Contains);
        if (user.Status != "Active" || user.MustChangePassword || role is null
            || !await identity.HasPermission(id, permission, ct)) throw new ReviewFailure(403, "FORBIDDEN");
        return new(id, role, user.Department, permission);
    }
    public static bool InScope(ReviewActor actor, ReviewDocument document) =>
        (actor.Role != "TP_KD" || actor.Department == document.Department)
        && document.Steps.Any(x => x.AssigneeId == actor.Id && RoleCodes(x.Key).Contains(actor.Role));

    public async Task<IReadOnlyList<ReviewDocument>> Inbox(Guid actorId, string step, bool done, CancellationToken ct)
    {
        var actor = await Actor(actorId, step, ct);
        var documents = await engine.Inbox(actor, step, done, ct);
        // Defense in depth: an engine adapter must never broaden the caller's inbox.
        return documents.Where(d => InScope(actor, d) && d.Steps.Any(s => s.Key == step && s.AssigneeId == actor.Id
            && (done ? s.State == "done" : d.RoundResult == "in-progress" && s.State is "pending-accept" or "reviewing"))).ToArray();
    }
    public async Task<ReviewDocument> Read(Guid actorId, Guid id, string step, CancellationToken ct)
    {
        var actor = await Actor(actorId, step, ct);
        return await ReadScoped(actor, id, ct);
    }
    private async Task<ReviewDocument> ReadScoped(ReviewActor actor, Guid id, CancellationToken ct)
    {
        var document = await engine.Read(id, actor, ct) ?? throw new ReviewFailure(404, "NOT_FOUND");
        if (!InScope(actor, document)) throw new ReviewFailure(403, "FORBIDDEN");
        return document;
    }
    public static void Validate(ReviewActor actor, ReviewDocument d, ReviewRequest request, bool accept, bool handoff = false, string? decision = null)
    {
        if (!InScope(actor, d)) throw new ReviewFailure(403, "FORBIDDEN");
        if (request.RoundId != d.RoundId || d.RoundResult != "in-progress") throw new ReviewFailure(409, "STEP_DONE");
        if (request.ViewedVersion != d.Version || d.Version != d.SubmittedVersion) throw new ReviewFailure(409, "VERSION_MISMATCH");
        // Exit documents were already reviewed by every department, so only the board approves them.
        // Board stages (Deputy, then General Director for high values) always close the route.
        var exit = d.DocumentType == "exit";
        var board = d.Steps.Where(s => s.Key == "board").Select(s => s.Order).ToArray();
        if (exit ? d.Steps.Count != 1 || d.Steps[0].Key != "board"
            : new[] { "sales", "legal" }.Any(key => d.Steps.Count(s => s.Key == key) != 1) || board.Length is < 1 or > 2
            || d.Steps.Single(s => s.Key == "sales").Order >= d.Steps.Single(s => s.Key == "legal").Order
            || d.Steps.Single(s => s.Key == "legal").Order >= board.Min()
            || d.Steps.Where(s => s.Key != "board").Any(s => s.Order > board.Min()))
            throw new ReviewFailure(409, "STEP_NOT_READY");
        var step = d.Steps.SingleOrDefault(s => s.Id == request.StepId && s.Key == request.Step)
            ?? throw new ReviewFailure(409, "STEP_NOT_READY");
        if (step.AssigneeId != actor.Id) throw new ReviewFailure(403, "NOT_ASSIGNEE");
        if (exit && decision == "revision") throw new ReviewFailure(400, "VALIDATION");
        if (d.DocumentType == "appendix" && d.Appendix is null && (step.Key == "sales" ? decision is not null : decision == "approve"))
            throw new ReviewFailure(409, "APPENDIX_PARENT_UNAVAILABLE");
        if (decision == "approve" && d.Appendix?.Parent.Status is not (null or "approved" or "signed" or "active"))
            throw new ReviewFailure(409, "PARENT_STATUS");
        var predecessors = step.Key switch { "legal" => new[] { "sales" }, "board" when !exit => new[] { "sales", "legal" }, _ => Array.Empty<string>() };
        if (predecessors.Any(key => !d.Steps.Any(s => s.Key == key && s.Order < step.Order))
            || d.Steps.Any(s => s.Order < step.Order && (s.State != "done" || s.Decision != "approve" || s.ReviewedVersion != d.SubmittedVersion)))
            throw new ReviewFailure(409, "STEP_NOT_READY");
        if (handoff)
        {
            if (step.State != "done" || step.Decision != "approve" || !step.RequiresHandoff || d.Status != "under-review")
                throw new ReviewFailure(409, "STEP_NOT_READY");
            return;
        }
        if (step.State is "done" or "stopped" or "skipped") throw new ReviewFailure(409, "STEP_DONE");
        if (accept)
        {
            if (step.State != "pending-accept" || (step.Key == "sales" ? d.Status != "submitted" : d.Status != "under-review"))
                throw new ReviewFailure(409, "STEP_NOT_READY");
        }
        else if (d.Status != "under-review" || step.State != "reviewing") throw new ReviewFailure(409, "STEP_NOT_READY");
    }
    private static void Key(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(char.IsControl)) throw new ReviewFailure(400, "IDEMPOTENCY_KEY_REQUIRED");
    }
    public async Task<ReviewOutcome> Accept(Guid actorId, Guid id, ReviewRequest request, string key, CancellationToken ct)
        => await Execute(actorId, id, request, "accept", null, key, ct);
    public async Task<ReviewOutcome> Decide(Guid actorId, Guid id, DecisionRequest request, string key, CancellationToken ct)
    {
        if (request.Decision is not ("approve" or "revision" or "reject") || string.IsNullOrWhiteSpace(request.Comment) || request.Comment.Length > 4000)
            throw new ReviewFailure(400, "VALIDATION");
        var review = new ReviewRequest(request.RoundId, request.StepId, request.ViewedVersion, request.Step);
        if (request.Decision == "approve" && request.Step == "board")
        {
            var actor = await Actor(actorId, request.Step, ct);
            var document = await ReadScoped(actor, id, ct);
            Validate(actor, document, review, accept: false, decision: "approve");
            if (SignsToApprove(document, request.StepId)) throw new ReviewFailure(409, "SIGN_APPROVAL_REQUIRED");
        }
        return await Execute(actorId, id, review, request.Decision, request.Comment.Trim(), key, ct);
    }

    /// <summary>The last Board step of a contract or appendix is approved by signing it for the company.</summary>
    public static bool SignsToApprove(ReviewDocument d, Guid stepId) =>
        d.DocumentType is "contract" or "appendix" && d.Steps.MaxBy(s => s.Order)?.Id == stepId && d.Steps.Single(s => s.Id == stepId).Key == "board";

    /// <summary>Opens the company signing page of the Board's last step; the approval is recorded when it is signed.</summary>
    public async Task<SignApprovalLink> SignApproval(Guid actorId, Guid id, ReviewRequest request, string key, CancellationToken ct)
    {
        Key(key);
        if (request.Step != "board") throw new ReviewFailure(400, "VALIDATION");
        var actor = await Actor(actorId, request.Step, ct);
        var document = await ReadScoped(actor, id, ct);
        Validate(actor, document, request, accept: false, decision: "approve");
        if (!SignsToApprove(document, request.StepId)) throw new ReviewFailure(409, "STEP_NOT_READY");
        if (signing is null) throw new ReviewFailure(503, "SIGNING_NOT_CONFIGURED");
        return new(await signing.OpenSignApproval(document.Code, document.RoundId, request.StepId, actorId, key, ct));
    }
    private async Task<ReviewOutcome> Execute(Guid actorId, Guid id, ReviewRequest request, string action, string? comment, string key, CancellationToken ct)
    {
        Key(key);
        var actor = await Actor(actorId, request.Step, ct);
        // Validation and idempotent replay happen under the engine's transaction lock.
        return await engine.Execute(new(id, actor, request, action, comment, key), ct);
    }
    public Task<ReviewOutcome> Handoff(Guid actorId, Guid id, ReviewRequest request, string key, CancellationToken ct)
        => Execute(actorId, id, request, "handoff", null, key, ct);
    public async Task<ReviewOutcome> Retry(Guid actorId, Guid id, string step, string key, CancellationToken ct)
    {
        Key(key);
        var actor = await Actor(actorId, step, ct);
        await ReadScoped(actor, id, ct);
        return await engine.RetryPending(id, actor, key, ct);
    }
}
