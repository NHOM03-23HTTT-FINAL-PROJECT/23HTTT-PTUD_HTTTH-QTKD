using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Moves autosaved drafts of areas, customers and price lists into document_draft and restores the record tables.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261130000200_DraftsInOneTable")]
public sealed class DraftsInOneTable : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261130000200_DraftsInOneTable");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Drafts are changed by forward migrations.");
}
