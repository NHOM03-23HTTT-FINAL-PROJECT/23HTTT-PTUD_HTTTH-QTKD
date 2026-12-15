using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;

namespace QTKD.Api.Controllers.ContractApprovals;

[ApiController]
[Authorize]
[Route("api/v1/approvals")]
public sealed class ContractApprovalsController(ContractApprovalService approvals, ICurrentActor actor) : ControllerBase
{
    [HttpGet("inbox")]
    public async Task<IReadOnlyList<ReviewDocument>> Inbox([FromQuery] string step, [FromQuery] bool? done, CancellationToken ct) =>
        await approvals.Inbox((await actor.Get(ct)).Id, step, done ?? false, ct);

    [HttpGet("contracts/{id:guid}")]
    public async Task<ReviewDocument> Read(Guid id, [FromQuery] string step, CancellationToken ct) =>
        await approvals.Read((await actor.Get(ct)).Id, id, step, ct);

    [HttpPost("contracts/{id:guid}/accept")]
    [RequireCsrf]
    public async Task<ReviewOutcome> Accept(Guid id, ReviewRequest request, CancellationToken ct) =>
        await approvals.Accept((await actor.Get(ct)).Id, id, request, IdempotencyKey, ct);

    [HttpPost("contracts/{id:guid}/decisions")]
    [RequireCsrf]
    public async Task<ReviewOutcome> Decide(Guid id, DecisionRequest request, CancellationToken ct) =>
        await approvals.Decide((await actor.Get(ct)).Id, id, request, IdempotencyKey, ct);

    [HttpPost("contracts/{id:guid}/sign-approval")]
    [RequireCsrf]
    public async Task<SignApprovalLink> SignApproval(Guid id, ReviewRequest request, CancellationToken ct) =>
        await approvals.SignApproval((await actor.Get(ct)).Id, id, request, IdempotencyKey, ct);

    [HttpPost("contracts/{id:guid}/handoff")]
    [RequireCsrf]
    public async Task<ReviewOutcome> Handoff(Guid id, ReviewRequest request, CancellationToken ct) =>
        await approvals.Handoff((await actor.Get(ct)).Id, id, request, IdempotencyKey, ct);

    [HttpPost("contracts/{id:guid}/pending-task/retry")]
    [RequireCsrf]
    public async Task<ReviewOutcome> Retry(Guid id, [FromQuery] string step, CancellationToken ct) =>
        await approvals.Retry((await actor.Get(ct)).Id, id, step, IdempotencyKey, ct);

    private string IdempotencyKey => Request.Headers["Idempotency-Key"].ToString();
}
