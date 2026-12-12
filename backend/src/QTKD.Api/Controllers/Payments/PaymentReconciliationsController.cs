using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Route("api/v1/payments/{code}/reconciliation")]
[Authorize(Policy = "payments.reconcile")]
public sealed class PaymentReconciliationsController(PaymentService service, ICurrentActor actor, IDataProtectionProvider protection) : ControllerBase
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
    public async Task<PaymentReconcileView> Send(string code, PaymentSendToCustomer request, CancellationToken ct)
    {
        var sender = await actor.Get(ct);
        Guid? handoverId = null;
        if (request.Channel == "ExportFile")
        {
            if (string.IsNullOrEmpty(request.HandoverToken) || request.ContentStamp is null) throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
            try
            {
                handoverId = new Guid(HandoverProtection(sender.Id, code, request.ContentStamp.Value).Unprotect(Convert.FromBase64String(request.HandoverToken)));
            }
            catch (Exception e) when (e is CryptographicException or FormatException or ArgumentException)
            {
                throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
            }
        }
        return await service.SendToCustomer(sender, code, request, ct, handoverId);
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export(string code, [FromQuery] bool handover, CancellationToken ct)
    {
        var sender = await actor.Get(ct);
        var file = await service.Export(sender, code, ct);
        if (handover)
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-QTKD-Handover"] = Convert.ToBase64String(HandoverProtection(sender.Id, code, file.Stamp).Protect(Guid.NewGuid().ToByteArray()));
            Response.Headers["X-QTKD-Content-Stamp"] = file.Stamp.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", file.Name);
    }

    private IDataProtector HandoverProtection(Guid sender, string code, long stamp) =>
        protection.CreateProtector("PaymentHandover.v1", sender.ToString(), code.ToUpperInvariant(), stamp.ToString(System.Globalization.CultureInfo.InvariantCulture));

    [HttpPost("customer-response")]
    [RequireCsrf]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public async Task<PaymentReconcileView> CustomerResponse(string code, [FromForm] PaymentCustomerResponse request, IFormFile? file, CancellationToken ct)
    {
        await using var stream = file?.OpenReadStream();
        return await service.RecordCustomerResponse(await actor.Get(ct), code, request, stream, file?.FileName, file?.Length ?? 0, ct);
    }

    [HttpGet("customer-response/{id:guid}/document")]
    public async Task<IActionResult> Document(string code, Guid id, CancellationToken ct)
    {
        var (name, content) = await service.CustomerDocument(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", name);
    }

    [HttpPost("complete")]
    [RequireCsrf]
    public async Task<PaymentReconcileView> Complete(string code, PaymentReconcileComplete request, CancellationToken ct) =>
        await service.CompleteReconciliation(await actor.Get(ct), code, request, ct);
}
