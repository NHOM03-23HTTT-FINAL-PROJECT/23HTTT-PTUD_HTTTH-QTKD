using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000400_ContractItemEstimatedQuantity")]
public sealed class ContractItemEstimatedQuantity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "estimated_quantity", schema: "qtkd", table: "contract_item",
            type: "numeric(15,3)", precision: 15, scale: 3, nullable: true);
        migrationBuilder.AddCheckConstraint(
            name: "contract_item_estimated_quantity_nonnegative", schema: "qtkd",
            table: "contract_item", sql: "estimated_quantity >= 0");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "contract_item_estimated_quantity_nonnegative", schema: "qtkd", table: "contract_item");
        migrationBuilder.DropColumn(name: "estimated_quantity", schema: "qtkd", table: "contract_item");
    }
}
