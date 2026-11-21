using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;

namespace QTKD.Api.Controllers.Contracts;

[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1/contracts/{code}/effective")]
public sealed class EffectiveContractsController(EffectiveContractService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<EffectiveContractRecord> Get(string code, [FromQuery] string? at, CancellationToken ct) =>
        await service.Get(await actor.Get(ct), code, ct, at);
}
