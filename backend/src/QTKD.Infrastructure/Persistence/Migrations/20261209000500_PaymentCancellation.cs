using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the permissions to request and to decide cancellation requests, and keeps one pending request per statement.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000500_PaymentCancellation")]
public partial class PaymentCancellation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000500_PaymentCancellation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Role permissions are changed by forward migrations.");
}
