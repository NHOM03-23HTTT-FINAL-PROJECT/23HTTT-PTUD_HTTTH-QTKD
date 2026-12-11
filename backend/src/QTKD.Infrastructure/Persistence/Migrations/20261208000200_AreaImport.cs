using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Record of each committed spreadsheet import of areas.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261208000200_AreaImport")]
public sealed class AreaImportTable : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261208000200_AreaImport");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Area imports are retained for audit.");
}
