using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController]
[Authorize(Policy = "areas.manage")]
[Route("api/v1/contract-areas")]
public sealed class ContractAreasController(ContractAreaService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<ContractAreaQueue> Pending(CancellationToken ct) => await service.Pending(await actor.Get(ct), ct);

    [HttpPut("{code}"), RequireCsrf]
    public async Task<IActionResult> Assign(string code, AssignContractAreas request, CancellationToken ct)
    {
        await service.Assign(await actor.Get(ct), code, request, ct);
        return NoContent();
    }
}
