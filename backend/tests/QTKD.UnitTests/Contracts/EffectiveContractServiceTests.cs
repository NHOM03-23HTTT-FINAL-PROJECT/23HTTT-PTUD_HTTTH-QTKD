using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class EffectiveContractServiceTests
{
    private readonly FakeRepository repository = new();
    private readonly Actor actor = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Owner");

    [Fact]
    public async Task Form_can_request_services_on_the_appendix_start_date()
    {
        var service = new EffectiveContractService(repository, new Clock());
        await service.Get(actor, "HD-1", default, "2027-01-15");
        Assert.Equal(new DateOnly(2027, 1, 15), repository.Date);
    }

    [Fact]
    public async Task Existing_requests_still_use_the_Vietnam_business_date()
    {
        var service = new EffectiveContractService(repository, new Clock());
        await service.Get(actor, "HD-1", default);
        Assert.Equal(new DateOnly(2026, 11, 18), repository.Date);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("18/11/2026")]
    [InlineData("")]
    public async Task Invalid_projection_dates_do_not_query_the_repository(string at)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => new EffectiveContractService(repository, new Clock()).Get(actor, "HD-1", default, at));
        Assert.Equal("VALIDATION", error.Code);
        Assert.Null(repository.Date);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.Parse("2026-11-17T20:00:00Z");
    }
    private sealed class FakeRepository : IContractEffectiveRepository
    {
        public DateOnly? Date { get; private set; }
        public Task<EffectiveContractRecord> GetAsync(Actor actor, string code, DateOnly at, CancellationToken ct)
        {
            Date = at;
            return Task.FromResult(new EffectiveContractRecord(Guid.NewGuid(), code, 1, "Active", at, at, true, "", [], []));
        }
    }
}
