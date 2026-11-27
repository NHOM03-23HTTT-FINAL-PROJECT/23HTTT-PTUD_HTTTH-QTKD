using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Requires a reason on declined signing sessions.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261127100100_SigningDeclinedReason")]
public partial class SigningDeclinedReason : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127100100_SigningDeclinedReason");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Signing constraints are changed by forward migrations.");
}
