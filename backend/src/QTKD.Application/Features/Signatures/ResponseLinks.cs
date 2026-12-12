using System.Security.Cryptography;
using System.Text;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Signatures;

/// <summary>A private answer link for a customer. Only the token hash is stored.</summary>
public sealed record ResponseLink(string Url, string TokenHash, DateTime ExpiresAt);

/// <summary>Tokens are the send id plus a secret: 32 + 64 characters.</summary>
public static class ResponseLinks
{
    private const int TokenLength = 96;

    public static ResponseLink? Create(SigningOptions? links, string route, Guid sendId, DateTime now)
    {
        if (links == null) return null;
        if (!Uri.TryCreate(links.PublicBaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            throw new BusinessException("SIGNING_NOT_CONFIGURED", 503);
        var token = sendId.ToString("N").ToUpperInvariant() + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return new($"{links.PublicBaseUrl.TrimEnd('/')}/{route}/{token}", Hash(token), now.AddHours(links.LinkLifetimeHours));
    }

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static bool TryParse(string token, out Guid sendId)
    {
        sendId = default;
        return token.Length == TokenLength && Guid.TryParseExact(token[..32], "N", out sendId);
    }

    public static bool Matches(string token, string? storedHash) =>
        storedHash != null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(storedHash), Encoding.ASCII.GetBytes(Hash(token)));
}
