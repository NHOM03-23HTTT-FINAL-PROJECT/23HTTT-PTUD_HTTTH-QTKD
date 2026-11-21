using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

public partial class CustomerPriceWorkflows : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        MigrationSql.Run(migrationBuilder, "20261120000100_CustomerDirectory");
        MigrationSql.Run(migrationBuilder, "20261120000100_PriceEffectivity");
        MigrationSql.Run(migrationBuilder, "20261120000100_PriceNotifications");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Contact history and official delivery records are preserved by forward migrations.");
}
