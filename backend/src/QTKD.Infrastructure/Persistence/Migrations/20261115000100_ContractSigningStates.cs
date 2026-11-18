using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261115000100_ContractSigningStates")]
public sealed class ContractSigningStates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261115000100_ContractSigningStates", suppressTransaction: true);
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
