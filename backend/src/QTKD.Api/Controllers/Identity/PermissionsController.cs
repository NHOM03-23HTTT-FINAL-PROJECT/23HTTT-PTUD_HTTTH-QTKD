using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[Authorize(Policy = "roles.manage")]
[Route("api/v1/permissions")]
public sealed class PermissionsController(IIdentityService identity) : ControllerBase
{
    [HttpGet]
    public Task<string[]> List(CancellationToken ct) => identity.Permissions(ct);
}
