using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[IdentityValidation]
[Authorize(Policy = "roles.manage")]
[Route("api/v1/roles")]
public sealed class RolesController(IIdentityService identity) : ControllerBase
{
    [HttpGet]
    public Task<object> List(CancellationToken ct) => identity.Roles(ct);

    [HttpPut("{code}/permissions")]
    [RequireCsrf]
    public async Task<IActionResult> SaveGrants(string code, GrantsRequest request, CancellationToken ct)
    {
        await identity.SaveGrants(code, request.Permissions, ct);
        return NoContent();
    }
}
