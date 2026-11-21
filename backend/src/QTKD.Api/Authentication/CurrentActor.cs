using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Api.Authentication;

// Read-only authorization adapter for an identity authenticated by the shared module:
// an active account, with its department as "managed" when the actor manages it.
public class CurrentActor(IHttpContextAccessor http, QtkdDbContext db) : ICurrentActor
{
    public async Task<Actor> Get(CancellationToken ct)
    {
        var principal = http.HttpContext?.User;
        var subject = principal?.FindFirst("sub")?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (principal?.Identity?.IsAuthenticated != true || !Guid.TryParse(subject, out var id))
            throw new BusinessException("UNAUTHORIZED", 401);

        var user = await db.UserAccounts.AsNoTracking()
            .Where(u => u.UserId == id && u.Status == UserStatus.Active)
            .Select(u => new
            {
                u.Role, u.DepartmentId, u.FullName,
                Managed = db.Departments.Where(d => d.ManagerId == u.UserId && d.DepartmentId == u.DepartmentId)
                    .Select(d => (Guid?)d.DepartmentId).SingleOrDefault()
            })
            .SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("FORBIDDEN", 403);
        return new Actor(id, user.Role.ToString(), user.DepartmentId, user.FullName, user.Managed);
    }
}
