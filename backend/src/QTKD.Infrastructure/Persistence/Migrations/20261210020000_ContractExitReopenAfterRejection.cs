using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261210020000_ContractExitReopenAfterRejection")]
public sealed class ContractExitReopenAfterRejection : Migration
{
    protected override void Up(MigrationBuilder builder) => MigrationSql.Run(builder, "20261210020000_ContractExitReopenAfterRejection");

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("Contract exit evidence must be retained.");
}
