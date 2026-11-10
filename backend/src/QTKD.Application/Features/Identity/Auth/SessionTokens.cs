using System.Security.Cryptography;
using System.Text;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Identity;

public interface IAccessTokenIssuer
{
    (string Token, DateTime ExpiresAt) Issue(UserAccount user, LoginSession session);
}

internal static class SessionTokens
{
    public static string NewRefresh() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static string NewSessionToken() => NewRefresh() + "." + NewRefresh();
    public static bool IsSessionToken(string? token) => token is { Length: 129 } && token[64] == '.'
        && token[..64].All(Uri.IsHexDigit) && token[65..].All(Uri.IsHexDigit);
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
