using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Adds the permission to view a customer's change history, granted to the sales manager and the system admin.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261208000900_CustomerHistoryPermission")]
public partial class CustomerHistoryPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261208000900_CustomerHistoryPermission");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Role permissions are changed by forward migrations.");
}
