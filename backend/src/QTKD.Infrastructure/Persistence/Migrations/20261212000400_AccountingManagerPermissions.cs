using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000400_AccountingManagerPermissions")]
public sealed class AccountingManagerPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000400_AccountingManagerPermissions");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("The accounting manager role is retained by forward migrations.");
}
