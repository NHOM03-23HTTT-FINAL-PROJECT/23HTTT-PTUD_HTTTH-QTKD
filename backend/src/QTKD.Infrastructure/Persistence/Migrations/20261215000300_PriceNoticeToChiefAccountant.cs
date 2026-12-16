using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261215000300_PriceNoticeToChiefAccountant")]
public sealed class PriceNoticeToChiefAccountant : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261215000300_PriceNoticeToChiefAccountant");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Reverting would again notify accounting staff who cannot open price lists.");
}
