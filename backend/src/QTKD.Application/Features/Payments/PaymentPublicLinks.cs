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
        new Uri(RequireBase(options), $"{SigningRoute}/public/{sessionId:D}/{token}").AbsoluteUri;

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
