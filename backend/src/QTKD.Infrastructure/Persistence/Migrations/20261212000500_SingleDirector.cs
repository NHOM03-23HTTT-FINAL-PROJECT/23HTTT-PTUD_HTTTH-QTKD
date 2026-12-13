using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000500_SingleDirector")]
public sealed class SingleDirector : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000500_SingleDirector");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Merged director accounts and reassigned approval steps cannot be separated again.");
}
