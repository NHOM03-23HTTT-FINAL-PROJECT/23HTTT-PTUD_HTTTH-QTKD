using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the Signing contract status; committed on its own before the backfill uses it.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261127001750_ContractSigningStatus")]
public partial class ContractSigningStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127001750_ContractSigningStatus", suppressTransaction: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
