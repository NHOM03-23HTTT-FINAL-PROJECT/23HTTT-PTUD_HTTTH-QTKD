using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Stores who checked the prices, what the customer answered and the completion note of a reconciliation.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261210000200_PriceReconciliation")]
public sealed class PriceReconciliation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261210000200_PriceReconciliation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Reconciliation results are kept by forward migrations.");
}
