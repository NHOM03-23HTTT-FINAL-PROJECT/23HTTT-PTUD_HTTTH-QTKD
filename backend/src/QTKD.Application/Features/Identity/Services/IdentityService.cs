using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QTKD.Application.Common;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Identity;

public sealed class IdentityService(IIdentityRepository repository, UserManager<UserAccount> users,
    IPasswordHasher<UserAccount> passwords, IAccessTokenIssuer tokens,
    IOptionsMonitor<TokenOptions> options, TimeProvider clock, ILogger<IdentityService> log, RequestIdentity authenticated) : IIdentityService
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static readonly UserAccount DummyUser = new();
    private static string? dummyHash;
    private TimeSpan Idle => TimeSpan.FromMinutes(options.CurrentValue.IdleMinutes);

    public async Task<AuthResult> Login(LoginRequest request, string? ip, string? device, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Identifier) || request.Identifier.Length > 254 || string.IsNullOrEmpty(request.Password) || Encoding.UTF8.GetByteCount(request.Password) > 72)
            throw new IdentityFailure(400, "VALIDATION");
        var identifier = request.Identifier.Trim().ToLowerInvariant();
        var id = await repository.FindUserId(identifier, ct);
        if (id is null)
        {
            var hash = LazyInitializer.EnsureInitialized(ref dummyHash, () => passwords.HashPassword(DummyUser, SessionTokens.NewRefresh()));
            passwords.VerifyHashedPassword(DummyUser, hash, request.Password);
            log.LogWarning("LOGIN_FAILED {Reason}", "invalid-credentials");
            throw new IdentityFailure(401, "INVALID_CREDENTIALS");
        }
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockUser(id.Value, ct);
        var user = await repository.FindUser(id.Value, ct, tracked: true) ?? throw new IdentityFailure(401, "INVALID_CREDENTIALS");
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            if (user.Status != UserStatus.Disabled && (user.LockedUntil is null || user.LockedUntil <= Now))
            {
                if (user.LockedUntil is not null)
                {
                    user.LockedUntil = null;
                    user.Status = UserStatus.Active;
                    user.FailedLoginCount = 0;
                }
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= 5) { user.LockedUntil = Now.AddMinutes(15); user.Status = UserStatus.TemporarilyLocked; await repository.RevokeSessions(user.UserId, "locked", ct); }
            }
            repository.AddUserAudit("LOGIN_FAILED", user.UserId, ip, Now, new { reason = "wrong-password", failedCount = user.FailedLoginCount, locked = user.LockedUntil > Now });
            await repository.SaveChanges(ct);
            await transaction.CommitAsync(ct);
            log.LogWarning("LOGIN_FAILED {UserId}", user.UserId);
            if (user.Status != UserStatus.Disabled && user.LockedUntil > Now)
                throw new IdentityFailure(423, "LOCKED", lockedUntil: user.LockedUntil);
            throw new IdentityFailure(401, "INVALID_CREDENTIALS");
        }
        if (user.Status == UserStatus.Disabled) throw new IdentityFailure(403, "DISABLED");
        if (user.LockedUntil > Now) throw new IdentityFailure(423, "LOCKED", lockedUntil: user.LockedUntil);
        // Role mapping/configuration is validated BEFORE a session is inserted.
        var view = await View(user, ct);
        var previous = await repository.FindPreviousLogin(user.UserId, ct);
        user.Status = UserStatus.Active; user.LockedUntil = null; user.FailedLoginCount = 0;
        var refresh = SessionTokens.NewSessionToken();
        var session = new LoginSession { UserId = user.UserId, RefreshTokenHash = SessionTokens.Hash(refresh), LogoutTokenHash = SessionTokens.Hash(refresh[..64]), CreatedAt = Now,
            LastActivityAt = Now, ExpiresAt = Now.AddHours(options.CurrentValue.AbsoluteHours), Remember = request.Remember,
            IpAddress = ip, Device = device?[..Math.Min(device.Length, 500)] };
        repository.AddSession(session);
        repository.AddUserAudit("LOGIN_SUCCESS", user.UserId, ip, Now, new { device = session.Device });
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("LOGIN_SUCCESS {UserId} {SessionId}", user.UserId, session.SessionId);
        return Result(user, session, view, refresh, previous);
    }

    public async Task<AuthResult> Refresh(string token, CancellationToken ct)
    {
        var candidate = await FindRefresh(token, ct) ?? throw new IdentityFailure(401, "expired");
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockUser(candidate.UserId, ct);
        var session = await FindRefresh(token, ct, tracked: true) ?? throw new IdentityFailure(401, "expired");
        var user = await Valid(session.UserId, session, ct);
        var refresh = token[..65] + SessionTokens.NewRefresh(); session.RefreshTokenHash = SessionTokens.Hash(refresh);
        var view = await View(user, ct);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        return Result(user, session, view, refresh);
    }
    public async Task Logout(string? token, string? ip, bool audit, CancellationToken ct)
    {
        var candidate = await FindLogout(token, ct);
        if (candidate is null) return;
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockUser(candidate.UserId, ct);
        var session = await FindLogout(token, ct, tracked: true);
        if (session is not null && !session.IsRevoked)
        {
            var reason = Now >= session.ExpiresAt || Now >= session.LastActivityAt + Idle ? SessionEndReason.Expired : SessionEndReason.Logout;
            IdentitySessionState.Revoke(session, reason, "logout");
            // Only a deliberate sign-out is recorded; an expired session ending is not a user action.
            if (audit && reason == SessionEndReason.Logout) repository.AddUserAudit("LOGOUT", session.UserId, ip, Now);
            await repository.SaveChanges(ct);
            log.LogInformation("LOGOUT {UserId} {SessionId}", session.UserId, session.SessionId);
        }
        await transaction.CommitAsync(ct);
    }
    public async Task<SessionView> Session(Guid userId, Guid sessionId, bool activity, CancellationToken ct)
    {
        if (activity)
        {
            await using var transaction = await repository.BeginTransaction(ct);
            await repository.LockUser(userId, ct);
            var session = await repository.FindSession(sessionId, ct, tracked: true) ?? throw new IdentityFailure(401, "expired");
            var user = await Valid(userId, session, ct);
            session.LastActivityAt = Now;
            await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
            var loaded = authenticated.Snapshot is { } snap && snap.User.UserId == user.UserId
                && snap.User.Role == user.Role && snap.User.DepartmentId == user.DepartmentId ? snap : null;
            var updated = loaded is null ? await View(user, ct) : View(user, loaded.Role, loaded.Department, loaded.Permissions);
            return new("active", updated, session.CreatedAt, session.LastActivityAt + Idle, session.ExpiresAt);
        }
        var snapshot = authenticated.Snapshot?.Session.SessionId == sessionId ? authenticated.Snapshot
            : await repository.FindSessionSnapshot(sessionId, ct) ?? throw new IdentityFailure(401, "expired");
        var current = snapshot.Session;
        CheckSession(userId, current);
        CheckAccount(snapshot.User);
        var view = View(snapshot.User, snapshot.Role, snapshot.Department, snapshot.Permissions);
        authenticated.Snapshot = snapshot;
        return new("active", view, current.CreatedAt, current.LastActivityAt + Idle, current.ExpiresAt);
    }
    public async Task<SessionView> SessionFromRefreshCookie(Guid userId, Guid sessionId, string? cookie, CancellationToken ct)
    {
        var session = await FindRefresh(cookie, ct);
        if (session is null || session.SessionId != sessionId)
            throw new IdentityFailure(401, "expired");

        var user = await Valid(userId, session, ct);
        return new("active", await View(user, ct), session.CreatedAt, session.LastActivityAt + Idle, session.ExpiresAt);
    }

    public async Task<AuthResult> ChangePassword(Guid userId, Guid sessionId, PasswordRequest request, string? refreshCookie, string? ip, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(request.CurrentPassword) || Encoding.UTF8.GetByteCount(request.CurrentPassword) > 72)
            throw new IdentityFailure(400, "VALIDATION");
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockUser(userId, ct);
        var session = await repository.FindSession(sessionId, ct, tracked: true) ?? throw new IdentityFailure(401, "expired");
        var user = await Valid(userId, session, ct, tracked: true);
        if (!SessionTokens.IsSessionToken(refreshCookie) || SessionTokens.Hash(refreshCookie![..64]) != session.LogoutTokenHash)
            throw new IdentityFailure(401, "expired");
        if (!await users.CheckPasswordAsync(user, request.CurrentPassword))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.Status = UserStatus.TemporarilyLocked; user.LockedUntil = Now.AddMinutes(15);
                await repository.RevokeSessions(userId, "locked", ct);
            }
            await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
            throw new IdentityFailure(400, user.FailedLoginCount >= 5 ? "LOCKED" : "WRONG_CURRENT", Math.Max(0, 5 - user.FailedLoginCount));
        }
        ValidatePassword(request.NewPassword);
        if (request.NewPassword == request.CurrentPassword) throw new IdentityFailure(400, "SAME_AS_CURRENT");
        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded) throw new IdentityFailure(400, "WEAK_PASSWORD");
        user.MustChangePassword = false; user.PasswordChangedAt = Now; user.FailedLoginCount = 0;
        await repository.InvalidatePasswordRecovery(userId, ct);
        await repository.RevokeSessions(userId, "password-changed", ct, sessionId);
        var refresh = refreshCookie![..65] + SessionTokens.NewRefresh(); session.RefreshTokenHash = SessionTokens.Hash(refresh); session.LastActivityAt = Now;
        var view = await View(user, ct);
        repository.AddUserAudit("PASSWORD_CHANGED", userId, ip, Now);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("PASSWORD_CHANGED {UserId} {SessionId}", userId, sessionId);
        return Result(user, session, view, refresh);
    }
    public async Task<bool> HasPermission(Guid userId, string permission, CancellationToken ct)
    {
        var loaded = authenticated.Snapshot?.User.UserId == userId ? authenticated.Snapshot : null;
        var user = loaded?.User ?? await repository.FindUser(userId, ct);
        return user is not null && user.Status == UserStatus.Active && !user.MustChangePassword
            && (loaded?.Permissions.Contains(permission) ?? await repository.HasGrant(user.Role, permission, ct));
    }
    public async Task<IReadOnlyList<AuthUser>> Users(CancellationToken ct)
    {
        var accounts = await repository.ListUsers(ct);
        var roles = await repository.ListRoles(ct);
        var departments = await repository.ListDepartments(ct);
        var grants = (await repository.ListGrants(ct)).ToLookup(x => x.Role, x => x.PermissionCode);
        return accounts.Select(user => View(user, roles.SingleOrDefault(x => x.Code == user.Role),
            departments.SingleOrDefault(x => x.DepartmentId == user.DepartmentId), grants[user.Role].Order().ToArray())).ToList();
    }
    public async Task<AuthUser> User(Guid userId, CancellationToken ct)
    {
        if (authenticated.Snapshot is { } loaded && loaded.User.UserId == userId)
            return View(loaded.User, loaded.Role, loaded.Department, loaded.Permissions);
        var user = await repository.FindUser(userId, ct) ?? throw new IdentityFailure(404, "NOT_FOUND");
        return await View(user, ct);
    }
    public async Task<UserAvailability> Availability(UserAvailabilityRequest request, CancellationToken ct)
    {
        var username = request.Username?.Trim().ToLowerInvariant() ?? "";
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        return new(username != "" && await repository.UsernameExists(username, ct), email != "" && await repository.EmailExists(email, ct));
    }
    public async Task<AuthUser> CreateUser(Guid actorId, CreateUserRequest request, string? idempotencyKey, string? ip, CancellationToken ct)
    {
        var role = IdentityCodes.ParseRole(request.Role); ValidatePassword(request.Password);
        var username = request.Username?.Trim().ToLowerInvariant() ?? "";
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        if (!Regex.IsMatch(username, "^[a-z0-9._-]{1,100}$") || !EmailRules.IsValid(email)
            || string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Length > 200
            || idempotencyKey is { Length: 0 or > 128 }) throw new IdentityFailure(400, "VALIDATION");
        var fullName = request.FullName.Trim();
        // The password stays out of the fingerprint so it is never stored, even hashed.
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { username, email, fullName, request.DepartmentId, request.Role }))));
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockAdministration(ct);
        if (idempotencyKey is not null && await repository.FindIdempotentRequest(actorId, CreateOperation, idempotencyKey, ct) is { } stored)
        {
            if (stored.Fingerprint != fingerprint) throw new IdentityFailure(409, "IDEMPOTENCY_CONFLICT");
            var id = JsonDocument.Parse(stored.Response).RootElement.GetProperty("userId").GetGuid();
            return await View(await repository.FindUser(id, ct) ?? throw new IdentityFailure(404, "NOT_FOUND"), ct);
        }
        await ValidateAssignment(role, request.DepartmentId, ct);
        if (await repository.UsernameExists(username, ct)) throw new IdentityFailure(409, "DUPLICATE_USERNAME");
        if (await repository.EmailExists(email, ct)) throw new IdentityFailure(409, "DUPLICATE_EMAIL");
        var user = new UserAccount { Username = username, CompanyEmail = email, FullName = fullName, DepartmentId = request.DepartmentId, Role = role };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) throw new IdentityFailure(400, "VALIDATION");
        repository.AddAdminAudit("USER_CREATED", actorId, user.UserId, ip, Now, null, user.Status.ToString(), null,
            new { username, email, fullName, role = IdentityCodes.RoleCodes[role], departmentId = request.DepartmentId });
        if (idempotencyKey is not null)
            repository.AddIdempotentRequest(actorId, CreateOperation, idempotencyKey, fingerprint, JsonSerializer.Serialize(new { userId = user.UserId }), Now);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("USER_CREATED {ActorId} {UserId}", actorId, user.UserId);
        return await View(user, ct);
    }
    public async Task<AuthUser> SuspendUser(Guid actorId, Guid userId, SuspendUserRequest request, string? ip, CancellationToken ct)
    {
        var reason = Reason(request.Reason);
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockAdministration(ct); await repository.LockUser(userId, ct);
        var user = await repository.FindUser(userId, ct, tracked: true) ?? throw new IdentityFailure(404, "NOT_FOUND");
        if (actorId == userId) throw new IdentityFailure(409, "SELF_SUSPEND");
        if (user.Status == UserStatus.Disabled) throw new IdentityFailure(409, "ALREADY_SUSPENDED");
        if (user.Role == UserRole.SystemAdmin && user.Status == UserStatus.Active && !await repository.HasOtherActiveAdministrator(userId, ct))
            throw new IdentityFailure(409, "LAST_ADMIN");
        var before = user.Status.ToString();
        await repository.RevokeSessions(userId, "disabled", ct);
        await repository.InvalidatePasswordRecovery(userId, ct);
        user.Status = UserStatus.Disabled; user.LockedUntil = null; user.FailedLoginCount = 0;
        repository.AddAdminAudit("USER_SUSPENDED", actorId, userId, ip, Now, before, user.Status.ToString(), reason);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("USER_SUSPENDED {ActorId} {UserId}", actorId, userId);
        return await View(user, ct);
    }
    public async Task<AuthUser> ReactivateUser(Guid actorId, Guid userId, ReactivateUserRequest request, string? ip, CancellationToken ct)
    {
        var reason = Reason(request.Reason); var role = IdentityCodes.ParseRole(request.Role);
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockAdministration(ct); await repository.LockUser(userId, ct);
        var user = await repository.FindUser(userId, ct, tracked: true) ?? throw new IdentityFailure(404, "NOT_FOUND");
        if (user.Status != UserStatus.Disabled) throw new IdentityFailure(409, "NOT_SUSPENDED");
        await ValidateAssignment(role, request.DepartmentId, ct);
        var before = new { role = IdentityCodes.RoleCodes[user.Role], departmentId = user.DepartmentId };
        user.Status = UserStatus.Active; user.DepartmentId = request.DepartmentId; user.Role = role;
        user.LockedUntil = null; user.FailedLoginCount = 0;
        repository.AddAdminAudit("USER_REACTIVATED", actorId, userId, ip, Now, UserStatus.Disabled.ToString(), user.Status.ToString(), reason,
            new { role = IdentityCodes.RoleCodes[role], departmentId = request.DepartmentId }, before);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("USER_REACTIVATED {ActorId} {UserId}", actorId, userId);
        return await View(user, ct);
    }
    public async Task<IReadOnlyList<UserStatusChange>> StatusHistory(Guid userId, CancellationToken ct)
    {
        _ = await repository.FindUser(userId, ct) ?? throw new IdentityFailure(404, "NOT_FOUND");
        return await repository.ListStatusChanges(userId, ct);
    }
    public async Task<AuthUser> UpdateUser(Guid actorId, Guid userId, UpdateUserRequest request, CancellationToken ct)
    {
        var role = IdentityCodes.ParseRole(request.Role);
        if (!Enum.TryParse<UserStatus>(request.Status, out var status) || !Enum.IsDefined(status) || status == UserStatus.TemporarilyLocked
            || string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Length > 200) throw new IdentityFailure(400, "VALIDATION");
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockAdministration(ct); await repository.LockUser(userId, ct);
        var user = await repository.FindUser(userId, ct, tracked: true) ?? throw new IdentityFailure(404, "NOT_FOUND");
        await ValidateAssignment(role, request.DepartmentId, ct);
        if (actorId == userId && (role != user.Role || status != user.Status || request.DepartmentId != user.DepartmentId)) throw new IdentityFailure(409, "SELF_ADMIN_CHANGE");
        if (user.Role == UserRole.SystemAdmin && user.Status == UserStatus.Active && (role != UserRole.SystemAdmin || status != UserStatus.Active)
            && !await repository.HasOtherActiveAdministrator(userId, ct)) throw new IdentityFailure(409, "LAST_ADMIN");
        if (role != user.Role || status != user.Status || request.DepartmentId != user.DepartmentId) await repository.RevokeSessions(userId, status == UserStatus.Disabled ? "disabled" : "permissions-changed", ct);
        if (status == UserStatus.Disabled) await repository.InvalidatePasswordRecovery(userId, ct);
        user.FullName = request.FullName.Trim(); user.DepartmentId = request.DepartmentId; user.Role = role; user.Status = status;
        user.LockedUntil = null; user.FailedLoginCount = 0;
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("USER_UPDATED {ActorId} {UserId}", actorId, userId);
        return await View(user, ct);
    }
    public async Task<IReadOnlyList<Department>> Departments(CancellationToken ct) => await repository.ListDepartments(ct);
    public async Task<Department> SaveDepartment(Guid? id, DepartmentRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || !Regex.IsMatch(request.Code, "^[A-Z][A-Z0-9_]{1,15}$") || string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200) throw new IdentityFailure(400, "VALIDATION");
        var department = id is null ? new Department { Code = request.Code } : await repository.FindDepartment(id.Value, ct, tracked: true) ?? throw new IdentityFailure(404, "NOT_FOUND");
        if (department.Code != request.Code) throw new IdentityFailure(409, "IMMUTABLE_CODE");
        if (await repository.DepartmentCodeExists(request.Code, department.DepartmentId, ct)) throw new IdentityFailure(409, "DUPLICATE_DEPARTMENT");
        department.DepartmentName = request.Name.Trim(); if (id is null) repository.AddDepartment(department);
        await repository.SaveChanges(ct); return department;
    }
    public async Task<object> Roles(CancellationToken ct)
    {
        var roles = await repository.ListRoles(ct);
        var grants = await repository.ListGrants(ct);
        return roles.Select(x => new { code = IdentityCodes.RoleCodes[x.Code], name = x.Name, department = x.DepartmentCode,
            permissions = grants.Where(g => g.Role == x.Code).Select(g => g.PermissionCode).Order().ToArray() }).ToArray();
    }
    public Task<string[]> Permissions(CancellationToken ct) => repository.ListPermissions(ct);
    public async Task SaveGrants(string code, string[] permissions, CancellationToken ct)
    {
        var role = IdentityCodes.ParseRole(code);
        if (permissions is null || permissions.Length > 100 || permissions.Distinct().Count() != permissions.Length) throw new IdentityFailure(400, "VALIDATION");
        await using var transaction = await repository.BeginTransaction(ct);
        await repository.LockAdministration(ct);
        if (await repository.FindRole(role, ct) is null) throw new IdentityFailure(404, "NOT_FOUND");
        if (await repository.CountKnownPermissions(permissions, ct) != permissions.Length) throw new IdentityFailure(400, "VALIDATION");
        if (role == UserRole.SystemAdmin && new[] { "users.manage", "roles.manage", "departments.manage" }.Any(x => !permissions.Contains(x))) throw new IdentityFailure(409, "ADMIN_PERMISSIONS_REQUIRED");
        await repository.ReplaceGrants(role, permissions, ct);
        await repository.SaveChanges(ct); await transaction.CommitAsync(ct);
        log.LogInformation("ROLE_PERMISSIONS_CHANGED {Role} {Count}", code, permissions.Length);
    }

    private async Task<AuthUser> View(UserAccount user, CancellationToken ct)
    {
        var role = await repository.FindRole(user.Role, ct);
        var department = await repository.FindDepartment(user.DepartmentId, ct);
        return View(user, role, department, await repository.ListRolePermissions(user.Role, ct));
    }
    private AuthUser View(UserAccount user, RoleDefinition? role, Department? department, string[] permissions)
    {
        if (role is null || department is null || !IdentityCodes.RoleCodes.TryGetValue(user.Role, out var code) || role.DepartmentCode != department.Code)
        {
            log.LogError("IDENTITY_CONFIGURATION_INVALID {UserId}", user.UserId);
            throw new IdentityFailure(500, "SYSTEM_ERROR");
        }
        return new(user.UserId, user.Username, user.CompanyEmail, user.FullName, department.Code, [code],
            permissions, user.MustChangePassword, user.PasswordChangedAt, user.Status.ToString());
    }
    private async Task ValidateAssignment(UserRole role, Guid departmentId, CancellationToken ct)
    {
        var definition = await repository.FindRole(role, ct) ?? throw new IdentityFailure(500, "SYSTEM_ERROR");
        if ((await repository.FindDepartment(departmentId, ct))?.Code != definition.DepartmentCode) throw new IdentityFailure(400, "INVALID_ROLE_DEPARTMENT");
    }
    private async Task<UserAccount> Valid(Guid userId, LoginSession session, CancellationToken ct, bool tracked = false)
    {
        CheckSession(userId, session);
        var user = await repository.FindUser(userId, ct, tracked) ?? throw new IdentityFailure(401, "disabled");
        CheckAccount(user);
        return user;
    }
    private void CheckSession(Guid userId, LoginSession session)
    {
        if (session.UserId != userId || session.IsRevoked) throw new IdentityFailure(401, session.RevocationReason ?? "expired");
        if (Now >= session.ExpiresAt || Now >= session.LastActivityAt + Idle) throw new IdentityFailure(401, "expired");
    }
    private void CheckAccount(UserAccount user)
    {
        if (user.Status == UserStatus.Disabled) throw new IdentityFailure(401, "disabled");
        if (user.LockedUntil > Now) throw new IdentityFailure(401, "locked");
    }
    private Task<LoginSession?> FindRefresh(string? token, CancellationToken ct, bool tracked = false)
    {
        if (!SessionTokens.IsSessionToken(token)) return Task.FromResult<LoginSession?>(null);
        var hash = SessionTokens.Hash(token!);
        return repository.FindSessionByRefreshHash(hash, ct, tracked);
    }
    private Task<LoginSession?> FindLogout(string? token, CancellationToken ct, bool tracked = false)
    {
        if (!SessionTokens.IsSessionToken(token)) return Task.FromResult<LoginSession?>(null);
        var hash = SessionTokens.Hash(token![..64]);
        return repository.FindSessionByLogoutHash(hash, ct, tracked);
    }
    private AuthResult Result(UserAccount user, LoginSession session, AuthUser view, string refresh, LoginTrace? previous = null)
    {
        var jwt = tokens.Issue(user, session);
        return new(jwt.Token, jwt.ExpiresAt, view, session.CreatedAt, session.LastActivityAt + Idle, session.ExpiresAt, previous, refresh, session.Remember);
    }
    private const string CreateOperation = "users.create";
    private static string Reason(string? reason) =>
        string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000 ? throw new IdentityFailure(400, "REASON_REQUIRED") : reason.Trim();
    public static void ValidatePassword(string? password)
    {
        if (password is null || password.Length < 12 || Encoding.UTF8.GetByteCount(password) > 72 || !password.Any(char.IsUpper)
            || !password.Any(char.IsLower) || !password.Any(char.IsDigit) || !password.Any(c => !char.IsLetterOrDigit(c))) throw new IdentityFailure(400, "WEAK_PASSWORD");
    }
}
