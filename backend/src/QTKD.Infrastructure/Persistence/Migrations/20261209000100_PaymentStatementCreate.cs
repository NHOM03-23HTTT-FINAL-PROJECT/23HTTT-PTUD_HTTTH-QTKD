using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the statement code and the locked volume revision, and lets accounting create payment statements.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000100_PaymentStatementCreate")]
public sealed class PaymentStatementCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000100_PaymentStatementCreate");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Payment statement codes are kept by forward migrations.");
}
