using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payment-revision-requests")]
[Authorize(Policy = "payments.approve-revision")]
public sealed class PaymentRevisionDecisionsController(PaymentRevisionService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PendingRevisionItem>> Pending(CancellationToken ct) => service.Pending(ct);

    [HttpGet("{code}")]
    public async Task<PaymentRevisionView> Get(string code, CancellationToken ct) => await service.View(await actor.Get(ct), code, ct);

    [HttpPost("{code}/{id:guid}/decision")]
    [RequireCsrf]
    public async Task<PaymentRevisionView> Decide(string code, Guid id, PaymentRevisionDecision request, CancellationToken ct) =>
        await service.Decide(await actor.Get(ct), code, id, request, ct);

    [HttpGet("{code}/{id:guid}/file")]
    public async Task<IActionResult> File(string code, Guid id, CancellationToken ct)
    {
        var (name, content) = await service.File(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", name);
    }
}
