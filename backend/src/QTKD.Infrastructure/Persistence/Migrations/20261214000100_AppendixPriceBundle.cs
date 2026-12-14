using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261214000100_AppendixPriceBundle")]
public sealed class AppendixPriceBundle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261214000100_AppendixPriceBundle");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("The previous guards would reject price lists already bundled with appendices.");
}
