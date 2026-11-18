using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

/// <summary>SYS-PRC-01 – Lập bảng giá dự thảo. Reuses the contract permissions: no price-specific permission exists yet.</summary>
[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1")]
public sealed class PriceListsController(PriceListService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet("contracts/{contractCode}/price-list-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<object> Options(string contractCode, CancellationToken ct) => await service.Options(await actor.Get(ct), contractCode, ct);

    [HttpPost("contracts/{contractCode}/price-lists")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Create(string contractCode, CreatePriceList request, CancellationToken ct) =>
        await service.Create(await actor.Get(ct), contractCode, request, ct);

    [HttpGet("price-lists/{code}")]
    public async Task<object> Get(string code, CancellationToken ct) => await service.Get(await actor.Get(ct), code, ct);
}
