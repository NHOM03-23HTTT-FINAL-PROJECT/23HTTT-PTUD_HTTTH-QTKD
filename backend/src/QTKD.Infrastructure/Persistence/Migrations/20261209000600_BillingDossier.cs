using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets accounting complete billing for suspended customers and keeps its checks of lines performed after the suspension.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000600_BillingDossier")]
public sealed class BillingDossier : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000600_BillingDossier");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Billing checks are retained for audit.");
}
