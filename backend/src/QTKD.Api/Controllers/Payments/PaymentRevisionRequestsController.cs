using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments/{code}/revision-requests")]
[Authorize(Policy = "payments.request-revision")]
public sealed class PaymentRevisionRequestsController(PaymentRevisionService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<PaymentRevisionView> Get(string code, CancellationToken ct) => await service.View(await actor.Get(ct), code, ct);

    [HttpPost]
    [RequireCsrf]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<PaymentRevisionView> Create(string code, [FromForm] PaymentRevisionCreate request, IFormFile? file, CancellationToken ct)
    {
        await using var stream = file?.OpenReadStream();
        return await service.Create(await actor.Get(ct), code, request, stream, file?.FileName, file?.Length ?? 0, ct);
    }

    [HttpPost("{id:guid}/withdraw")]
    [RequireCsrf]
    public async Task<PaymentRevisionView> Withdraw(string code, Guid id, PaymentRevisionWithdraw request, CancellationToken ct) =>
        await service.Withdraw(await actor.Get(ct), code, id, request, ct);

    [HttpPost("adjustment")]
    [RequireCsrf]
    [Authorize(Policy = "payments.create")]
    public async Task<PaymentRevisionView> Adjust(string code, CancellationToken ct) => await service.Adjust(await actor.Get(ct), code, ct);

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> File(string code, Guid id, CancellationToken ct)
    {
        var (name, content) = await service.File(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", name);
    }
}
