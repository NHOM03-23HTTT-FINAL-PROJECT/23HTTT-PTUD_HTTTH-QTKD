using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261127100200_OutputRejectExceptions")]
public sealed class OutputRejectExceptions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127100200_OutputRejectExceptions");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Output workflow data is changed by forward migrations.");
}
