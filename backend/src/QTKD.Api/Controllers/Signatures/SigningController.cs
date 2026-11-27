using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Signatures;
using QTKD.Infrastructure.Signatures;

namespace QTKD.Api.Controllers.Signatures;

[ApiController]
[Route("api/v1/contracts/{code}/signing-sessions")]
[Authorize(Policy = "contracts.view")]
public sealed class SigningController(SigningService service, ICurrentActor actor, IOptions<SigningMailOptions> mail) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<SigningSummary>> List(string code, CancellationToken ct) => await service.List(await actor.Get(ct), code, ct);

    [HttpGet("progress")]
    public async Task<SigningProgress> Progress(string code, CancellationToken ct) =>
        await service.Progress(await actor.Get(ct), code, ct);

    [HttpGet("{id:guid}/signed-file")]
    public async Task<IActionResult> SignedFile(string code, Guid id, CancellationToken ct)
    {
        var (file, content) = await service.DownloadSigned(await actor.Get(ct), code, id, ct);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, "application/octet-stream", file.Name);
    }

    [HttpGet("company-signers")]
    [Authorize(Policy = "contracts.create")]
    public async Task<IReadOnlyList<SigningCandidate>> Candidates(string code, CancellationToken ct) => await service.Candidates(await actor.Get(ct), code, ct);

    [HttpGet("form-options")]
    [Authorize(Policy = "contracts.create")]
    public async Task<SigningFormOptions> Options(string code, CancellationToken ct) => await service.FormOptions(await actor.Get(ct), code, ct);

    [HttpPost]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<SigningSummary> Start(string code, StartSigningRequest request, CancellationToken ct)
    {
        var current = await actor.Get(ct);
        if (!mail.Value.IsConfigured()) throw new QTKD.Domain.Contracts.BusinessException("SIGNING_MAIL_NOT_CONFIGURED", 503);
        return await service.Start(current, code, request, Request.Headers["Idempotency-Key"].ToString(), ct);
    }

    [HttpPost("{id:guid}/retry")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<SigningSummary> Retry(string code, Guid id, CancellationToken ct) => await service.Retry(await actor.Get(ct), code, id, ct);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = "contracts.create")]
    [RequireCsrf]
    public async Task<SigningSummary> Cancel(string code, Guid id, SigningReasonRequest request, CancellationToken ct) =>
        await service.Cancel(await actor.Get(ct), code, id, request, ct);
}

[ApiController]
[Route("api/v1/signing/public/{token}")]
[AllowAnonymous]
public sealed class PublicSigningController(SigningService service, SigningOptions options) : ControllerBase
{
    private void Headers()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["X-Frame-Options"] = "DENY";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    }

    [HttpGet]
    public async Task<ContentResult> Page(string token, CancellationToken ct)
    {
        Headers();
        try { return Content(SigningWhiteboard.Render(await service.PublicView(token, ct)), "text/html; charset=utf-8"); }
        catch (QTKD.Domain.Contracts.BusinessException error) when (error.Status is 403 or 404 or 409 or 410)
        {
            Response.StatusCode = error.Status;
            return Content(SigningWhiteboard.Unavailable(error.Status == 410), "text/html; charset=utf-8");
        }
    }

    [HttpGet("data")]
    public async Task<PublicSigningView> Data(string token, CancellationToken ct)
    {
        Headers();
        return await service.PublicView(token, ct);
    }

    [HttpPost("sign")]
    [RequestSizeLimit(450000)]
    public async Task<PublicSigningView> Sign(string token, SignCanvasRequest request, CancellationToken ct)
    {
        Headers();
        // This is a bearer-link operation, with no authenticated cookie. A non-simple custom header
        // and the configured public origin prevent cross-site form submission to a leaked URL.
        if (Request.Headers["X-QTKD-Signing"] != "1" ||
            !Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var expected) ||
            !Uri.TryCreate(Request.Headers.Origin.ToString(), UriKind.Absolute, out var actual) ||
            !string.Equals(expected.GetLeftPart(UriPartial.Authority), actual.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            return await Reject();
        return await service.Sign(token, request, ct);
    }

    [HttpPost("decline")]
    [RequestSizeLimit(16000)]
    public async Task<PublicSigningView> Decline(string token, SigningReasonRequest request, CancellationToken ct)
    {
        Headers();
        if (Request.Headers["X-QTKD-Signing"] != "1" ||
            !Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var expected) ||
            !Uri.TryCreate(Request.Headers.Origin.ToString(), UriKind.Absolute, out var actual) ||
            !string.Equals(expected.GetLeftPart(UriPartial.Authority), actual.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            return await Reject();
        return await service.Decline(token, request, ct);
    }

    private static Task<PublicSigningView> Reject() => throw new QTKD.Domain.Contracts.BusinessException("CSRF_REJECTED", 403);
}
