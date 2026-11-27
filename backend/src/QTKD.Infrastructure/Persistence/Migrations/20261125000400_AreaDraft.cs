using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets an area being created or edited be autosaved as a draft.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261125000400_AreaDraft")]
public partial class AreaDraft : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261125000400_AreaDraft");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Area drafts are changed by forward migrations.");
}
