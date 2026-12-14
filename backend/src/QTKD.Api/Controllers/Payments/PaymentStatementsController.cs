using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

/// <summary>Payment statements for accounting and the board, and requests to cancel them; policies check the grant, the service the role and scope.</summary>
[ApiController]
[Authorize]
[Route("api/v1/payment-statements")]
public sealed class PaymentStatementsController(PaymentCancellationService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet, Authorize(Policy = "payments.view")]
    public async Task<PaymentStatementPage> Search([FromQuery] PaymentStatementQuery query, CancellationToken ct) =>
        await service.Search(await actor.Get(ct), query, ct);

    [HttpGet("cancellation-requests"), Authorize(Policy = "payments.cancel-approve")]
    public async Task<PendingCancellationItem[]> PendingCancellations(string? status, CancellationToken ct) =>
        await service.Pending(await actor.Get(ct), status, ct);

    [HttpGet("{id:guid}"), Authorize(Policy = "payments.view")]
    public async Task<PaymentStatementDetail> Get(Guid id, CancellationToken ct) => await service.Get(await actor.Get(ct), id, ct);

    [HttpPost("{id:guid}/cancellation-requests"), Authorize(Policy = "payments.cancel"), RequireCsrf]
    public async Task<CancellationRequestCreated> RequestCancellation(Guid id, CancelStatementRequest request, CancellationToken ct) =>
        await service.RequestCancellation(await actor.Get(ct), id, request, ct);

    [HttpPost("{id:guid}/cancellation-requests/{requestId:guid}/decision"), Authorize(Policy = "payments.cancel-approve"), RequireCsrf]
    public async Task<IActionResult> Decide(Guid id, Guid requestId, CancellationDecisionRequest request, CancellationToken ct)
    {
        await service.Decide(await actor.Get(ct), id, requestId, request, ct);
        return NoContent();
    }
}
