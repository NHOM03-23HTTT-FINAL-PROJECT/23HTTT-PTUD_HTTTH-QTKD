using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds payment statement content version, submission note, issuer accountability, immutability guards and approval grants.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000200_PaymentApprovalAndIssue")]
public sealed class PaymentApprovalAndIssue : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000200_PaymentApprovalAndIssue");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Payment approval and issuance schema changes are kept by forward migrations.");
}
