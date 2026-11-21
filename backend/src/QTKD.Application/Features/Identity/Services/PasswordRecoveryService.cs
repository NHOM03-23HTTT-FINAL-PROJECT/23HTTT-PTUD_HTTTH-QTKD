using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Identity;

public sealed class PasswordRecoveryService(IIdentityRepository repository, IPasswordHasher<UserAccount> passwords,
    IOptionsMonitor<TokenOptions> tokens, TimeProvider clock)
{
    public static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan SendWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromMinutes(10);
    private const int MaxSends = 4;
    private const int MaxAttempts = 5;
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<RecoveryEmail?> Issue(string identifier, DateTime requestedAt, CancellationToken ct)
    {
        var id = await repository.FindUserId(identifier, ct);
        if (id is null) return null;

        await using var transaction = await repository.BeginTransaction(ct);
        var user = await LoadLockedUser(id.Value, ct);
        if (user is null || user.Status == UserStatus.Disabled) return null;

        var now = Now;
        var recent = await repository.FindRecentOtps(id.Value, now - SendWindow, MaxAttempts, now, MaxSends, ct);
        if (recent.Count >= MaxSends || recent.Any(x => x.SentAt > now - ResendCooldown
            || x.FailedCount >= MaxAttempts && x.ExpiresAt > now)) return null;

        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var otp = new PasswordOtp { OtpId = Guid.NewGuid(), UserId = user.UserId, SentAt = requestedAt, ExpiresAt = requestedAt + OtpLifetime };
        otp.OtpHash = HashOtp(otp.OtpId, code);
        await repository.InvalidatePasswordRecovery(user.UserId, ct);
        repository.AddOtp(otp);
        await repository.SaveChanges(ct);
        await transaction.CommitAsync(ct);
        return new(user.CompanyEmail, code);
    }

    public async Task<VerifyOtpResult> Verify(VerifyOtpRequest request, CancellationToken ct)
    {
        var identifier = NormalizeIdentifier(request.Identifier);
        if (request.Code is not { Length: 6 } code || !code.All(char.IsAsciiDigit)) throw InvalidCode();
        var id = await repository.FindUserId(identifier, ct) ?? throw InvalidCode();

        await using var transaction = await repository.BeginTransaction(ct);
        var user = await LoadLockedUser(id, ct);
        if (user is null || user.Status == UserStatus.Disabled) throw InvalidCode();
        var otp = await repository.FindPendingOtp(id, ct);
        if (otp is null || otp.ExpiresAt <= Now || otp.FailedCount >= MaxAttempts) throw InvalidCode();

        if (!Matches(otp.OtpHash, HashOtp(otp.OtpId, code)))
        {
            if (++otp.FailedCount == MaxAttempts)
            {
                otp.IsUsed = true;
                otp.OtpHash = "";
                otp.ExpiresAt = Now + SendWindow;
            }
            await repository.SaveChanges(ct);
            await transaction.CommitAsync(ct);
            throw InvalidCode();
        }

        var resetToken = $"{otp.OtpId:N}.{SessionTokens.NewRefresh()}";
        otp.IsUsed = true;
        otp.OtpHash = HashReset(resetToken);
        otp.ExpiresAt = Now + ResetLifetime;
        await repository.SaveChanges(ct);
        await transaction.CommitAsync(ct);
        return new(resetToken, user.CompanyEmail);
    }

    public async Task<ResetPasswordResult> Reset(ResetPasswordRequest request, string? ip, CancellationToken ct)
    {
        if (request.ResetToken is not { Length: 97 } token || token[32] != '.'
            || !Guid.TryParseExact(token[..32], "N", out var otpId) || !token[33..].All(Uri.IsHexDigit)) throw InvalidToken();
        var id = await repository.FindOtpUserId(otpId, ct)
            ?? throw InvalidToken();

        await using var transaction = await repository.BeginTransaction(ct);
        var user = await LoadLockedUser(id, ct);
        var otp = await repository.FindOtp(otpId, ct);
        if (user is null || user.Status == UserStatus.Disabled || otp is null || !otp.IsUsed || otp.ExpiresAt <= Now
            || !Matches(otp.OtpHash, HashReset(token))) throw InvalidToken();

        IdentityService.ValidatePassword(request.NewPassword);
        var password = request.NewPassword!;
        if (passwords.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed)
            throw new IdentityFailure(400, "SAME_AS_CURRENT");

        user.PasswordHash = passwords.HashPassword(user, password);
        user.PasswordChangedAt = Now;
        user.MustChangePassword = false;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.Status = UserStatus.Active;
        await repository.InvalidatePasswordRecovery(id, ct);
        await repository.RevokeSessions(id, "password-changed", ct);
        repository.AddUserAudit("PASSWORD_RESET", id, ip, Now);
        await repository.SaveChanges(ct);
        await transaction.CommitAsync(ct);
        return new(user.Username);
    }

    public static string NormalizeIdentifier(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 254) throw new IdentityFailure(400, "VALIDATION");
        return identifier.Trim().ToLowerInvariant();
    }

    private async Task<UserAccount?> LoadLockedUser(Guid id, CancellationToken ct)
    {
        await repository.LockUser(id, ct);
        return await repository.FindUser(id, ct, tracked: true);
    }

    private string HashOtp(Guid id, string code) => "otp:" + Convert.ToHexString(HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(tokens.CurrentValue.SigningKey), Encoding.UTF8.GetBytes($"qtkd/password-otp/{id:N}/{code}")));

    private static string HashReset(string token) => "reset:" + SessionTokens.Hash(token);
    private static bool Matches(string stored, string expected) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(expected));

    private static IdentityFailure InvalidCode() => new(400, "INVALID_CODE");
    private static IdentityFailure InvalidToken() => new(400, "TOKEN_EXPIRED");
}
