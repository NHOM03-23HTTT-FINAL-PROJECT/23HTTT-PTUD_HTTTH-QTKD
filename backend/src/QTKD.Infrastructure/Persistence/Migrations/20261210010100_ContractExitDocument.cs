using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261210010100_ContractExitDocument")]
public sealed class ContractExitDocument : Migration
{
    protected override void Up(MigrationBuilder builder) => MigrationSql.Run(builder, "20261210010100_ContractExitDocument");

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("Contract exit evidence must be retained.");
}
