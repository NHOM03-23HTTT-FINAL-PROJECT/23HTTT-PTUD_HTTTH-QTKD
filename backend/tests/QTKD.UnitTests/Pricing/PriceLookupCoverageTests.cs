using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Pricing;

public sealed class PriceLookupCoverageTests
{
    [Fact]
    public async Task Lookup_splits_versions_and_retains_overlaps_and_gaps()
    {
        var scope = new PriceScope(Guid.NewGuid(), "HD-1", Guid.NewGuid(), "Container handling", null, null);
        var prices = new ApplicablePrice[]
        {
            new(scope, "BG-1", 1, 100m, 8m, "TEU", Day(1), Day(11)),
            new(scope, "BG-2", 2, 110m, 10m, "TEU", Day(10), Day(18))
        };
        var lookup = new PriceLookupService(new CoverageRepository(new([scope], prices)));
        var actor = new Actor(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Test");
        var filter = new PriceLookupFilter(null, "HD-1", null, null, null, null, Day(5), Day(20));

        var result = await lookup.Coverage(actor, filter, CancellationToken.None);

        Assert.Collection(result,
            row => Check(row, 5, 9, "Applied", "BG-1"),
            row => Check(row, 10, 11, "Overlap", "BG-1", "BG-2"),
            row => Check(row, 12, 18, "Applied", "BG-2"),
            row => Check(row, 19, 20, "Gap"));
        Assert.Equal(10m, result[2].Prices[0].TaxRate);
    }

    [Fact]
    public async Task Service_price_covers_an_area_except_while_the_area_has_its_own_price()
    {
        var scope = new PriceScope(Guid.NewGuid(), "HD-1", Guid.NewGuid(), "Container handling", Guid.NewGuid(), "Yard");
        var prices = new ApplicablePrice[]
        {
            new(scope with { AreaId = null, Area = null }, "BG-ALL", 1, 100m, 8m, "TEU", Day(1), Day(20)),
            new(scope, "BG-YARD", 1, 90m, 8m, "TEU", Day(1), Day(9))
        };
        var lookup = new PriceLookupService(new CoverageRepository(new([scope], prices)));
        var actor = new Actor(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Test");

        var result = await lookup.Coverage(actor, new(null, "HD-1", null, null, null, null, Day(5), Day(15)), CancellationToken.None);

        Assert.Collection(result,
            row => Check(row, 5, 9, "Applied", "BG-YARD"),
            row => Check(row, 10, 15, "Applied", "BG-ALL"));
    }

    [Fact]
    public async Task Lookup_rejects_roles_outside_the_price_scope()
    {
        var lookup = new PriceLookupService(new CoverageRepository(new([], [])));
        var actor = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Test");
        var filter = new PriceLookupFilter(null, "HD-1", null, null, null, null, Day(1), Day(1));

        var error = await Assert.ThrowsAsync<BusinessException>(() => lookup.Coverage(actor, filter, CancellationToken.None));

        Assert.Equal(403, error.Status);
    }

    private static DateOnly Day(int day) => new(2026, 11, day);

    private static void Check(PriceCoverage result, int start, int end, string status, params string[] codes)
    {
        Assert.Equal(Day(start), result.From);
        Assert.Equal(Day(end), result.To);
        Assert.Equal(status, result.Status);
        Assert.Equal(codes, result.Prices.Select(price => price.Code));
    }

    private sealed class CoverageRepository(PriceCoverageData data) : IPriceLookupRepository
    {
        public Task<PriceCoverageData> Coverage(Actor actor, PriceLookupFilter filter, DateOnly from, DateOnly to, CancellationToken ct)
            => Task.FromResult(data);
        public Task<PriceLookupOptions> Options(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceLookupPage> List(Actor actor, PriceLookupFilter filter, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceVersionHistory> History(Actor actor, string code, CancellationToken ct) => throw new NotSupportedException();
    }
}
