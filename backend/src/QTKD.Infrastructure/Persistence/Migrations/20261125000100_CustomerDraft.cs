using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets a customer be autosaved as an incomplete Draft and keeps unsaved edits per user.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261125000100_CustomerDraft")]
public partial class CustomerDraft : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261125000100_CustomerDraft");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Customer guards are changed by forward migrations.");
}
