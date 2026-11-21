using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261119000100_PriceListStates")]
public sealed class PriceListStates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261119000100_PriceListStates", suppressTransaction: true);
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
