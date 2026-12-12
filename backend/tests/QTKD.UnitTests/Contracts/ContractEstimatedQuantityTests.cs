using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class ContractEstimatedQuantityTests
{
    private static ContractDraft Draft(decimal? quantity) => new()
    {
        CustomerCode = "KH-1",
        Title = "Hợp đồng dịch vụ",
        ContractType = "Dịch vụ",
        SourceMode = "blank",
        EffectiveFrom = "2026-12-01",
        EffectiveTo = "2027-01-01",
        Value = "1000",
        PaymentTerm = "Sau nghiệm thu",
        Content = "Phạm vi dịch vụ",
        Services = [new() { Id = "line-1", ServiceCode = "DV-1", EstimatedQuantity = quantity }]
    };

    [Fact]
    public void Estimate_is_optional_and_accepts_three_decimal_places()
    {
        Assert.Equal(1000m, ContractValidator.Validate(Draft(null)));
        Assert.Equal(1000m, ContractValidator.Validate(Draft(10.125m)));
    }

    [Fact]
    public void Invalid_estimate_is_rejected()
    {
        foreach (var quantity in new[] { -1m, 0.0001m, 1000000000000m })
            Assert.Equal("VALIDATION", Assert.Throws<BusinessException>(() => ContractValidator.Validate(Draft(quantity))).Code);
    }
}
