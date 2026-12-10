using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence;

/// <summary>
/// Owner of the qtkd schema and its EF Core migrations (Persistence/Migrations). The model mirrors the tables,
/// columns, keys, foreign keys, plain indexes, sequences and enums. CHECK constraints, triggers, functions, RLS and
/// expression/partial indexes exist only in the migration SQL.
/// </summary>
public sealed class QtkdDbContext : DbContext
{
    public const string Schema = "qtkd";
    public const string HistoryTable = "ef_migrations_history";

    public QtkdDbContext(DbContextOptions<QtkdDbContext> options) : base(options)
    {
    }

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<AreaService> AreaServices => Set<AreaService>();
    public DbSet<AreaAssignment> AreaAssignments => Set<AreaAssignment>();
    public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<LoginSession> Sessions => Set<LoginSession>();
    public DbSet<PasswordOtp> PasswordOtps => Set<PasswordOtp>();
    public DbSet<RoleDefinition> Roles => Set<RoleDefinition>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> Grants => Set<RolePermission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <summary>Next value of a qtkd sequence (PostgreSQL only).</summary>
    public Task<long> NextValueAsync(string sequence, CancellationToken ct) =>
        Database.SqlQuery<long>($"SELECT nextval({Schema + "." + sequence}::regclass) AS \"Value\"").SingleAsync(ct);

    /// <summary>Database clock (clock_timestamp()), or UTC now outside PostgreSQL.</summary>
    public Task<DateTime> ClockTimestampAsync(CancellationToken ct) => Database.IsNpgsql()
        ? Database.SqlQuery<DateTime>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct)
        : Task.FromResult(DateTime.UtcNow);

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(RowLockInterceptor.Instance);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // The database only has the indexes the original DDL declared; EF must not add one per foreign key.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);
        b.ApplyConfigurationsFromAssembly(typeof(QtkdDbContext).Assembly,
            t => t.Namespace?.StartsWith("QTKD.Infrastructure.Persistence.Configurations", StringComparison.Ordinal) == true);

        if (Database.ProviderName?.Contains("Sqlite") == true)
        {
            UseSqliteTestShape(b);
            return;
        }

        b.HasSequence<long>("customer_code_seq");
        b.HasSequence<long>("service_code_seq");
        b.HasSequence<long>("contract_code_seq");
        b.HasSequence<long>("price_list_code_seq");
        b.HasSequence<long>("appendix_code_seq").HasMin(1).HasMax(999999);
        b.HasSequence<long>("output_line_code_seq");
        b.HasSequence<long>("output_unlock_code_seq");
    }

    // Offline tests only: SQLite has no PostgreSQL enums, column types, default functions or sequences.
    private static void UseSqliteTestShape(ModelBuilder b)
    {
        foreach (var entity in b.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnType(null);
                property.SetDefaultValueSql(null);
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type.IsEnum)
                    property.SetValueConverter((ValueConverter)Activator.CreateInstance(
                        typeof(EnumToStringConverter<>).MakeGenericType(type), [null])!);
            }
        }
    }
}
