using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Prices;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Prices;

[ApiController, Route("api/v1/price-lists/{code}"), Authorize(Policy = "prices.manage")]
public sealed class PriceVersionsController(PriceVersionService prices, ICurrentActor currentActor) : ControllerBase
{
    private Guid Session => Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : throw new BusinessException("SESSION_ENDED", 401);

    [HttpGet("date-basis")]
    public async Task<DateBasis> Basis(string code, CancellationToken ct) =>
        await prices.ReviewBasis((await currentActor.Get(ct)).Id, code, ct);

    [HttpGet("revision-context")]
    public async Task<RevisionContext> Context(string code, DateOnly? proposed, Guid? appendix, CancellationToken ct, bool useSelection = false) =>
        await prices.Context((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), proposed, appendix, useSelection, ct);

    [HttpPost("revisions"), RequireCsrf]
    public async Task<PriceView> Create(string code, RevisionRequest request, CancellationToken ct) =>
        await prices.Save((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), request, false, ct);

    [HttpGet("revision-draft")]
    public async Task<object> RevisionDraft(string code, CancellationToken ct) =>
        new { draft = await prices.Draft((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), ct) };

    [HttpPut("revision-draft"), RequireCsrf]
    public async Task<RevisionDraftSaved> SaveRevisionDraft(string code, RevisionDraftRequest request, CancellationToken ct) =>
        await prices.SaveDraft((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), request, ct);

    [HttpDelete("revision-draft"), RequireCsrf]
    public async Task<IActionResult> DiscardRevisionDraft(string code, CancellationToken ct)
    {
        await prices.DiscardDraft((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), ct);
        return NoContent();
    }

    [HttpPut("revision"), RequireCsrf]
    public async Task<PriceView> Update(string code, RevisionRequest request, CancellationToken ct) =>
        await prices.Save((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), request, true, ct);

    public sealed record DispatchRequest(string ContentKey, string? Message = null);

    [HttpPost("retry-application"), RequireCsrf]
    public async Task<IActionResult> RetryApplication(string code, DispatchRequest request, CancellationToken ct)
    {
        await prices.RetryApplication((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), request.ContentKey, ct);
        return NoContent();
    }

    [HttpPost("official/{party}"), RequireCsrf]
    public async Task<IActionResult> Dispatch(string code, string party, DispatchRequest request, CancellationToken ct)
    {
        await prices.Dispatch(await currentActor.Get(ct), Session, await prices.IdOf(code, ct), party, request.ContentKey, request.Message, ct);
        return NoContent();
    }

    [HttpPut("recipient/{person:guid}"), RequireCsrf]
    public async Task<IActionResult> Recipient(string code, Guid person, CancellationToken ct)
    {
        await prices.Recipient((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), person, ct);
        return NoContent();
    }
    [HttpPost("accounting-requests"), RequireCsrf]
    public async Task<IActionResult> Accounting(string code, AccountingRequest request, CancellationToken ct)
    {
        await prices.Refer((await currentActor.Get(ct)).Id, Session, await prices.IdOf(code, ct), request, Request.Headers["Idempotency-Key"].ToString(), ct);
        return NoContent();
    }
}
