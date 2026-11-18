using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using AuditLog = QTKD.Infrastructure.Persistence.Schema.AuditLog;

namespace QTKD.Infrastructure.Repositories;

public sealed class IdentityRepository(QtkdDbContext db) : IIdentityRepository
{
    public async Task<IIdentityTransaction> BeginTransaction(CancellationToken ct) =>
        new IdentityTransaction(await db.Database.BeginTransactionAsync(ct));

    public Task SaveChanges(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task LockUser(Guid id, CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
            await db.UserAccounts.FromSqlInterpolated(
                $"SELECT * FROM qtkd.user_account WHERE user_id = {id} FOR UPDATE").LoadAsync(ct);

        // EF tracking queries do not overwrite a snapshot loaded earlier in this scope.
        var tracked = db.ChangeTracker.Entries<UserAccount>().FirstOrDefault(x => x.Entity.UserId == id);
        if (tracked is not null) await tracked.ReloadAsync(ct);
    }

    public async Task LockAdministration(CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(22023)", ct);
    }

    public Task<Guid?> FindUserId(string identifier, CancellationToken ct) => db.UserAccounts
        .Where(x => x.Username.ToLower() == identifier || x.CompanyEmail.ToLower() == identifier)
        .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(ct);

    public Task<UserAccount?> FindUser(Guid id, CancellationToken ct, bool tracked = false) =>
        Query<UserAccount>(tracked).SingleOrDefaultAsync(x => x.UserId == id, ct);

    public Task<List<UserAccount>> ListUsers(CancellationToken ct) =>
        db.UserAccounts.AsNoTracking().OrderBy(x => x.Username).Take(200).ToListAsync(ct);

    public Task<bool> UserExists(string username, string email, CancellationToken ct) =>
        db.UserAccounts.AnyAsync(x => x.Username.ToLower() == username || x.CompanyEmail.ToLower() == email, ct);

    public Task<bool> HasOtherActiveAdministrator(Guid id, CancellationToken ct) =>
        db.UserAccounts.AnyAsync(x => x.UserId != id && x.Role == UserRole.SystemAdmin && x.Status == UserStatus.Active, ct);

    public Task<LoginTrace?> FindPreviousLogin(Guid userId, CancellationToken ct) =>
        db.Sessions.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt)
            .Select(x => new LoginTrace(x.CreatedAt, x.Device ?? "Không xác định")).FirstOrDefaultAsync(ct);

    public Task<LoginSession?> FindSession(Guid id, CancellationToken ct, bool tracked = false) =>
        Query<LoginSession>(tracked).SingleOrDefaultAsync(x => x.SessionId == id, ct);

    public Task<LoginSession?> FindSessionByRefreshHash(string hash, CancellationToken ct, bool tracked) =>
        Query<LoginSession>(tracked).SingleOrDefaultAsync(x => x.RefreshTokenHash == hash, ct);

    public Task<LoginSession?> FindSessionByLogoutHash(string hash, CancellationToken ct, bool tracked) =>
        Query<LoginSession>(tracked).SingleOrDefaultAsync(x => x.LogoutTokenHash == hash, ct);

    public Task<List<LoginSession>> ListRevocableSessions(Guid userId, Guid? except, CancellationToken ct) =>
        db.Sessions.Where(x => x.UserId == userId && !x.IsRevoked && (except == null || x.SessionId != except)).ToListAsync(ct);

    public void AddSession(LoginSession session) => db.Sessions.Add(session);

    public Task<List<PasswordOtp>> FindRecentOtps(Guid userId, DateTime sentAfter, int maxAttempts, DateTime now, int limit, CancellationToken ct) =>
        db.PasswordOtps.AsNoTracking().Where(x => x.UserId == userId
                && (x.SentAt > sentAfter || x.FailedCount >= maxAttempts && x.ExpiresAt > now))
            .OrderByDescending(x => x.SentAt).Take(limit).ToListAsync(ct);

    public Task<PasswordOtp?> FindPendingOtp(Guid userId, CancellationToken ct) =>
        db.PasswordOtps.Where(x => x.UserId == userId && !x.IsUsed)
            .OrderByDescending(x => x.SentAt).FirstOrDefaultAsync(ct);

    public Task<PasswordOtp?> FindOtp(Guid id, CancellationToken ct) =>
        db.PasswordOtps.AsNoTracking().SingleOrDefaultAsync(x => x.OtpId == id, ct);

    public Task<Guid?> FindOtpUserId(Guid id, CancellationToken ct) =>
        db.PasswordOtps.Where(x => x.OtpId == id).Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(ct);

    public Task InvalidatePasswordRecovery(Guid userId, CancellationToken ct) => db.PasswordOtps
        .Where(x => x.UserId == userId && x.OtpHash != "")
        .ExecuteUpdateAsync(set => set.SetProperty(x => x.IsUsed, true).SetProperty(x => x.OtpHash, ""), ct);

    public void AddOtp(PasswordOtp otp) => db.PasswordOtps.Add(otp);

    public Task<List<Department>> ListDepartments(CancellationToken ct) =>
        db.Departments.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct);

    public Task<Department?> FindDepartment(Guid id, CancellationToken ct, bool tracked = false) =>
        Query<Department>(tracked).SingleOrDefaultAsync(x => x.DepartmentId == id, ct);

    public Task<bool> DepartmentCodeExists(string code, Guid except, CancellationToken ct) =>
        db.Departments.AnyAsync(x => x.Code == code && x.DepartmentId != except, ct);

    public void AddDepartment(Department department) => db.Departments.Add(department);

    public Task<List<RoleDefinition>> ListRoles(CancellationToken ct) =>
        db.Roles.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);

    public Task<RoleDefinition?> FindRole(UserRole role, CancellationToken ct) =>
        db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Code == role, ct);

    public Task<List<RolePermission>> ListGrants(CancellationToken ct) => db.Grants.AsNoTracking().ToListAsync(ct);

    public Task<bool> HasGrant(UserRole role, string permission, CancellationToken ct) =>
        db.Grants.AnyAsync(x => x.Role == role && x.PermissionCode == permission, ct);

    public Task<string[]> ListRolePermissions(UserRole role, CancellationToken ct) => db.Grants
        .Where(x => x.Role == role).OrderBy(x => x.PermissionCode).Select(x => x.PermissionCode).ToArrayAsync(ct);

    public Task<string[]> ListPermissions(CancellationToken ct) =>
        db.Permissions.OrderBy(x => x.Code).Select(x => x.Code).ToArrayAsync(ct);

    public Task<int> CountKnownPermissions(string[] permissions, CancellationToken ct) =>
        db.Permissions.CountAsync(x => permissions.Contains(x.Code), ct);

    public async Task ReplaceGrants(UserRole role, string[] permissions, CancellationToken ct)
    {
        await db.Grants.Where(x => x.Role == role).ExecuteDeleteAsync(ct);
        db.Grants.AddRange(permissions.Select(code => new RolePermission { Role = role, PermissionCode = code }));
    }

    public void AddUserAudit(string action, Guid userId, string? ip, DateTime at, object? valueAfter = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "UserAccount", EntityId = userId, Action = action, ActorId = userId,
            ActedAt = at, ValueAfter = valueAfter is null ? null : JsonSerializer.Serialize(valueAfter), IpAddress = ip,
        });

    private IQueryable<T> Query<T>(bool tracked) where T : class =>
        tracked ? db.Set<T>() : db.Set<T>().AsNoTracking();

    private sealed class IdentityTransaction(IDbContextTransaction transaction) : IIdentityTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
