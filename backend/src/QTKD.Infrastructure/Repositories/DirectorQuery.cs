using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

internal static class DirectorQuery
{
    /// <summary>The single director account. A temporary login lock does not stop work from reaching it.</summary>
    internal static IQueryable<UserAccount> Directors(this QtkdDbContext db) =>
        db.UserAccounts.Where(u => u.Role == UserRole.BoardMember && u.Status != UserStatus.Disabled);

    internal static async Task<Guid> DirectorIdAsync(this QtkdDbContext db, CancellationToken ct) =>
        await db.Directors().Select(u => (Guid?)u.UserId).SingleOrDefaultAsync(ct)
        ?? throw new BusinessException("DIRECTOR_REQUIRED");
}
