using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Controllers.Identity;

[ApiController]
[IdentityValidation]
[Authorize(Policy = "users.manage")]
[Route("api/v1/users")]
public sealed class UsersController(IIdentityService identity) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<AuthUser>> List(CancellationToken ct) => identity.Users(ct);

    [HttpGet("{id:guid}")]
    public Task<AuthUser> Detail(Guid id, CancellationToken ct) => identity.User(id, ct);

    [HttpPost]
    [RequireCsrf]
    public async Task<ActionResult<AuthUser>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var user = await identity.CreateUser(request, ct);
        return Created($"/api/v1/users/{user.Id}", user);
    }

    [HttpPut("{id:guid}")]
    [RequireCsrf]
    public Task<AuthUser> Update(Guid id, UpdateUserRequest request, CancellationToken ct) =>
        identity.UpdateUser(Guid.Parse(User.FindFirstValue("sub")!), id, request, ct);
}
