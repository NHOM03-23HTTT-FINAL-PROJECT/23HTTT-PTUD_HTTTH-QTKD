using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QTKD.Api.Controllers.Signatures;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[AllowAnonymous]
[EnableRateLimiting("auth")]
[Route(PaymentPublicLinks.SigningRoute)]
public sealed class PublicPaymentSigningController(PaymentSigningService signing, SigningOptions options) : ControllerBase
{
    [HttpGet("public/{session:guid}/{token}")]
    public Task<IActionResult> Review(Guid session, string token, CancellationToken ct) =>
        Whiteboard(session, "customer", () => signing.Review(session, token, ct));

    [HttpGet("company/{session:guid}/{token}")]
    public Task<IActionResult> CompanyReview(Guid session, string token, CancellationToken ct) =>
        Whiteboard(session, "company", () => signing.CompanyReviewWithLink(session, token, ct));

    [HttpPost("company/{session:guid}/{token}/sign")]
    [RequestSizeLimit(450000)]
    public Task<PaymentSigningStatus> CompanySign(Guid session, string token, SignCanvasRequest request, CancellationToken ct)
    {
        RequireWhiteboardRequest();
        SigningValidator.Canvas(request.Canvas);
        return signing.CompanySignWithLink(session, token, ct);
    }

    [HttpPost("public/{session:guid}/{token}/sign")]
    [RequestSizeLimit(450000)]
    public Task<PaymentSigningStatus> CustomerSign(Guid session, string token, SignCanvasRequest request, CancellationToken ct)
    {
        RequireWhiteboardRequest();
        SigningValidator.Canvas(request.Canvas);
        return RecordCustomer(session, new(token, "Signed", null), "Succeeded", ct);
    }

    [HttpPost("public/{session:guid}/{token}/decline")]
    [RequestSizeLimit(4096)]
    public Task<PaymentSigningStatus> CustomerDecline(Guid session, string token, SigningReasonRequest request, CancellationToken ct)
    {
        RequireWhiteboardRequest();
        return RecordCustomer(session, new(token, "Declined", request.Reason), "Declined", ct);
    }

    private async Task<PaymentSigningStatus> RecordCustomer(Guid session, PaymentSigningCallback request, string expected, CancellationToken ct)
    {
        var result = await signing.Callback(session, request, ct);
        if (result.Status != expected) throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE", 409);
        return result;
    }

    private async Task<IActionResult> Whiteboard(Guid session, string party, Func<Task<PaymentSigningPreview>> review)
    {
        Protect();
        try
        {
            var preview = await review();
            var view = new PublicSigningView(session, preview.Document.Code, "Bảng thanh toán", party,
                party == "company" ? preview.CompanySigner : preview.CustomerSigner,
                "Signing", false, true, "{}", preview.ExpiresAt);
            var page = SigningWhiteboard.Render(view);
            // The shared renderer is contract-specific above the canvas. Supply the payment document in that slot.
            const string main = "<main>";
            const string panel = "<section class=\"panel\">";
            var start = page.IndexOf(main, StringComparison.Ordinal) + main.Length;
            var end = page.IndexOf(panel, StringComparison.Ordinal);
            if (start < main.Length || end < start)
                throw new InvalidOperationException("The signing whiteboard document slot is missing.");
            var content = """
                <p class="note">Ký mô phỏng trên bảng trắng. Đại diện công ty ký trước, khách hàng ký sau.</p>
                <style>.pay-sign-document .table{overflow-x:auto}.pay-sign-document table{min-width:740px}.pay-sign-document .totals{text-align:right}</style>
                <article class="doc pay-sign-document">
                """ + PaymentSigningHtml.RenderReviewDocument(preview) + "</article>";
            page = string.Concat(page.AsSpan(0, start), content, page.AsSpan(end));
            return Html(page.Replace("maxlength=\"1000\"", $"maxlength=\"{PaymentSigningService.MaxDeclineReasonLength}\"", StringComparison.Ordinal));
        }
        catch (BusinessException error) when (error.Status is 404 or 409)
        {
            return Unavailable(error.Status);
        }
    }

    private void RequireWhiteboardRequest()
    {
        Protect();
        if (Request.Headers["X-QTKD-Signing"] != "1" ||
            !PaymentPublicLinks.MatchesOrigin(options, Request.Headers.Origin.ToString()))
            throw new BusinessException("CSRF_REJECTED", 403);
    }

    [HttpPost("public/{session:guid}/{token}")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Submit(Guid session, string token, [FromForm] string result, [FromForm] string? reason, CancellationToken ct)
    {
        Protect();
        if (!PaymentPublicLinks.MatchesOrigin(options, Request.Headers.Origin.ToString()))
            return Unavailable(403);
        if (result is not ("Signed" or "Declined")) return BadRequest();
        PaymentSigningStatus outcome;
        try { outcome = await signing.Callback(session, new(token, result, reason), ct); }
        catch (BusinessException error) when (error.Status is 404 or 409) { return Unavailable(error.Status); }
        catch (BusinessException error) when (error.Code == "INVALID_SIGNING_RESULT")
        {
            Response.StatusCode = 422;
            return Html(PaymentSigningHtml.Message("Chưa ghi nhận kết quả", "Mở lại liên kết trong email và nhập lý do từ chối hợp lệ."));
        }
        var message = outcome.Status switch
        {
            "Succeeded" => "Đã ghi nhận kết quả ký bảng thanh toán.",
            "Declined" => "Đã ghi nhận từ chối ký.",
            _ => "Phiên ký đã kết thúc."
        };
        return Html(PaymentSigningHtml.Message(message, "Bạn có thể đóng trang này."));
    }

    private ContentResult Html(string page) => Content(page, "text/html; charset=utf-8");

    private ContentResult Unavailable(int status)
    {
        Response.StatusCode = status;
        return Html(PaymentSigningHtml.Message("Liên kết ký không khả dụng",
            "Liên kết có thể đã hết hạn hoặc phiên ký đã đóng. Vui lòng dùng email mời ký mới nhất hoặc liên hệ người phụ trách."));
    }

    [HttpPost("{session:guid}/callback")]
    [RequestSizeLimit(4096)]
    public Task<PaymentSigningStatus> Callback(Guid session, PaymentSigningCallback result, CancellationToken ct)
    {
        Protect();
        return signing.Callback(session, result, ct);
    }

    private void Protect()
    {
        Response.Headers.CacheControl = "no-store";
        // Send only the origin for the same-origin form POST, never its token path.
        Response.Headers["Referrer-Policy"] = "strict-origin";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; connect-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        Response.Headers.XContentTypeOptions = "nosniff";
    }
}
