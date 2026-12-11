using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments/{code}/reconciliation")]
[Authorize(Policy = "payments.reconcile")]
public sealed class PaymentReconciliationsController(PaymentService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<PaymentReconcileView> Get(string code, CancellationToken ct) => await service.GetReconciliation(await actor.Get(ct), code, ct);

    [HttpPost("price-confirm")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> ConfirmPrices(string code, CancellationToken ct) =>
        await service.ConfirmPrices(await actor.Get(ct), code, ct);

    [HttpPost("price-mismatch")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> PriceMismatch(string code, PaymentPriceMismatch request, CancellationToken ct) =>
        await service.RecordPriceMismatch(await actor.Get(ct), code, request, ct);

    [HttpPost("send")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> Send(string code, PaymentSendToCustomer request, CancellationToken ct) =>
        await service.SendToCustomer(await actor.Get(ct), code, request, ct);

    [HttpPost("customer-response")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> CustomerResponse(string code, PaymentCustomerResponse request, CancellationToken ct) =>
        await service.RecordCustomerResponse(await actor.Get(ct), code, request, ct);

    [HttpPost("complete")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> Complete(string code, PaymentReconcileComplete request, CancellationToken ct) =>
        await service.CompleteReconciliation(await actor.Get(ct), code, request, ct);
}
