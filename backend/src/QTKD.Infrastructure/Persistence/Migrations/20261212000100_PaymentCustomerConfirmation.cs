using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>Lets customer_response also keep the customer answers to payment statement figures.</summary>
[DbContext(typeof(QtkdDbContext))]
[Migration("20261212000100_PaymentCustomerConfirmation")]
public sealed class PaymentCustomerConfirmation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        MigrationSql.Run(migrationBuilder, "20261212000100_PaymentCustomerConfirmation");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Customer answers are kept by forward migrations.");
}
