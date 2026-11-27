using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets a Draft price list be stored with an empty period and empty line prices.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261124000100_PriceDraftIncomplete")]
public partial class PriceDraftIncomplete : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261124000100_PriceDraftIncomplete");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price list guards are changed by forward migrations.");
}
