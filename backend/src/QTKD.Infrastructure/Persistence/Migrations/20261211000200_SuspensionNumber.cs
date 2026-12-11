using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Keys accounting's billing checks by the customer's suspension number.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261211000200_SuspensionNumber")]
public sealed class SuspensionNumber : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261211000200_SuspensionNumber");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Billing checks are retained for audit.");
}
