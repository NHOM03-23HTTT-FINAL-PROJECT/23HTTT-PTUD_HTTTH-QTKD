using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261207035134_ContractExitRequests")]
public sealed class ContractExitRequests : Migration
{
    protected override void Up(MigrationBuilder builder) => MigrationSql.Run(builder, "20261207035134_ContractExitRequests");

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("Contract exit evidence must be retained.");
}
