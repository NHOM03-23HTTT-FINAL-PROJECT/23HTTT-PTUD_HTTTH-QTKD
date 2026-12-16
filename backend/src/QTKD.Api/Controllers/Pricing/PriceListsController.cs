using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authorization;
using QTKD.Domain.Contracts;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;
using QTKD.Application.Features.Signatures;

namespace QTKD.Api.Controllers.Pricing;

/// <summary>SYS-PRC-01 – Lập bảng giá dự thảo; SYS-PRC-02 – Gửi bảng giá và ghi nhận xác nhận của khách hàng. Reuses the contract permissions: no price-specific permission exists yet.</summary>
[ApiController]
[Authorize]
[Route("api/v1")]
public sealed class PriceListsController(PriceListService service, PriceConfirmationService confirmation, ICurrentActor actor, IDataProtectionProvider protection) : ControllerBase
{
    [HttpGet("contracts/{contractCode}/price-list-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<object> Options(string contractCode, CancellationToken ct) => await service.Options(await actor.Get(ct), contractCode, ct);

    [HttpPost("contracts/{contractCode}/price-lists")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Create(string contractCode, CreatePriceList request, CancellationToken ct) =>
        await service.Create(await actor.Get(ct), contractCode, request, ct);

    [HttpGet("appendices/{appendixCode}/price-list-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<object> AppendixOptions(string appendixCode, CancellationToken ct) => await service.AppendixOptions(await actor.Get(ct), appendixCode, ct);

    [HttpPost("appendices/{appendixCode}/price-lists")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> CreateForAppendix(string appendixCode, CreateAppendixPriceList request, CancellationToken ct) =>
        await service.CreateForAppendix(await actor.Get(ct), appendixCode, request, ct);

    [HttpGet("price-lists")]
    public async Task<object> List(CancellationToken ct, [FromQuery] string? contractCode = null) =>
        await confirmation.List(await actor.Get(ct), ct, contractCode);

    [HttpGet("price-lists/{code}")]
    public async Task<object> Get(string code, CancellationToken ct) => await confirmation.Get(await actor.Get(ct), code, ct);

    [HttpGet("price-lists/{code}/signed-contract")]
    [Authorize(Policy = "prices.view")]
    public async Task<IActionResult> SignedContract(string code, [FromServices] SigningService signing, CancellationToken ct)
    {
        var (file, content) = await signing.DownloadSignedWithPrice(await actor.Get(ct), code, ct);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", file.Name);
    }

    [HttpPut("price-lists/{code}")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Update(string code, UpdatePriceList request, CancellationToken ct)
    {
        var editor = await actor.Get(ct);
        var needsResend = await service.Update(editor, code, request, ct);
        return new { needsResend, detail = await confirmation.Get(editor, code, ct) };
    }

    [HttpPost("price-lists/{code}/cancel")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Cancel(string code, CancelPriceList request, CancellationToken ct)
    {
        var canceller = await actor.Get(ct);
        var customerNotified = await service.Cancel(canceller, code, request, ct);
        return new { customerNotified, detail = await confirmation.Get(canceller, code, ct) };
    }

    [HttpPost("price-lists/{code}/sends")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<object> Send(string code, SendPriceList request, CancellationToken ct)
    {
        var sender = await actor.Get(ct);
        Guid? handoverId = null;
        if (request.Channel == "ExportFile")
        {
            if (string.IsNullOrEmpty(request.HandoverToken) || request.ContentVersion == null)
                throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
            try
            {
                handoverId = new Guid(HandoverProtection(sender.Id, code, request.ContentVersion.Value)
                    .Unprotect(Convert.FromBase64String(request.HandoverToken)));
            }
            catch (Exception e) when (e is CryptographicException or FormatException or ArgumentException)
            {
                throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
            }
        }
        return await confirmation.Send(sender, code, request, ct, handoverId);
    }

    private IDataProtector HandoverProtection(Guid sender, string code, int version) =>
        protection.CreateProtector("PriceListHandover.v1", sender.ToString(), code.ToUpperInvariant(), version.ToString(System.Globalization.CultureInfo.InvariantCulture));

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
    [Authorize(Policy = "contracts.view")]
    public async Task<IActionResult> Document(string code, Guid id, CancellationToken ct)
    {
        var (name, content) = await confirmation.Document(await actor.Get(ct), code, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", name);
    }

    [HttpGet("price-lists/{code}/export")]
    [Authorize(Policy = "contracts.view")]
    public async Task<IActionResult> Export(string code, [FromQuery] string format, [FromQuery] int? version, [FromQuery] bool handover, CancellationToken ct)
    {
        var sender = await actor.Get(ct);
        var file = await confirmation.Export(sender, code, format ?? "", ct, version);
        if (handover)
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-QTKD-Handover"] = Convert.ToBase64String(HandoverProtection(sender.Id, code, file.Version).Protect(Guid.NewGuid().ToByteArray()));
        }
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.Name);
    }
}
