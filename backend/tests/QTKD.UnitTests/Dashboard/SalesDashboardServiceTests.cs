using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class SalesDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Sales = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeRepository(IReadOnlyList<SalesTaskRow> tasks, IReadOnlyList<SalesWaitingRow> waiting) : ISalesDashboardRepository
    {
        public Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid owner, DateOnly today, DateOnly horizon, CancellationToken ct) => Task.FromResult(tasks);
        public Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid owner, CancellationToken ct) => Task.FromResult(waiting);
        public Task<IReadOnlyList<SalesContractRow>> LatestContractsAsync(Guid owner, int size, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesContractRow>>([]);
        public Task<IReadOnlyList<SalesProgressStepRow>> LatestProgressAsync(Guid owner, CancellationToken ct) => Task.FromResult<IReadOnlyList<SalesProgressStepRow>>([]);
    }

    private static SalesTaskRow Row(string type, string code, string kind, int daysAgo, int? dueInDays = null) =>
        new(type, code, "Tên", "Khách hàng", kind, null, Now.AddDays(-daysAgo), dueInDays is int d ? DateOnly.FromDateTime(Now).AddDays(d) : null);

    private static SalesDashboardService Service(IReadOnlyList<SalesTaskRow> tasks, IReadOnlyList<SalesWaitingRow>? waiting = null) =>
        new(new FakeRepository(tasks, waiting ?? []), new FakeClock());

    [Fact]
    public async Task Tasks_are_ordered_by_priority_then_oldest_first()
    {
        var result = await Service([
            Row("Contract", "HD-1", "Draft", 9),
            Row("Contract", "HD-2", "Revision", 4),
            Row("Contract", "HD-3", "Sign", 20),
            Row("Contract", "HD-4", "Expiring", 1, dueInDays: 12),
            Row("PriceList", "BG-1", "Revision", 8),
        ]).Get(Sales, default);

        Assert.Equal(["HD-4", "HD-3", "BG-1", "HD-2", "HD-1"], result.Tasks.Select(t => t.Code));
        Assert.Equal([1, 3, 4, 4, 5], result.Tasks.Select(t => t.Priority));
        Assert.Equal(12, result.Tasks[0].DueInDays);
    }

    [Fact]
    public async Task Official_price_list_is_urgent_only_once_its_start_date_has_come()
    {
        var result = await Service([
            Row("PriceList", "BG-1", "PriceOfficial", 2, dueInDays: 0),
            Row("PriceList", "BG-2", "PriceOfficial", 2, dueInDays: 8),
        ]).Get(Sales, default);

        Assert.Equal(1, result.Tasks.Single(t => t.Code == "BG-1").Priority);
        Assert.Equal(3, result.Tasks.Single(t => t.Code == "BG-2").Priority);
    }

    [Fact]
    public async Task Counts_match_the_rows_they_open()
    {
        var waiting = new SalesWaitingRow[]
        {
            new("Contract", "HD-8", "T", "K", "Review", "Submitted", "Rà soát kinh doanh", null, Now.AddDays(-2)),
            new("PriceList", "BG-8", "T", "K", "Review", "Submitted", "Trưởng phòng Kinh doanh", "A", Now.AddDays(-1)),
        };
        var result = await Service([
            Row("Contract", "HD-1", "Draft", 1),
            Row("Appendix", "PL-1", "Draft", 1),
            Row("PriceList", "BG-1", "PriceSend", 1),
            Row("Contract", "HD-2", "Revision", 1),
            Row("Contract", "HD-3", "Rejected", 1),
            Row("Contract", "HD-4", "Expiring", 1, dueInDays: 5),
            Row("PriceList", "BG-2", "PriceExpiring", 1, dueInDays: 5),
        ], waiting).Get(Sales, default);

        Assert.Equal(new SalesDashboardCounts(Expiring: 1, NeedsRevision: 1, PriceTasks: 2, InReview: 1, Draft: 2), result.Counts);
        Assert.Equal(7, result.Tasks.Count);
        Assert.Equal(2, result.Waiting.Count);
    }

    [Fact]
    public async Task Submitted_contract_can_be_withdrawn_and_unassigned_step_is_flagged()
    {
        var result = await Service([], [
            new SalesWaitingRow("Contract", "HD-1", "T", "K", "Review", "Submitted", "Rà soát kinh doanh", null, Now.AddDays(-3)),
            new SalesWaitingRow("Contract", "HD-2", "T", "K", "Review", "UnderReview", "Rà soát pháp lý", "Người duyệt", Now.AddDays(-3)),
        ]).Get(Sales, default);

        var first = result.Waiting.Single(w => w.Code == "HD-1");
        var second = result.Waiting.Single(w => w.Code == "HD-2");
        Assert.True(first.CanWithdraw);
        Assert.True(first.Unassigned);
        Assert.False(second.CanWithdraw);
        Assert.False(second.Unassigned);
    }

    [Fact]
    public async Task Only_sales_staff_can_read_the_dashboard()
    {
        var manager = new Actor(Guid.NewGuid(), "SalesManager", Guid.NewGuid(), "TP");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service([]).Get(manager, default));
        Assert.Equal(403, error.Status);
    }
}
