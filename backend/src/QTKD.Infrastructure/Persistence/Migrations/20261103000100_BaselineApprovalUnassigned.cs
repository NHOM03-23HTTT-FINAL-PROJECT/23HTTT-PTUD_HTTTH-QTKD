using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QTKD.Infrastructure.Persistence.Migrations
{
    /// <summary>Baseline migration: runs Migrations/Sql/202611030001_approval_unassigned.sql.</summary>
    [DbContext(typeof(QtkdDbContext))]
    [Migration("20261103000100_BaselineApprovalUnassigned")]
    public partial class BaselineApprovalUnassigned : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => MigrationSql.Run(migrationBuilder, "202611030001_approval_unassigned");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("Baseline migrations are not reversible; restore from backup instead.");
    }
}
