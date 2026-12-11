using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Features.Payments;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[AllowAnonymous]
[Route("api/v1/payment-signing")]
public sealed class PublicPaymentSigningController(PaymentSigningService signing) : ControllerBase
{
    [HttpGet("public/{session:guid}/{token}")]
    public async Task<IActionResult> Review(Guid session, string token, CancellationToken ct)
    {
        Protect();
        var doc = await signing.Review(session, token, ct);
        return Content(PaymentSigningHtml.Render(doc) + """
            <form method="post" autocomplete="off">
              <label for="reason">Lý do nếu từ chối ký</label>
              <input name="reason" id="reason" maxlength="400">
              <button name="result" value="Signed">Xác nhận ký mô phỏng</button>
              <button name="result" value="Declined">Từ chối ký</button>
            </form></body></html>
            """, "text/html; charset=utf-8");
    }

    [HttpPost("public/{session:guid}/{token}")]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Submit(Guid session, string token, [FromForm] string result, [FromForm] string? reason, CancellationToken ct)
    {
        Protect();
        if (result is not ("Signed" or "Declined")) return BadRequest();
        var outcome = await signing.Callback(session, new(token, result, reason), ct);
        var message = outcome.Status switch
        {
            "Succeeded" => "Đã ghi nhận kết quả ký bảng thanh toán.",
            "Declined" => "Đã ghi nhận từ chối ký.",
            _ => "Phiên ký đã kết thúc."
        };
        return Content(message, "text/plain; charset=utf-8");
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
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        Response.Headers.XContentTypeOptions = "nosniff";
    }
}
