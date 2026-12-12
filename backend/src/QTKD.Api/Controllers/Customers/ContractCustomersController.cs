using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;

namespace QTKD.Api.Controllers.Customers;

/// <summary>Customers reached through the contracts the user may view, for users outside the sales customer scope.</summary>
[ApiController]
[Route("api/v1/contract-customers")]
[Authorize(Policy = "contracts.view")]
public sealed class ContractCustomersController(CustomerContractLookupService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<ContractCustomerPage> Search(string? keyword, int? page, int? size, [FromQuery] string[]? statuses, string? sort, bool? descending, CancellationToken ct) =>
        await service.Customers(await actor.Get(ct), keyword, page, size, ct, statuses, sort, descending ?? false);

    [HttpGet("{code}")]
    public async Task<ContractCustomerView> Get(string code, CancellationToken ct) =>
        await service.Customer(await actor.Get(ct), code, ct);

    [HttpGet("{code}/contracts")]
    public async Task<CustomerContractList> Contracts(string code, [FromQuery] CustomerContractQuery query, CancellationToken ct) =>
        await service.Contracts(await actor.Get(ct), code, query, ct);

    [HttpGet("{code}/contracts/{contractCode}/appendices")]
    public async Task<CustomerAppendixList> Appendices(string code, string contractCode, CancellationToken ct) =>
        await service.Appendices(await actor.Get(ct), code, contractCode, ct);

    [HttpPost("{code}/supplement-requests"), RequireCsrf]
    public async Task<SupplementRequestResult> RequestSupplement(string code, SupplementRequest body, CancellationToken ct) =>
        await service.RequestSupplement(await actor.Get(ct), code, body, ct);
}
