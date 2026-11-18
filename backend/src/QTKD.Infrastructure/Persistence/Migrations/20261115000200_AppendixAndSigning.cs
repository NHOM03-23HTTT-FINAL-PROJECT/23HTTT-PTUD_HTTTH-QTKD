using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QtkdDbContext))]
[Migration("20261115000200_AppendixAndSigning")]
public partial class AppendixAndSigning : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261115000200_AppendixAndSigning");
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("This additive migration retains signed evidence and audit history; restore a backup to roll back.");
}
