using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Tracks the volume reconciliation request of a payment statement and who may send and answer it.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261210000100_VolumeReconciliation")]
public sealed class VolumeReconciliation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261210000100_VolumeReconciliation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Volume reconciliation results are kept by forward migrations.");
}
