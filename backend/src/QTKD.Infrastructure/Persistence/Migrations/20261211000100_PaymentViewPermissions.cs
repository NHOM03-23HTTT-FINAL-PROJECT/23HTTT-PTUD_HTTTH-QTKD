using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261211000100_PaymentViewPermissions")]
public sealed class PaymentViewPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261211000100_PaymentViewPermissions");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Role permissions are changed by forward migrations.");
}
