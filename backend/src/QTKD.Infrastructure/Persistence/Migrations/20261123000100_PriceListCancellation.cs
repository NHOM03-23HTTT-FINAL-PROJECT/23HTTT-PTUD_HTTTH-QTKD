using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Cancels unapproved price lists with their contract and queues the customer cancellation notice.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261123000100_PriceListCancellation")]
public partial class PriceListCancellation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261123000100_PriceListCancellation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price list guards are changed by forward migrations.");
}
