using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Idempotent forward migration adding issued_file_id and issued_file_sha256, backfilling from matching outbox/audit evidence, and restoring immutability triggers.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261211000100_PaymentIssuedFileIntegrity")]
public sealed class PaymentIssuedFileIntegrity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261211000100_PaymentIssuedFileIntegrity");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Payment issued file integrity schema changes are kept by forward migrations.");
}
