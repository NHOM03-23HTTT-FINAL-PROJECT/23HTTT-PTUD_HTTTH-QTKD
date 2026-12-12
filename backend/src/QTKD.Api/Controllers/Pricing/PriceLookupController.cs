using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

[ApiController]
[Route("api/v1/price-lists")]
[Authorize(Policy = "prices.view")]
public sealed class PriceLookupController(PriceLookupService lookup, ICurrentActor actor) : ControllerBase
{
    [HttpGet("lookup/options")]
    public async Task<PriceLookupOptions> Options(CancellationToken ct) => await lookup.Options(await actor.Get(ct), ct);

    [HttpGet("lookup")]
    public async Task<PriceLookupPage> List([FromQuery] PriceLookupFilter filter, CancellationToken ct) =>
        await lookup.List(await actor.Get(ct), filter, ct);

    [HttpGet("lookup/coverage")]
    public async Task<IReadOnlyList<PriceCoverage>> Coverage([FromQuery] PriceLookupFilter filter, CancellationToken ct) =>
        await lookup.Coverage(await actor.Get(ct), filter, ct);

    [HttpGet("{code}/history")]
    public async Task<PriceVersionHistory> History(string code, CancellationToken ct) =>
        await lookup.History(await actor.Get(ct), code, ct);
}
