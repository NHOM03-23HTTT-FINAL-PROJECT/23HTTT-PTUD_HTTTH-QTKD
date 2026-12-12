using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Permission for the board to decide payment revision requests.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261211000200_PaymentRevisionDecision")]
public sealed class PaymentRevisionDecision : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261211000200_PaymentRevisionDecision");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Permissions are kept by forward migrations.");
}
