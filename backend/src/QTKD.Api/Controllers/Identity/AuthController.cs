using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QTKD.Api.Authentication;
using QTKD.Api.Filters;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[IdentityValidation]
[Authorize]
[Route("api/v1/auth")]
[Tags("Authentication")]
public sealed class AuthController(IIdentityService identity) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue("sub")!);
    private Guid SessionId => Guid.Parse(User.FindFirstValue("sid")!);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost("login")]
    [AllowAnonymous]
    [RequireAuthCsrf]
    [EnableRateLimiting("auth")]
    [EndpointDescription("Returns an access JWT and sets the refresh cookie.")]
    [ProducesResponseType<AuthErrorResponse>(400)]
    [ProducesResponseType<AuthErrorResponse>(401)]
    [ProducesResponseType<AuthErrorResponse>(403)]
    [ProducesResponseType<AuthErrorResponse>(423)]
    [ProducesResponseType<AuthErrorResponse>(429)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public async Task<AuthResponse> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await identity.Login(request, Ip, Request.Headers.UserAgent.ToString(), ct);
        // Replacing the cookie in this browser ends only its previous session.
        var current = RefreshCookie.Get(Request);
        if (!string.IsNullOrEmpty(current)) await identity.Logout(current, null, false, ct);
        RefreshCookie.Set(HttpContext, result);
        return AuthResponse.From(result);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [RequireAuthCsrf]
    [EnableRateLimiting("auth")]
    [EndpointDescription("Rotates the current HttpOnly refresh cookie. A rejected session returns 401.")]
    [ProducesResponseType<AuthErrorResponse>(401)]
    [ProducesResponseType<AuthErrorResponse>(403)]
    [ProducesResponseType<AuthErrorResponse>(429)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public async Task<AuthResponse> Refresh(CancellationToken ct)
    {
        var result = await identity.Refresh(RefreshCookie.Get(Request) ?? "", ct);
        RefreshCookie.Set(HttpContext, result);
        return AuthResponse.From(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [RequireAuthCsrf]
    [EnableRateLimiting("auth")]
    [EndpointDescription("Revokes the session identified by the refresh cookie and clears the cookie.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<AuthErrorResponse>(403)]
    [ProducesResponseType<AuthErrorResponse>(429)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await identity.Logout(RefreshCookie.Get(Request), Ip, true, ct);
        RefreshCookie.Delete(Response);
        return NoContent();
    }

    [HttpGet("session")]
    [EndpointDescription("Reads the current user and session without extending idle time.")]
    [ProducesResponseType<AuthErrorResponse>(401)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public Task<SessionView> Session(CancellationToken ct) => identity.Session(UserId, SessionId, false, ct);

    [HttpPost("activity")]
    [EndpointDescription("Records user activity and returns the updated session.")]
    [ProducesResponseType<AuthErrorResponse>(401)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public Task<SessionView> Activity(CancellationToken ct) => identity.Session(UserId, SessionId, true, ct);

    [HttpPost("password/change")]
    [RequireAuthCsrf]
    [EnableRateLimiting("auth")]
    [EndpointDescription("Requires the current password, Bearer JWT and refresh cookie.")]
    [ProducesResponseType<AuthErrorResponse>(400)]
    [ProducesResponseType<AuthErrorResponse>(401)]
    [ProducesResponseType<AuthErrorResponse>(403)]
    [ProducesResponseType<AuthErrorResponse>(429)]
    [ProducesResponseType<AuthErrorResponse>(500)]
    public async Task<AuthResponse> ChangePassword(PasswordRequest request, CancellationToken ct)
    {
        var result = await identity.ChangePassword(UserId, SessionId, request, RefreshCookie.Get(Request), Ip, ct);
        RefreshCookie.Set(HttpContext, result);
        return AuthResponse.From(result);
    }
}
