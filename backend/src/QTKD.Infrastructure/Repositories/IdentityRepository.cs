using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using AuditLog = QTKD.Domain.Entities.AuditLog;
using IdempotencyRequest = QTKD.Domain.Entities.IdempotencyRequest;

namespace QTKD.Infrastructure.Repositories;

public sealed class IdentityRepository(QtkdDbContext db) : IIdentityRepository
{
    public async Task<IIdentityTransaction> BeginTransaction(CancellationToken ct) =>
        new IdentityTransaction(await db.Database.BeginTransactionAsync(ct));

    public Task SaveChanges(CancellationToken ct) => db.SaveChangesAsync(ct);

    public async Task LockUser(Guid id, CancellationToken ct)
    {
        // EF tracking queries do not overwrite a snapshot loaded earlier in this scope.
        var tracked = db.ChangeTracker.Entries<UserAccount>().FirstOrDefault(x => x.Entity.UserId == id);
        await db.UserAccounts.Where(x => x.UserId == id).ForUpdate().LoadAsync(ct);
        if (tracked is not null) await tracked.ReloadAsync(ct);
    }

    public Task LockAdministration(CancellationToken ct) =>
        db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, shared: false, ct);

    public Task<Guid?> FindUserId(string identifier, CancellationToken ct) => db.UserAccounts
        .Where(x => x.Username.ToLower() == identifier || x.CompanyEmail.ToLower() == identifier)
        .Select(x => (Guid?)x.UserId).SingleOrDefaultAsync(ct);

    public Task<UserAccount?> FindUser(Guid id, CancellationToken ct, bool tracked = false) =>
        Query<UserAccount>(tracked).SingleOrDefaultAsync(x => x.UserId == id, ct);

    public Task<List<UserAccount>> ListUsers(CancellationToken ct) =>
        db.UserAccounts.AsNoTracking().OrderBy(x => x.Username).Take(200).ToListAsync(ct);

    public Task<bool> UsernameExists(string username, CancellationToken ct) =>
        db.UserAccounts.AnyAsync(x => x.Username.ToLower() == username, ct);

    public Task<bool> EmailExists(string email, CancellationToken ct) =>
        db.UserAccounts.AnyAsync(x => x.CompanyEmail.ToLower() == email, ct);

    public Task<bool> HasOtherActiveAdministrator(Guid id, CancellationToken ct) =>
        db.UserAccounts.AnyAsync(x => x.UserId != id && x.Role == UserRole.SystemAdmin && x.Status == UserStatus.Active, ct);

    public Task<LoginTrace?> FindPreviousLogin(Guid userId, CancellationToken ct) =>
        db.Sessions.Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt)
            .Select(x => new LoginTrace(x.CreatedAt, x.Device ?? "Không xác định")).FirstOrDefaultAsync(ct);

    public Task<LoginSession?> FindSession(Guid id, CancellationToken ct, bool tracked = false) =>
        Query<LoginSession>(tracked).SingleOrDefaultAsync(x => x.SessionId == id, ct);

    public Task<SessionSnapshot?> FindSessionSnapshot(Guid sessionId, CancellationToken ct) => (
        from session in db.Sessions.AsNoTracking()
        where session.SessionId == sessionId
        join user in db.UserAccounts on session.UserId equals user.UserId
        from role in db.Roles.Where(x => x.Code == user.Role).DefaultIfEmpty()
        from department in db.Departments.Where(x => x.DepartmentId == user.DepartmentId).DefaultIfEmpty()
        select new SessionSnapshot(session, user, role, department,
            db.Grants.Where(x => x.Role == user.Role).OrderBy(x => x.PermissionCode).Select(x => x.PermissionCode).ToArray()))
        .SingleOrDefaultAsync(ct);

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

    public void AddAdminAudit(string action, Guid actorId, Guid userId, string? ip, DateTime at, string? statusBefore, string? statusAfter, string? reason, object? valueAfter = null, object? valueBefore = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "UserAccount", EntityId = userId, Action = action, ActorId = actorId, ActedAt = at,
            StatusBefore = statusBefore, StatusAfter = statusAfter, Note = reason, IpAddress = ip,
            ValueBefore = valueBefore is null ? null : JsonSerializer.Serialize(valueBefore),
            ValueAfter = valueAfter is null ? null : JsonSerializer.Serialize(valueAfter),
        });

    public async Task<List<UserStatusChange>> ListStatusChanges(Guid userId, CancellationToken ct)
    {
        string[] actions = ["USER_CREATED", "USER_SUSPENDED", "USER_REACTIVATED"];
        var rows = await db.AuditLogs.AsNoTracking()
            .Where(x => x.EntityType == "UserAccount" && x.EntityId == userId && actions.Contains(x.Action))
            .GroupJoin(db.UserAccounts.AsNoTracking(), log => log.ActorId, user => (Guid?)user.UserId, (log, actors) => new { log, actors })
            .SelectMany(x => x.actors.DefaultIfEmpty(), (x, actor) => new { x.log, Name = actor == null ? null : actor.FullName })
            .ToListAsync(ct);
        return rows.OrderByDescending(x => x.log.ActedAt)
            .Select(x => new UserStatusChange(x.log.Action, x.log.StatusBefore, x.log.StatusAfter, x.log.Note, x.Name, x.log.ActedAt)).ToList();
    }

    public async Task<(string Fingerprint, string Response)?> FindIdempotentRequest(Guid actorId, string operation, string key, CancellationToken ct)
    {
        var row = await db.Set<IdempotencyRequest>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActorId == actorId && x.Operation == operation && x.Key == key, ct);
        return row is null ? null : (row.Fingerprint, row.Response);
    }

    public void AddIdempotentRequest(Guid actorId, string operation, string key, string fingerprint, string response, DateTime at) =>
        db.Add(new IdempotencyRequest { ActorId = actorId, Operation = operation, Key = key, Fingerprint = fingerprint, Response = response, CreatedAt = at });

    private IQueryable<T> Query<T>(bool tracked) where T : class =>
        tracked ? db.Set<T>() : db.Set<T>().AsNoTracking();

    private sealed class IdentityTransaction(IDbContextTransaction transaction) : IIdentityTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
