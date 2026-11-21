using Microsoft.AspNetCore.Mvc.Filters;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Filters;

// Auth clients historically allow a Referer fallback and requests without browser origin headers.
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
internal sealed class RequireAuthCsrfAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.Headers["X-QTKD-CSRF"] != "1") throw new IdentityFailure(403, "CSRF_REJECTED");

        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin) && Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var referer))
            origin = referer.GetLeftPart(UriPartial.Authority);

        var origins = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()
            .GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (!string.IsNullOrEmpty(origin) && !origins.Contains(origin, StringComparer.OrdinalIgnoreCase))
            throw new IdentityFailure(403, "CSRF_REJECTED");
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
