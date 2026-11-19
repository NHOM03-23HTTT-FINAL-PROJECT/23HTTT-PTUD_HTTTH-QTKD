using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

public partial class OutputWorkflow : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261119000500_OutputWorkflow");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Output versions and evidence are preserved by forward migrations.");
}
