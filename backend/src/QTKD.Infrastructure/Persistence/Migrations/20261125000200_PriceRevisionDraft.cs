using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Requires the adjustment reason once an autosaved price version leaves Draft.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261125000200_PriceRevisionDraft")]
public partial class PriceRevisionDraft : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261125000200_PriceRevisionDraft");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price list guards are changed by forward migrations.");
}
