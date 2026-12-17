using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261216000100_CustomerDraftKeySeparator")]
public sealed class CustomerDraftKeySeparator : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261216000100_CustomerDraftKeySeparator");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Customer edit drafts would again be rejected by the key format.");
}
