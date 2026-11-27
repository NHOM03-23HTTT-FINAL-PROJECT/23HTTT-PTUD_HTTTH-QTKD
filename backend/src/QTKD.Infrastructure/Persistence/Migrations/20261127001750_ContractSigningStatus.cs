using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QTKD.Infrastructure.Persistence.Migrations;

public partial class ContractSigningStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261127001750_ContractSigningStatus", suppressTransaction: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new System.NotSupportedException("PostgreSQL enum additions cannot be safely reversed with existing records.");
}