using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the Terminated contract status; committed on its own before later migrations use it.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261210010000_ContractTerminatedStatus")]
public sealed class ContractTerminatedStatus : Migration
{
    protected override void Up(MigrationBuilder builder) =>
        MigrationSql.Run(builder, "20261210010000_ContractTerminatedStatus", suppressTransaction: true);

    protected override void Down(MigrationBuilder builder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
