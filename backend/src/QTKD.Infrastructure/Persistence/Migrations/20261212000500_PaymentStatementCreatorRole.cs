using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000500_PaymentStatementCreatorRole")]
public sealed class PaymentStatementCreatorRole : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000500_PaymentStatementCreatorRole");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Dropping the creator role would lose historical approval routing.");
}
