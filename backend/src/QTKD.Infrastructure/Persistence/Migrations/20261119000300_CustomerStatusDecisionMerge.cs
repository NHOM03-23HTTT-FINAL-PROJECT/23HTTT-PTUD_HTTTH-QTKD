using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QTKD.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerStatusDecisionMerge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            MigrationSql.Run(migrationBuilder, "20261119000300_CustomerStatusDecisionMerge");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Older status decisions are only kept in audit_log after this merge; restore a backup to roll back.");
    }
}
