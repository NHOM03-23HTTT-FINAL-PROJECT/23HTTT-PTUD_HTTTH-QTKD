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
        var user = await identity.CreateUser(Actor, request, Request.Headers["Idempotency-Key"].FirstOrDefault(), Ip, ct);
        return Created($"/api/v1/users/{user.Id}", user);
    }

    // A POST keeps the email out of URLs and access logs.
    [HttpPost("availability")]
    [RequireCsrf]
    public Task<UserAvailability> Availability(UserAvailabilityRequest request, CancellationToken ct) => identity.Availability(request, ct);

    [HttpPut("{id:guid}")]
    [RequireCsrf]
    public Task<AuthUser> Update(Guid id, UpdateUserRequest request, CancellationToken ct) =>
        identity.UpdateUser(Actor, id, request, ct);

    [HttpPost("{id:guid}/suspend")]
    [RequireCsrf]
    public Task<AuthUser> Suspend(Guid id, SuspendUserRequest request, CancellationToken ct) => identity.SuspendUser(Actor, id, request, Ip, ct);

    [HttpPost("{id:guid}/reactivate")]
    [RequireCsrf]
    public Task<AuthUser> Reactivate(Guid id, ReactivateUserRequest request, CancellationToken ct) => identity.ReactivateUser(Actor, id, request, Ip, ct);

    [HttpGet("{id:guid}/status-history")]
    public Task<IReadOnlyList<UserStatusChange>> StatusHistory(Guid id, CancellationToken ct) => identity.StatusHistory(id, ct);

    private Guid Actor => Guid.Parse(User.FindFirstValue("sub")!);
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();
}
