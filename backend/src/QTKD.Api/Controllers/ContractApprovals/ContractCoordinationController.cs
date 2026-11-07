using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;

namespace QTKD.Api.Controllers.ContractApprovals;

[ApiController]
[Authorize]
[Route("api/v1/approvals")]
public sealed class ContractCoordinationController(ContractCoordinationService coordination, ICurrentActor actor) : ControllerBase
{
    [HttpGet("coordination-inbox")]
    public async Task<IReadOnlyList<ReviewCoordination>> CoordinationInbox(CancellationToken ct) =>
        await coordination.List((await actor.Get(ct)).Id, null, ct);

    [HttpGet("contracts/{id:guid}/coordination")]
    public async Task<IReadOnlyList<ReviewCoordination>> ListCoordination(Guid id, CancellationToken ct) =>
        await coordination.List((await actor.Get(ct)).Id, id, ct);

    [HttpPost("contracts/{id:guid}/coordination")]
    [RequireCsrf]
    public async Task<ReviewCoordination> RequestCoordination(Guid id, CoordinationRequest request, CancellationToken ct) =>
        await coordination.Request((await actor.Get(ct)).Id, id, request, ct);

    [HttpPost("contracts/{id:guid}/coordination/{coordinationId:guid}/reply")]
    [RequireCsrf]
    public async Task<ReviewCoordination> ReplyCoordination(Guid id, Guid coordinationId, CoordinationReply request, CancellationToken ct) =>
        await coordination.Reply((await actor.Get(ct)).Id, id, coordinationId, request.Reply, ct);

}
