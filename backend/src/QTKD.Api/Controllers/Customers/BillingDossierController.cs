using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;

namespace QTKD.Api.Controllers.Customers;

/// <summary>Billing dossiers of suspended customers for accounting.</summary>
[ApiController]
[Authorize(Policy = "customers.billing-dossier")]
public sealed class BillingDossierController(BillingDossierService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet("api/v1/billing-dossiers")]
    public async Task<BillingDossierCustomer[]> Customers(CancellationToken ct) => await service.Customers(await actor.Get(ct), ct);

    [HttpGet("api/v1/customers/{code}/billing-dossier")]
    public async Task<BillingDossier> Get(string code, CancellationToken ct) => await service.Get(await actor.Get(ct), code, ct);

    [HttpPut("api/v1/customers/{code}/billing-dossier/lines/{lineId:guid}"), RequireCsrf]
    public async Task<IActionResult> Mark(string code, Guid lineId, BillingLineMarkRequest request, CancellationToken ct)
    {
        await service.Mark(await actor.Get(ct), code, lineId, request, ct);
        return NoContent();
    }
}
