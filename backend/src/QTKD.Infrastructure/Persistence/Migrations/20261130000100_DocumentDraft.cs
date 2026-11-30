using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets a contract or appendix being created or edited be autosaved as a draft.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261130000100_DocumentDraft")]
public sealed class DocumentDraft : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261130000100_DocumentDraft");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE qtkd.document_draft;");
}
