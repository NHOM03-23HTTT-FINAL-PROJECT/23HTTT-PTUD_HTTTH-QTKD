using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261216000100_PaymentBoardSignApproval")]
public sealed class PaymentBoardSignApproval : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261216000100_PaymentBoardSignApproval");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Payment approval routes and captured signatures must be retained.");
}
