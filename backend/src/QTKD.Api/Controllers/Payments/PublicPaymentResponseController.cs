using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Payments;

/// <summary>The customer's side of a statement figures email: no login, the private link is the credential.</summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting("auth")]
[Route("api/v1/payment-responses/public/{token}")]
public sealed class PublicPaymentResponseController(PaymentService service, SigningOptions options) : ControllerBase
{
    private void Headers()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["X-Frame-Options"] = "DENY";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    }

    [HttpGet]
    public async Task<ContentResult> Page(string token, CancellationToken ct)
    {
        Headers();
        try { return Content(PaymentResponsePage.Render(await service.PublicView(token, ct)), "text/html; charset=utf-8"); }
        catch (BusinessException error) when (error.Status is 404 or 410)
        {
            Response.StatusCode = error.Status;
            return Content(PaymentResponsePage.Unavailable(), "text/html; charset=utf-8");
        }
    }

    [HttpPost]
    [RequestSizeLimit(16000)]
    public async Task<IActionResult> Respond(string token, PublicPaymentAnswer answer, CancellationToken ct)
    {
        Headers();
        // A non-simple header and the public origin stop cross-site submission to a leaked link.
        if (Request.Headers["X-QTKD-Payment"] != "1" ||
            !Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var expected) ||
            !Uri.TryCreate(Request.Headers.Origin.ToString(), UriKind.Absolute, out var actual) ||
            !string.Equals(expected.GetLeftPart(UriPartial.Authority), actual.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            throw new BusinessException("CSRF_REJECTED", 403);
        var view = await service.PublicRespond(token, answer, ct);
        return Ok(new { view.Result });
    }
}
