using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets an adjustment statement be drafted while its original stays signed.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000200_PaymentAdjustment")]
public sealed class PaymentAdjustment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000200_PaymentAdjustment");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Indexes are changed by forward migrations.");
}
