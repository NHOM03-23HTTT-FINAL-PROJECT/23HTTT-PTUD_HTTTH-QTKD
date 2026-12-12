using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets a payment revision request be withdrawn without a decision time.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000100_PaymentRevisionWithdrawal")]
public sealed class PaymentRevisionWithdrawal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000100_PaymentRevisionWithdrawal");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Constraints are changed by forward migrations.");
}
