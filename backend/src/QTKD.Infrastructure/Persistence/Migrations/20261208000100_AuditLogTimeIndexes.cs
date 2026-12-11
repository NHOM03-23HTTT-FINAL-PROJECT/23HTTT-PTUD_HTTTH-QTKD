using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Indexes the audit log by time and by actor and time.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261208000100_AuditLogTimeIndexes")]
public partial class AuditLogTimeIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261208000100_AuditLogTimeIndexes");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Indexes are changed by forward migrations.");
}
