using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261219000200_TerminationCancelsPriceLists")]
public sealed class TerminationCancelsPriceLists : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261219000200_TerminationCancelsPriceLists");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Restore the previous price-list triggers from 20261130000200_DraftsInOneTable and 20261123000100_PriceListCancellation.");
}
