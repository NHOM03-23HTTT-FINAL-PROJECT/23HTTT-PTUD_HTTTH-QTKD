using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;

namespace QTKD.Api.Controllers.Pricing;

/// <summary>SYS-PRC-01 – Lập bảng giá dự thảo; SYS-PRC-02 – Gửi bảng giá và ghi nhận xác nhận của khách hàng. Reuses the contract permissions: no price-specific permission exists yet.</summary>
[ApiController]
[Authorize(Policy = "contracts.view")]
[Route("api/v1")]
public sealed class PriceListsController(PriceListService service, PriceConfirmationService confirmation, ICurrentActor actor) : ControllerBase
{
    [HttpGet("contracts/{contractCode}/price-list-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<object> Options(string contractCode, CancellationToken ct) => await service.Options(await actor.Get(ct), contractCode, ct);

    [HttpPost("contracts/{contractCode}/price-lists")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Create(string contractCode, CreatePriceList request, CancellationToken ct) =>
        await service.Create(await actor.Get(ct), contractCode, request, ct);

    [HttpGet("price-lists")]
    public async Task<object> List(CancellationToken ct) => await confirmation.List(await actor.Get(ct), ct);

    [HttpGet("price-lists/{code}")]
    public async Task<object> Get(string code, CancellationToken ct) => await confirmation.Get(await actor.Get(ct), code, ct);

    [HttpPost("price-lists/{code}/sends")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Send(string code, SendPriceList request, CancellationToken ct) => await confirmation.Send(await actor.Get(ct), code, request, ct);

    [HttpPost("price-lists/{code}/responses")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<object> Respond(string code, [FromForm] RecordPriceResponse request, IFormFile? file, CancellationToken ct)
    {
        await using var stream = file?.OpenReadStream();
        return await confirmation.Respond(await actor.Get(ct), code, request, stream, file?.FileName, file?.Length ?? 0, ct);
    }

    [HttpGet("price-lists/{code}/responses/{id:guid}/document")]
    public async Task<IActionResult> Document(string code, Guid id, CancellationToken ct)
    {
        var (name, content) = await confirmation.Document(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", name);
    }

    [HttpGet("price-lists/{code}/export")]
    public async Task<IActionResult> Export(string code, [FromQuery] string format, CancellationToken ct)
    {
        var file = await confirmation.Export(await actor.Get(ct), code, format ?? "", ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.Name);
    }
}
