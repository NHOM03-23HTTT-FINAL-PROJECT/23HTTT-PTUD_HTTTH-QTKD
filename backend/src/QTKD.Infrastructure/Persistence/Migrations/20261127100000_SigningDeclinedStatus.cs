using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the Declined signing status; committed on its own before the constraint uses it.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261127100000_SigningDeclinedStatus")]
public partial class SigningDeclinedStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127100000_SigningDeclinedStatus", suppressTransaction: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
