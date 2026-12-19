using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261219000100_SalesManagerChangesTaxCode")]
public sealed class SalesManagerChangesTaxCode : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261219000100_SalesManagerChangesTaxCode");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DELETE FROM qtkd.role_permission WHERE role = 'SalesManager' AND permission_code = 'customers.change-tax';");
}
