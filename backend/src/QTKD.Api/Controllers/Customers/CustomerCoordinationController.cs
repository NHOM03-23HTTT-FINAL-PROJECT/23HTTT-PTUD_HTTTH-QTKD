using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Customers;

namespace QTKD.Api.Controllers.Customers;

/// <summary>Customer coordination for the departments asked to handle their part; they need no customer permission.</summary>
[ApiController]
[Authorize]
[Route("api/v1/customer-coordination")]
public sealed class CustomerCoordinationController(CustomerService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet("inbox")]
    public async Task<CustomerCoordination[]> Inbox(CancellationToken ct) =>
        await service.CoordinationInbox((await actor.Get(ct)).Id, ct);

    [HttpPost("{id:guid}/reply"), RequireCsrf]
    public async Task<CustomerCoordination> Reply(Guid id, CoordinationReplyRequest request, CancellationToken ct) =>
        await service.ReplyCoordination((await actor.Get(ct)).Id, id, request, ct);
}
