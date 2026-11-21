using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Prices;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Prices;

[ApiController, Route("api/v1/prices/{id:guid}"), Authorize(Policy = "prices.manage")]
public sealed class PriceVersionsController(PriceVersionService prices, ICurrentActor currentActor) : ControllerBase
{
    private Guid Session => Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : throw new BusinessException("SESSION_ENDED", 401);

    [HttpGet("revision-context")]
    public async Task<RevisionContext> Context(Guid id, DateOnly? proposed, Guid? appendix, CancellationToken ct, bool useSelection = false) =>
        await prices.Context((await currentActor.Get(ct)).Id, Session, id, proposed, appendix, useSelection, ct);

    [HttpPost("revisions"), RequireCsrf]
    public async Task<PriceView> Create(Guid id, RevisionRequest request, CancellationToken ct) =>
        await prices.Save((await currentActor.Get(ct)).Id, Session, id, request, false, ct);

    [HttpPut("revision"), RequireCsrf]
    public async Task<PriceView> Update(Guid id, RevisionRequest request, CancellationToken ct) =>
        await prices.Save((await currentActor.Get(ct)).Id, Session, id, request, true, ct);

    public sealed record CancelRequest(string ContentKey, string Reason);

    [HttpPost("cancel"), RequireCsrf]
    public async Task<IActionResult> Cancel(Guid id, CancelRequest request, CancellationToken ct)
    {
        await prices.Cancel((await currentActor.Get(ct)).Id, Session, id, request.ContentKey, request.Reason, ct);
        return NoContent();
    }

    public sealed record DispatchRequest(string ContentKey);

    [HttpPost("retry-application"), RequireCsrf]
    public async Task<IActionResult> RetryApplication(Guid id, DispatchRequest request, CancellationToken ct)
    {
        await prices.RetryApplication((await currentActor.Get(ct)).Id, Session, id, request.ContentKey, ct);
        return NoContent();
    }

    [HttpPost("official/{party}"), RequireCsrf]
    public async Task<IActionResult> Dispatch(Guid id, string party, DispatchRequest request, CancellationToken ct)
    {
        await prices.Dispatch(await currentActor.Get(ct), Session, id, party, request.ContentKey, ct);
        return NoContent();
    }

    [HttpPut("recipient/{person:guid}"), RequireCsrf]
    public async Task<IActionResult> Recipient(Guid id, Guid person, CancellationToken ct)
    {
        await prices.Recipient((await currentActor.Get(ct)).Id, Session, id, person, ct);
        return NoContent();
    }
    [HttpPost("accounting-requests"), RequireCsrf]
    public async Task<IActionResult> Accounting(Guid id, AccountingRequest request, CancellationToken ct)
    {
        await prices.Refer((await currentActor.Get(ct)).Id, Session, id, request, Request.Headers["Idempotency-Key"].ToString(), ct);
        return NoContent();
    }
}
