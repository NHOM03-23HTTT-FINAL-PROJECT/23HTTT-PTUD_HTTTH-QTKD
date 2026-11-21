using QTKD.Application.Features.Identity;

namespace QTKD.Api.Authentication;

internal static class RefreshCookie
{
    private const string SecureName = "__Host-qtkd-refresh";
    private const string LocalName = "qtkd-refresh";

    public static string? Get(HttpRequest request) => request.Cookies[LocalName] ?? request.Cookies[SecureName];

    public static void Set(HttpContext context, AuthResult result)
    {
        var secure = IsClientHttps(context.Request);
        var options = Options(secure);
        if (result.Remember)
            options.Expires = new DateTimeOffset(DateTime.SpecifyKind(result.ExpiresAt, DateTimeKind.Utc));
        context.Response.Cookies.Append(secure ? SecureName : LocalName, result.RefreshToken, options);
    }

    public static void Delete(HttpResponse response)
    {
        response.Cookies.Delete(SecureName, Options(true));
        response.Cookies.Delete(LocalName, Options(false));
    }

    private static CookieOptions Options(bool secure) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = secure ? SameSiteMode.Strict : SameSiteMode.Lax,
        Path = "/"
    };

    private static bool IsClientHttps(HttpRequest request)
    {
        var proto = request.Headers["X-Forwarded-Proto"].ToString();
        if (!string.IsNullOrEmpty(proto)) return proto.Equals("https", StringComparison.OrdinalIgnoreCase);
        var origin = request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin)) return origin.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
        var referer = request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer)) return referer.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
        return request.IsHttps;
    }
}
