using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000300_AreaHandoverReferencePeriod")]
public sealed class AreaHandoverReferencePeriod : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000300_AreaHandoverReferencePeriod");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Later handovers may reuse a document number in different periods.");
}
