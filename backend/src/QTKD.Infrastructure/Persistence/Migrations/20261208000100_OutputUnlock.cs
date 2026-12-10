using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261208000100_OutputUnlock")]
public sealed class OutputUnlock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261208000100_OutputUnlock");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Output unlock history is preserved by forward migrations.");
}
