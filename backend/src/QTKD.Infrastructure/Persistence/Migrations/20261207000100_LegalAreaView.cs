using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets the legal department view areas.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261207000100_LegalAreaView")]
public partial class LegalAreaView : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261207000100_LegalAreaView");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Role permissions are changed by forward migrations.");
}
