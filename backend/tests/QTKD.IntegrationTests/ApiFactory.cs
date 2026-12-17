using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using QTKD.Api.Authorization;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Application.Features.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Identity;
using QTKD.Infrastructure.Persistence;

namespace QTKD.IntegrationTests;

// No replacement authentication handler: hashing, Identity Core, JWT bearer and policies are real.
// SQLite supplies offline API checks only. The same suite can target an explicitly disposable Supabase DB.
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public IContractApprovalEngine? ApprovalEngine { get; init; }
    public IApprovalStore? ApprovalStore { get; init; }
    public INotificationRepository? NotificationRepository { get; init; }
    public IAuditLogRepository? AuditLogRepository { get; init; }
    public IPasswordRecoveryMailSender? RecoveryMail { get; init; }
    public TimeProvider? Clock { get; init; }
    public string EnvironmentName { get; init; } = "Testing";
    public string? SigningPublicBaseUrl { get; init; }
    public bool ForceSqlite { get; init; }
    private readonly SqliteConnection sqlite = new("Data Source=:memory:");
    public readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    public readonly string Password = "Identity.Test@2026";
    public readonly Guid AdminId = Guid.NewGuid();
    public readonly Guid AccountantId = Guid.NewGuid();
    public readonly Guid StaffId = Guid.NewGuid();
    public readonly Guid TemporaryId = Guid.NewGuid();
    public readonly string Prefix = "test." + Guid.NewGuid().ToString("N")[..12];
    public Guid SalesDepartment { get; private set; }
    private bool seeded;
    public bool PostgreSql { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        { ["Jwt:SigningKey"] = Key, ["Jwt:Issuer"] = "qtkd-api", ["Jwt:Audience"] = "qtkd-web", ["ConnectionStrings:Identity"] = "Host=127.0.0.1;Port=1;Database=fixture;Username=fixture;Timeout=1" }));
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        { ["Notifications:Delivery:Enabled"] = "false" }));
        if (SigningPublicBaseUrl is not null)
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            { ["Signing:PublicBaseUrl"] = SigningPublicBaseUrl, ["SigningMail:Enabled"] = "false" }));
        builder.ConfigureTestServices(services =>
        {
            if (Clock is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(Clock);
            }
            if (RecoveryMail is not null)
            {
                services.RemoveAll<IPasswordRecoveryMailSender>();
                services.AddSingleton(RecoveryMail);
                services.Configure<PasswordRecoveryMailOptions>(options =>
                {
                    options.Enabled = true;
                    options.Host = "example.invalid";
                    options.From = "recovery@example.invalid";
                });
            }
            if (ApprovalStore is not null)
            {
                services.RemoveAll<IApprovalStore>();
                services.AddSingleton(ApprovalStore);
            }
            if (NotificationRepository is not null)
            {
                services.RemoveAll<INotificationRepository>();
                services.AddSingleton(NotificationRepository);
            }
            if (AuditLogRepository is not null)
            {
                services.RemoveAll<IAuditLogRepository>();
                services.AddSingleton(AuditLogRepository);
            }
            if (ApprovalEngine is not null)
            {
                services.RemoveAll<IContractApprovalEngine>();
                services.AddSingleton(ApprovalEngine);
            }
            services.RemoveAll<QtkdDbContext>();
            services.RemoveAll<DbContextOptions<QtkdDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QtkdDbContext>>();
            var connection = ForceSqlite ? null : Environment.GetEnvironmentVariable("QTKD_TEST_DATABASE_CONNECTION");
            if (!string.IsNullOrWhiteSpace(connection))
            {
                // No shared/production DB, automatic migration, schema deletion or fallback to app configuration.
                if (Environment.GetEnvironmentVariable("QTKD_TEST_DATABASE_IS_DISPOSABLE") != "true") throw new InvalidOperationException("Explicit disposable test database acknowledgement is required.");
                var parsed = new NpgsqlConnectionStringBuilder(connection);
                var dedicatedSupabase = parsed.Host is { } host &&
                    (host.EndsWith(".supabase.co", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".supabase.com", StringComparison.OrdinalIgnoreCase))
                    && parsed.Port == 5432 && parsed.SslMode >= SslMode.Require;
                var localFixture = parsed.Host == "127.0.0.1" && parsed.Database == "qtkdtest" &&
                    Environment.GetEnvironmentVariable("QTKD_CUSTOMER_TEST_DISPOSABLE") == "true" &&
                    int.TryParse(Environment.GetEnvironmentVariable("QTKD_CUSTOMER_TEST_PORT"), out var port) && port > 1023 && parsed.Port == port;
                if (!dedicatedSupabase && !localFixture)
                    throw new InvalidOperationException("A dedicated PostgreSQL test connection is required.");
                PostgreSql = true;
                services.AddDbContext<QtkdDbContext>(options =>
                    options.UseNpgsql(connection, pg => QtkdPersistence.Configure(pg, QtkdPersistence.EnumNames)));
            }
            else
            {
                sqlite.Open(); services.AddDbContext<QtkdDbContext>(options => options.UseSqlite(sqlite));
            }
        });
    }
    public async Task<HttpClient> Client()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost:7156"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:7156");
        client.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
        if (!seeded)
        {
            await using var scope = Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            if (!PostgreSql)
            {
                await db.Database.EnsureCreatedAsync();
                var departmentCodes = new[] { "KD", "KT", "KTOAN", "PC", "BGD", "QTHT" };
                db.Departments.AddRange(departmentCodes.Select(code => new Department { Code = code, DepartmentName = code }));
                db.Roles.AddRange(Enum.GetValues<UserRole>().Select(role => new RoleDefinition { Code = role, Name = role.ToString(), DepartmentCode = role switch
                { UserRole.SalesStaff or UserRole.SalesManager => "KD", UserRole.OperationsStaff or UserRole.OperationsManager => "KT", UserRole.Accountant or UserRole.AccountingManager => "KTOAN", UserRole.LegalStaff or UserRole.LegalManager => "PC", UserRole.BoardMember or UserRole.BoardChair => "BGD", _ => "QTHT" } }));
                db.Permissions.AddRange(PermissionCatalog.Codes.Select(code => new Permission { Code = code, Name = code }));
                db.Grants.AddRange(new[] { "users.manage", "roles.manage", "departments.manage", "audit.view" }.Select(code => new RolePermission { Role = UserRole.SystemAdmin, PermissionCode = code }));
                db.Grants.Add(new RolePermission { Role = UserRole.SalesStaff, PermissionCode = "contracts.create" });
                await db.SaveChangesAsync();
            }
            else if (await db.Roles.CountAsync() != Enum.GetValues<UserRole>().Length) throw new InvalidOperationException("Apply the EF Core migrations (QTKD.DbTool migrate) to the dedicated test DB first.");
            var departments = await db.Departments.ToDictionaryAsync(x => x.Code, x => x.DepartmentId);
            SalesDepartment = departments["KD"];
            string hash = BCrypt.Net.BCrypt.HashPassword(Password, 12);
            db.UserAccounts.AddRange(
                new UserAccount { UserId = AdminId, Username = Prefix + ".admin", CompanyEmail = Prefix + ".admin@example.invalid", FullName = "Admin Test", DepartmentId = departments["QTHT"], Role = UserRole.SystemAdmin, PasswordHash = hash, MustChangePassword = false },
                new UserAccount { UserId = AccountantId, Username = Prefix + ".accountant", CompanyEmail = Prefix + ".accountant@example.invalid", FullName = "Accountant Test", DepartmentId = departments["KTOAN"], Role = UserRole.Accountant, PasswordHash = hash, MustChangePassword = false },
                new UserAccount { UserId = StaffId, Username = Prefix + ".staff", CompanyEmail = Prefix + ".staff@example.invalid", FullName = "Staff Test", DepartmentId = departments["KD"], Role = UserRole.SalesStaff, PasswordHash = hash, MustChangePassword = false },
                new UserAccount { UserId = TemporaryId, Username = Prefix + ".temporary", CompanyEmail = Prefix + ".temporary@example.invalid", FullName = "Temporary Test", DepartmentId = departments["KD"], Role = UserRole.SalesStaff, PasswordHash = hash, MustChangePassword = true });
            await db.SaveChangesAsync(); seeded = true;
        }
        return client;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && seeded && PostgreSql)
        {
            seeded = false;
            using var scope = Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            // Only this factory's synthetic rows, after explicit test-project acknowledgement.
            var ids = db.UserAccounts.Where(x => x.Username.StartsWith(Prefix + ".")).Select(x => x.UserId).ToArray();
            db.Sessions.Where(x => ids.Contains(x.UserId)).ExecuteDelete();
            db.PasswordOtps.Where(x => ids.Contains(x.UserId)).ExecuteDelete();
            var referenced = new HashSet<Guid>(
                db.Set<QTKD.Domain.Entities.AuditLog>().Where(a => a.ActorId.HasValue && ids.Contains(a.ActorId.Value)).Select(a => a.ActorId!.Value)
                .Concat(db.Set<QTKD.Domain.Entities.ApprovalStep>().Where(s => s.AssigneeId.HasValue && ids.Contains(s.AssigneeId.Value)).Select(s => s.AssigneeId!.Value))
                .Concat(db.Set<QTKD.Domain.Entities.ApprovalStep>().Where(s => s.AssignedBy.HasValue && ids.Contains(s.AssignedBy.Value)).Select(s => s.AssignedBy!.Value))
                .Concat(db.Set<QTKD.Domain.Entities.ApprovalRound>().Where(r => ids.Contains(r.SubmittedBy)).Select(r => r.SubmittedBy))
                .Concat(db.Set<QTKD.Domain.Entities.PaymentStatement>().Where(p => ids.Contains(p.CreatedBy)).Select(p => p.CreatedBy))
                .Concat(db.Set<QTKD.Domain.Entities.Reconciliation>().Where(r => r.ReconciledBy.HasValue && ids.Contains(r.ReconciledBy.Value)).Select(r => r.ReconciledBy!.Value))
                .Concat(db.Set<QTKD.Domain.Entities.Reconciliation>().Where(r => r.VolumeConfirmedBy.HasValue && ids.Contains(r.VolumeConfirmedBy.Value)).Select(r => r.VolumeConfirmedBy!.Value))
                .Concat(db.Notifications.Where(n => ids.Contains(n.RecipientId)).Select(n => n.RecipientId))
                .Concat(db.Departments.Where(d => d.ManagerId.HasValue && ids.Contains(d.ManagerId.Value)).Select(d => d.ManagerId!.Value)));
            db.UserAccounts.Where(x => ids.Contains(x.UserId) && referenced.Contains(x.UserId))
                .ExecuteUpdate(update => update.SetProperty(x => x.Status, UserStatus.Disabled));
            db.UserAccounts.Where(x => ids.Contains(x.UserId) && !referenced.Contains(x.UserId)).ExecuteDelete();
        }
        base.Dispose(disposing); if (disposing) sqlite.Dispose();
    }
}
