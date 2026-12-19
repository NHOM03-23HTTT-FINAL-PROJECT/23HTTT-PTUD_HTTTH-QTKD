using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261219000100_ServicePriceLines")]
public sealed class ServicePriceLines : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261219000100_ServicePriceLines");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price lines without an area would no longer match their contract items.");
}
