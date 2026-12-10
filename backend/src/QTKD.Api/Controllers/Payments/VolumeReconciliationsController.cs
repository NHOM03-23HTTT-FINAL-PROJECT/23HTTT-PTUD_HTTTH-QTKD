using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments/volume-reconciliations")]
[Authorize(Policy = "payments.confirm-volume")]
public sealed class VolumeReconciliationsController(PaymentService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public async Task<PaymentVolumePage> List([FromQuery] PaymentVolumeQuery query, CancellationToken ct) =>
        await service.VolumeQueue(await actor.Get(ct), query, ct);

    [HttpGet("{code}")]
    public async Task<PaymentVolumeReview> Get(string code, CancellationToken ct) => await service.VolumeReview(await actor.Get(ct), code, ct);

    [HttpPost("{code}/confirm")]
    [RequireCsrf]
    public async Task<PaymentVolumeReview> Confirm(string code, PaymentVolumeConfirm request, CancellationToken ct) =>
        await service.ConfirmVolume(await actor.Get(ct), code, request, ct);

    [HttpPost("{code}/discrepancy")]
    [RequireCsrf]
    public async Task<PaymentVolumeReview> Report(string code, PaymentVolumeReport request, CancellationToken ct) =>
        await service.ReportVolume(await actor.Get(ct), code, request, ct);
}
