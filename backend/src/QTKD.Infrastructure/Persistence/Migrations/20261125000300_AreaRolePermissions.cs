using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Takes area creation away from operations staff and lets accounting and the board view areas.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261125000300_AreaRolePermissions")]
public partial class AreaRolePermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261125000300_AreaRolePermissions");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Role permissions are changed by forward migrations.");
}
