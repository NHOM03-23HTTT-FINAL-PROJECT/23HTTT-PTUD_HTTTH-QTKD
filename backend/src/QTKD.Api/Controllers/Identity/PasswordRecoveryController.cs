using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QTKD.Api.Authentication;
using QTKD.Api.Filters;
using QTKD.Application.Features.Identity;
using QTKD.Infrastructure.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[IdentityValidation]
[AllowAnonymous]
[RequireAuthCsrf]
[EnableRateLimiting("password-recovery")]
[Route("api/v1/auth/password/recovery")]
[Tags("Authentication")]
[ProducesResponseType<AuthErrorResponse>(400)]
[ProducesResponseType<AuthErrorResponse>(403)]
[ProducesResponseType<AuthErrorResponse>(429)]
[ProducesResponseType<AuthErrorResponse>(500)]
public sealed class PasswordRecoveryController(PasswordRecoveryQueue queue, PasswordRecoveryService recovery) : ControllerBase
{
    [HttpPost("send")]
    [EndpointDescription("Accepts a request to email an OTP. The response is independent of whether the account exists.")]
    [ProducesResponseType<OtpDispatch>(202)]
    [ProducesResponseType<AuthErrorResponse>(503)]
    public IActionResult Send(SendOtpRequest request) => Accepted(queue.Request(request));

    [HttpPost("verify")]
    [EndpointDescription("Exchanges a single-use OTP for a reset token.")]
    public async Task<VerifyOtpResult> Verify(VerifyOtpRequest request, CancellationToken ct)
    {
        var started = TimeProvider.System.GetTimestamp();
        try
        {
            return await recovery.Verify(request, ct);
        }
        catch (IdentityFailure error) when (error.Code == "INVALID_CODE")
        {
            // Failed lookups and failed attempts should have a comparable response time.
            var remaining = TimeSpan.FromMilliseconds(300) - TimeProvider.System.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero) await Task.Delay(remaining, ct);
            throw;
        }
    }

    [HttpPost("reset")]
    [EndpointDescription("Consumes a reset token and revokes all account sessions.")]
    public Task<ResetPasswordResult> Reset(ResetPasswordRequest request, CancellationToken ct) =>
        recovery.Reset(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
}
