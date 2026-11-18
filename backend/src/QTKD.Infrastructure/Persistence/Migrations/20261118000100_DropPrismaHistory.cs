using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261118000100_DropPrismaHistory")]
public sealed class DropPrismaHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261118000100_DropPrismaHistory");
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("The old Prisma history table is not restored.");
}
