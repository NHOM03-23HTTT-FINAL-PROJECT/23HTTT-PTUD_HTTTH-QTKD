using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261215000400_BoardStepForPendingRounds")]
public sealed class BoardStepForPendingRounds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261215000400_BoardStepForPendingRounds");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Reverting would again leave the Board step without an approver.");
}
