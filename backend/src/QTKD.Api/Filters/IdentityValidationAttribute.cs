using Microsoft.AspNetCore.Mvc.Filters;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Filters;

[AttributeUsage(AttributeTargets.Class)]
internal sealed class IdentityValidationAttribute : Attribute, IActionFilter, IOrderedFilter
{
    // Use Identity's error envelope before MVC's automatic model-state response.
    public int Order => -2100;

    public void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.ModelState.IsValid) throw new IdentityFailure(400, "VALIDATION");
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
