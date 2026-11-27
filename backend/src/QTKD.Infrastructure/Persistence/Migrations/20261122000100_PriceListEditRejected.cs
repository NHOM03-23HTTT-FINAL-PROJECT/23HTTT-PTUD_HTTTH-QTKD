using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Allows content edits of a Rejected price list.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261122000100_PriceListEditRejected")]
public partial class PriceListEditRejected : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261122000100_PriceListEditRejected");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price list guards are changed by forward migrations.");
}
