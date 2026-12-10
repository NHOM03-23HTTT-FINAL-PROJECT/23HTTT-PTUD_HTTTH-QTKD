using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Details, withdrawal and evidence of revision requests for payment statements.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261211000100_PaymentRevisionRequest")]
public sealed class PaymentRevisionRequest : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261211000100_PaymentRevisionRequest");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Revision requests are kept by forward migrations.");
}
