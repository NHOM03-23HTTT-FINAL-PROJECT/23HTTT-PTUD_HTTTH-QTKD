using System.Text.Json;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ApprovedPaymentSnapshotTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MatchesBothStoredApprovalFormatsAndRejectsChangedAmount(bool nested)
    {
        var payment = new PaymentStatement
        {
            StatementId = Guid.NewGuid(),
            ContractId = Guid.NewGuid(),
            BillingPeriod = "2026-11",
            PriceListId = Guid.NewGuid(),
            VolumePeriodId = Guid.NewGuid(),
            VolumePeriodVersionId = Guid.NewGuid(),
            CustomerNameSnapshot = "Công ty Demo",
            TaxCodeSnapshot = "0000000000",
            AddressSnapshot = "Địa chỉ Demo",
            RepresentativeSnapshot = "Đại diện Demo",
            Subtotal = 100,
            TaxAmount = 10,
            TotalAmount = 110,
        };
        var line = new PaymentStatementLine
        {
            LineId = Guid.NewGuid(), PriceListLineId = Guid.NewGuid(), VolumeLineId = Guid.NewGuid(),
            Quantity = 1, UnitPrice = 100, Amount = 100, IsMandatory = true,
        };
        var snapshot = new Dictionary<string, object?>
        {
            ["statementId"] = payment.StatementId,
            ["contractId"] = payment.ContractId,
            ["billingPeriod"] = payment.BillingPeriod,
            ["subtotal"] = payment.Subtotal,
            ["taxAmount"] = payment.TaxAmount,
            ["totalAmount"] = payment.TotalAmount,
            ["lines"] = new[] { new { line.LineId, line.PriceListLineId, line.VolumeLineId, line.Quantity,
                line.UnitPrice, line.Amount, line.IsMandatory } },
        };
        if (nested)
        {
            snapshot["priceList"] = new { payment.PriceListId, VersionNo = 1 };
            snapshot["volume"] = new { payment.VolumePeriodId, payment.VolumePeriodVersionId, VolumeRevision = 2 };
            snapshot["customer"] = new { Name = payment.CustomerNameSnapshot, TaxCode = payment.TaxCodeSnapshot,
                Address = payment.AddressSnapshot, Representative = payment.RepresentativeSnapshot };
        }
        else
        {
            snapshot["priceListId"] = payment.PriceListId;
            snapshot["priceVersion"] = 1;
            snapshot["volumePeriodId"] = payment.VolumePeriodId;
            snapshot["volumeRevision"] = 2;
            snapshot["customerNameSnapshot"] = payment.CustomerNameSnapshot;
            snapshot["taxCodeSnapshot"] = payment.TaxCodeSnapshot;
            snapshot["addressSnapshot"] = payment.AddressSnapshot;
            snapshot["representativeSnapshot"] = payment.RepresentativeSnapshot;
        }
        var stored = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.True(ApprovedPaymentSnapshot.Matches(stored, payment, [line], 2, 1));
        Assert.False(ApprovedPaymentSnapshot.Matches(stored, payment, [line], 3, 1));
        line.Amount = 101;
        Assert.False(ApprovedPaymentSnapshot.Matches(stored, payment, [line], 2, 1));
    }
}
