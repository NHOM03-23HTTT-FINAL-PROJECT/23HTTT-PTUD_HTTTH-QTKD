using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets attachment rows belong to a renewal proposal.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261209000050_RenewalAttachmentType")]
public sealed class RenewalAttachmentType : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261209000050_RenewalAttachmentType");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}
