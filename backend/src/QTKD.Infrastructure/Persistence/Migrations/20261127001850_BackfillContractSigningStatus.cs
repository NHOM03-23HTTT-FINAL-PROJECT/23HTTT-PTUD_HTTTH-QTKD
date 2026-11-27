using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Moves documents with a live, evidence-pinned signing session from Approved to Signing.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261127001850_BackfillContractSigningStatus")]
public partial class BackfillContractSigningStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127001850_BackfillContractSigningStatus");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Signing status backfill is changed by forward migrations.");
}
