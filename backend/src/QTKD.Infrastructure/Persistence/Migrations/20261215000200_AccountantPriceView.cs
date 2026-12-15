using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261215000200_AccountantPriceView")]
public sealed class AccountantPriceView : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261215000200_AccountantPriceView");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Price list access of accounting staff is changed by forward migrations.");
}
