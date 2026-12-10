using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments")]
[Authorize(Policy = "payments.view")]
public sealed class PaymentsController(PaymentService service, ICurrentActor actor) : ControllerBase
{
    [HttpGet]
    public Task<PaymentPage> List([FromQuery] PaymentListQuery query, CancellationToken ct) => service.List(query, ct);

    [HttpGet("options")]
    [Authorize(Policy = "payments.create")]
    public Task<PaymentOptions> Options(CancellationToken ct) => service.Options(ct);

    [HttpPost("check")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public Task<PaymentCheckResult> Check(PaymentCheckRequest request, CancellationToken ct) => service.Check(request, ct);

    [HttpPost]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> Create(PaymentCreateRequest request, CancellationToken ct) =>
        await service.Create(await actor.Get(ct), request, ct);

    [HttpGet("{code}")]
    public async Task<PaymentDetail> Get(string code, CancellationToken ct) => await service.Get(await actor.Get(ct), code, ct);

    [HttpPost("{code}/calculate")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> Confirm(string code, CancellationToken ct) => await service.Confirm(await actor.Get(ct), code, ct);

    [HttpGet("{code}/edit")]
    [Authorize(Policy = "payments.create")]
    public async Task<PaymentEditView> EditView(string code, CancellationToken ct) => await service.EditView(await actor.Get(ct), code, ct);

    [HttpPost("{code}/edit")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> SaveEdit(string code, PaymentEditSave request, CancellationToken ct) =>
        await service.SaveEdit(await actor.Get(ct), code, request, ct);

    [HttpPost("{code}/source-review")]
    [Authorize(Policy = "payments.create")]
    [RequireCsrf]
    public async Task<PaymentDetail> KeepSource(string code, PaymentSourceKeep request, CancellationToken ct) =>
        await service.KeepSource(await actor.Get(ct), code, request, ct);

    [HttpPost("{code}/volume-reconciliation")]
    [Authorize(Policy = "payments.reconcile")]
    [RequireCsrf]
    public async Task<PaymentDetail> SendVolume(string code, CancellationToken ct) => await service.SendVolume(await actor.Get(ct), code, ct);
}
