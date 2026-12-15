using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261215000100_CompanySignsFirst")]
public sealed class CompanySignsFirst : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261215000100_CompanySignsFirst");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("The previous order would reject sessions the company has already signed.");
}
