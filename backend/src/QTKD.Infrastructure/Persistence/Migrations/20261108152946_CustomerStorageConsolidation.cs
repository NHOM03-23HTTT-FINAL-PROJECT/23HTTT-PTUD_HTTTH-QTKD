using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QTKD.Infrastructure.Persistence.Migrations;

public partial class CustomerStorageConsolidation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261108152946_CustomerStorageConsolidation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Customer data and receipts were consolidated into shared storage. Use a reviewed forward migration to preserve history.");
}
