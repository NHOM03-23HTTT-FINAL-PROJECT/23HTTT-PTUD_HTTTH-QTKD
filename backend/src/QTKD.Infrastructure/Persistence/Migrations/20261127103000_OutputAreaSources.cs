using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261127103000_OutputAreaSources")]
public sealed class OutputAreaSources : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127103000_OutputAreaSources");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Signed output handovers are retained for audit.");
}
