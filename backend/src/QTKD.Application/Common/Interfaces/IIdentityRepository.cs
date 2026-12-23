using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;

namespace QTKD.Application.Common.Interfaces;

public sealed record SessionSnapshot(LoginSession Session, UserAccount User, RoleDefinition? Role,
    Department? Department, string[] Permissions);

/// <summary>What authentication loaded for the current request; register as scoped.</summary>
public sealed class RequestIdentity
{
    public SessionSnapshot? Snapshot { get; set; }
}

public interface IIdentityRepository
{
    Task<IIdentityTransaction> BeginTransaction(CancellationToken ct);
    Task SaveChanges(CancellationToken ct);
    Task LockUser(Guid id, CancellationToken ct);
    Task LockAdministration(CancellationToken ct);

    Task<Guid?> FindUserId(string identifier, CancellationToken ct);
    Task<UserAccount?> FindUser(Guid id, CancellationToken ct, bool tracked = false);
    Task<List<UserAccount>> ListUsers(CancellationToken ct);
    Task<bool> UsernameExists(string username, CancellationToken ct);
    Task<bool> EmailExists(string email, CancellationToken ct);
    Task<bool> HasOtherActiveAdministrator(Guid id, CancellationToken ct);

    Task<LoginTrace?> FindPreviousLogin(Guid userId, CancellationToken ct);
    Task<LoginSession?> FindSession(Guid id, CancellationToken ct, bool tracked = false);
    Task<SessionSnapshot?> FindSessionSnapshot(Guid sessionId, CancellationToken ct);
    Task<LoginSession?> FindSessionByRefreshHash(string hash, CancellationToken ct, bool tracked);
    Task<LoginSession?> FindSessionByLogoutHash(string hash, CancellationToken ct, bool tracked);
    Task<List<LoginSession>> ListRevocableSessions(Guid userId, Guid? except, CancellationToken ct);
    void AddSession(LoginSession session);

    Task<List<PasswordOtp>> FindRecentOtps(Guid userId, DateTime sentAfter, int maxAttempts, DateTime now, int limit, CancellationToken ct);
    Task<PasswordOtp?> FindPendingOtp(Guid userId, CancellationToken ct);
    Task<PasswordOtp?> FindOtp(Guid id, CancellationToken ct);
    Task<Guid?> FindOtpUserId(Guid id, CancellationToken ct);
    Task InvalidatePasswordRecovery(Guid userId, CancellationToken ct);
    void AddOtp(PasswordOtp otp);

    Task<List<Department>> ListDepartments(CancellationToken ct);
    Task<Department?> FindDepartment(Guid id, CancellationToken ct, bool tracked = false);
    Task<bool> DepartmentCodeExists(string code, Guid except, CancellationToken ct);
    void AddDepartment(Department department);

    Task<List<RoleDefinition>> ListRoles(CancellationToken ct);
    Task<RoleDefinition?> FindRole(UserRole role, CancellationToken ct);
    Task<List<RolePermission>> ListGrants(CancellationToken ct);
    Task<bool> HasGrant(UserRole role, string permission, CancellationToken ct);
    Task<string[]> ListRolePermissions(UserRole role, CancellationToken ct);
    Task<string[]> ListPermissions(CancellationToken ct);
    Task<int> CountKnownPermissions(string[] permissions, CancellationToken ct);
    Task ReplaceGrants(UserRole role, string[] permissions, CancellationToken ct);

    void AddUserAudit(string action, Guid userId, string? ip, DateTime at, object? valueAfter = null);
    void AddAdminAudit(string action, Guid actorId, Guid userId, string? ip, DateTime at, string? statusBefore, string? statusAfter, string? reason, object? valueAfter = null, object? valueBefore = null);
    Task<List<UserStatusChange>> ListStatusChanges(Guid userId, CancellationToken ct);
    Task<(string Fingerprint, string Response)?> FindIdempotentRequest(Guid actorId, string operation, string key, CancellationToken ct);
    void AddIdempotentRequest(Guid actorId, string operation, string key, string fingerprint, string response, DateTime at);
}

public interface IIdentityTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
