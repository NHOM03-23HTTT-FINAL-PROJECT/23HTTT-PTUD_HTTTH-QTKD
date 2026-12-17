using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Payments;

public static class PaymentPublicLinks
{
    public const string SigningRoute = "api/v1/payment-signing";
    public const string FiguresRoute = "api/v1/payment-responses/public";

    public static Uri RequireBase(SigningOptions? options) =>
        PublicBase(options) ?? throw new BusinessException("SIGNING_PUBLIC_URL_NOT_CONFIGURED", 503);

    public static string Invitation(SigningOptions options, Guid sessionId, string token) =>
        new Uri(RequireBase(options), CustomerPath(sessionId, token)).AbsoluteUri;

    public static string CustomerPath(Guid sessionId, string token)
    {
        var bytes = Convert.FromHexString(sessionId.ToString("N")).Concat(Convert.FromHexString(token)).ToArray();
        var key = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"ky/bang-thanh-toan/{key}";
    }

    public static (Guid SessionId, string Token) ReadCustomerPath(string key)
    {
        if (key.Length != 64) throw new BusinessException("NOT_FOUND", 404);
        try
        {
            var bytes = Convert.FromBase64String(key.Replace('-', '+').Replace('_', '/'));
            if (bytes.Length != 48) throw new FormatException();
            return (Guid.ParseExact(Convert.ToHexString(bytes.AsSpan(0, 16)), "N"), Convert.ToHexString(bytes.AsSpan(16)));
        }
        catch (FormatException) { throw new BusinessException("NOT_FOUND", 404); }
    }

    public static string Company(SigningOptions options, Guid sessionId, string token) =>
        new Uri(RequireBase(options), $"{SigningRoute}/company/{sessionId:D}/{token}").AbsoluteUri;

    public static ResponseLink Figures(SigningOptions? options, Guid sendId, DateTime now)
    {
        var configured = new SigningOptions
        {
            PublicBaseUrl = RequireBase(options).AbsoluteUri,
            LinkLifetimeHours = Math.Clamp(options!.LinkLifetimeHours, 1, 720)
        };
        return ResponseLinks.Create(configured, FiguresRoute, sendId, now)!;
    }

    public static bool MatchesOrigin(SigningOptions options, string origin) =>
        PublicBase(options) is { } configured &&
        Uri.TryCreate(origin, UriKind.Absolute, out var request) &&
        string.Equals(configured.GetLeftPart(UriPartial.Authority), request.AbsoluteUri.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);

    private static Uri? PublicBase(SigningOptions? options)
    {
        if (!Uri.TryCreate(options?.PublicBaseUrl?.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") || uri.Host.Length == 0 ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return null;

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + '/', UriKind.Absolute);
    }
}
