using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>SYS-PRC-03: official delivery log shows sender, recipient and content version.</summary>
public partial class PriceOfficialLog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261121000100_PriceOfficialLog");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Official delivery records are preserved by forward migrations.");
}
