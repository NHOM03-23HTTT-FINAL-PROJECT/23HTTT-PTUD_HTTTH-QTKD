using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Renewal proposals and non-renewal decisions.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000100_ContractRenewal")]
public sealed class ContractRenewal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000100_ContractRenewal");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Renewal decisions are retained for audit.");
}
