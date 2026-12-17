using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using QTKD.Api.Authentication;
using QTKD.Api.Controllers.Signatures;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Identity;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;

namespace QTKD.Api.Controllers.Payments;

[ApiController]
[Authorize(Policy = "payments.view")]
public sealed class PaymentApprovalSigningController(
    PaymentService payments,
    PaymentApprovalService approvals,
    ICurrentActor currentActor,
    IIdentityService identity,
    IIdentityRepository accounts,
    IDataProtectionProvider protection,
    TimeProvider clock) : ControllerBase
{
    private const string SigningRoute = "api/v1/payment-approval-signing";
    private readonly ITimeLimitedDataProtector links =
        protection.CreateProtector("QTKD.Payments.ApprovalSigning").ToTimeLimitedDataProtector();

    [HttpPost("api/v1/payments/{code}/sign-approval")]
    [Authorize(Policy = "approvals.approve")]
    [RequireCsrf]
    public async Task<SigningInboxLink> Open(string code, PaymentApprovalSignRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
    {
        var origin = Request.Headers.Origin.ToString();
        if (string.IsNullOrWhiteSpace(origin))
            throw new BusinessException("CSRF_REJECTED", 403);
        var reviewer = await currentActor.Get(ct);
        var comment = request.Comment?.Trim();
        if (string.IsNullOrEmpty(comment) || comment.Length > 2000)
            throw new BusinessException("VALIDATION", 422, new { message = "Nhập nhận xét phê duyệt, tối đa 2.000 ký tự." });
        if (!Guid.TryParse(User.FindFirstValue("sid"), out var sessionId))
            throw new BusinessException("UNAUTHORIZED", 401);

        await RequireBrowserSession(reviewer.Id, sessionId, ct);
        var payment = await payments.Get(reviewer, code, ct);
        RequireSignStep(payment, request.RoundId, request.StepId, request.BaseVersion);
        var ticket = new SignTicket(payment.Code, reviewer.Id, sessionId, request.RoundId, request.StepId,
            request.BaseVersion, PaymentApprovalService.RequireIdempotencyKey(key), origin);
        var expiresAt = clock.GetUtcNow().AddMinutes(10);
        // UTF-16 keeps the protected URL within HTTP request-line limits for a 2,000-character comment.
        var payload = Encoding.Unicode.GetBytes(JsonSerializer.Serialize(ticket) + "\n" + comment);
        var token = WebEncoders.Base64UrlEncode(links.Protect(payload, expiresAt));
        Response.Headers.CacheControl = "no-store";
        return new($"{Request.PathBase}/{SigningRoute}/{token}");
    }

    [HttpGet(SigningRoute + "/{token}")]
    [AllowAnonymous]
    public async Task<ContentResult> Page(string token, CancellationToken ct)
    {
        ProtectPage();
        try
        {
            var (ticket, _, expiresAt) = ReadTicket(token);
            var reviewer = await Reviewer(ticket, ct);
            var payment = await payments.Get(reviewer, ticket.Code, ct);
            var round = RequireSignStep(payment, ticket.RoundId, ticket.StepId, ticket.Version);
            var view = new PublicSigningView(ticket.StepId, payment.Code, "Ký duyệt bảng thanh toán", "company",
                reviewer.Name, "Signing", false, true, "{}", expiresAt.UtcDateTime);
            var document = $$"""
                <style>.pay-sign-document .table{overflow-x:auto}.pay-sign-document table{min-width:740px}.pay-sign-document .totals{text-align:right}</style>
                <article class="doc pay-sign-document">{{PaymentSigningHtml.RenderApprovalDocument(payment, round)}}</article>
                """;
            return Content(SigningWhiteboard.Render(view, customDocumentHtml: document,
                signingNote: "Đối chiếu nội dung bảng thanh toán rồi ký duyệt đại diện công ty."), "text/html; charset=utf-8");
        }
        catch (BusinessException error) when (error.Status is 401 or 403 or 404 or 409 or 410)
        {
            Response.StatusCode = error.Status;
            return Content(SigningWhiteboard.Unavailable(error.Status == 410), "text/html; charset=utf-8");
        }
    }

    [HttpPost(SigningRoute + "/{token}/sign")]
    [AllowAnonymous]
    [RequestSizeLimit(450000)]
    public async Task<PaymentDecisionOutcome> Sign(string token, SignCanvasRequest request, CancellationToken ct)
    {
        ProtectPage();
        var (ticket, comment, _) = ReadTicket(token);
        if (Request.Headers["X-QTKD-Signing"] != "1" || Request.Headers.Origin != ticket.Origin)
            throw new BusinessException("CSRF_REJECTED", 403);

        var reviewer = await Reviewer(ticket, ct);
        var canvas = SigningValidator.Canvas(request.Canvas);
        return await approvals.Decide(reviewer, ticket.Code,
            new(ticket.RoundId, ticket.StepId, ticket.Version, "approve", comment, SignatureCanvas: canvas), ticket.Key, ct);
    }

    private static PaymentApprovalRoundView RequireSignStep(PaymentDetail payment, Guid roundId, Guid stepId, int version)
    {
        if (payment.Version != version ||
            payment.Approval is not { CanApprove: true, CurrentStepRequiresSignature: true } progress ||
            progress.CurrentRoundId != roundId || progress.CurrentStepId != stepId ||
            progress.Rounds.FirstOrDefault() is not { } round || round.Id != roundId)
            throw new BusinessException("PAYMENT_BOARD_SIGNATURE_UNAVAILABLE", 409);
        return round;
    }

    private (SignTicket Ticket, string Comment, DateTimeOffset ExpiresAt) ReadTicket(string token)
    {
        if (token.Length > 7500)
            throw new BusinessException("NOT_FOUND", 404);
        try
        {
            var input = Encoding.Unicode.GetString(links.Unprotect(WebEncoders.Base64UrlDecode(token), out var expiresAt));
            var parts = input.Split('\n', 2);
            return (JsonSerializer.Deserialize<SignTicket>(parts[0])!, parts[1], expiresAt);
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            throw new BusinessException("PAYMENT_BOARD_SIGNATURE_UNAVAILABLE", 410);
        }
    }

    private async Task<Actor> Reviewer(SignTicket ticket, CancellationToken ct)
    {
        var session = await RequireBrowserSession(ticket.SignerId, ticket.SessionId, ct);

        if (session.User.MustChangePassword || session.User.Department != "BGD" ||
            !session.User.Permissions.Contains("approvals.approve") || !session.User.Permissions.Contains("payments.view") ||
            await accounts.FindUser(ticket.SignerId, ct) is not { Status: UserStatus.Active, Role: UserRole.BoardMember or UserRole.BoardChair } account)
            throw new BusinessException("FORBIDDEN", 403);
        return new(account.UserId, account.Role.ToString(), account.DepartmentId, account.FullName);
    }

    private async Task<SessionView> RequireBrowserSession(Guid signerId, Guid sessionId, CancellationToken ct)
    {
        // The shared whiteboard uses same-origin requests. The ticket alone does not authenticate its holder.
        try { return await identity.SessionFromRefreshCookie(signerId, sessionId, RefreshCookie.Get(Request), ct); }
        catch (IdentityFailure error) when (error.Status == 401) { throw new BusinessException("SESSION_ENDED", 401); }
    }

    private void ProtectPage()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "strict-origin";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers["X-Frame-Options"] = "DENY";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    }

    private sealed record SignTicket(string Code, Guid SignerId, Guid SessionId, Guid RoundId, Guid StepId,
        int Version, string Key, string Origin);
}

public sealed record PaymentApprovalSignRequest(Guid RoundId, Guid StepId, int BaseVersion, string? Comment);
