using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QTKD.Infrastructure.Persistence.Migrations;

public partial class BackfillContractSigningStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127001850_BackfillContractSigningStatus");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new System.NotSupportedException("Signing state cannot be reverted independently of the current signing session.");
}