using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;

namespace QTKD.Api.Controllers.Customers;

[ApiController]
[Route("api/v1/customers/{code}/history")]
[Authorize(Policy = "customers.history")]
public sealed class CustomerHistoryController(CustomerHistoryService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<CustomerHistoryPage> List(string code, [FromQuery] CustomerHistoryQuery query, CancellationToken ct) =>
        await service.List((await actor.Get(ct)).Id, code, query, ct);

    [HttpGet("{id:guid}")]
    public async Task<CustomerHistoryDetail> Get(string code, Guid id, CancellationToken ct) =>
        await service.Get((await actor.Get(ct)).Id, code, id, ct);
}
