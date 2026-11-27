using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Signatures;

namespace QTKD.Api.Controllers.Signatures;

[ApiController]
[Route("api/v1/signing-inbox")]
[Authorize(Policy = "contracts.view")]
public sealed class SigningInboxController(SigningService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<SigningInboxPage> List([FromQuery] SigningInboxQuery query, CancellationToken ct) =>
        await service.Inbox(await actor.Get(ct), query, ct);

    [HttpGet("{id:guid}/link")]
    public async Task<SigningInboxLink> Link(Guid id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return await service.InboxLink(await actor.Get(ct), id, ct);
    }
}
