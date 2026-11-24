using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class OperationsStaffDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Staff = new(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "NV");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private static OperationsTaskRow Row(string type, string code, string kind, int daysAgo) =>
        new(type, code, "Tên", "Chủ thể", kind, code, Now.AddDays(-daysAgo));

    [Fact]
    public async Task Returned_period_comes_before_other_work_and_incomplete_areas_are_counted()
    {
        var repository = new FakeOperationsRepository([Row("Area", "KV-4", "AreaIncomplete", 9), Row("VolumePeriod", "T11", "VolumeException", 3), Row("VolumePeriod", "T10", "VolumeReturned", 2)], []);
        var result = await new OperationsStaffDashboardService(repository, new FakeClock()).Get(Staff, default);

        Assert.Equal(["T10", "KV-4", "T11"], result.Tasks.Select(t => t.Code));
        Assert.Equal(new OperationsStaffCounts(Areas: 6, ActiveAreas: 5, OpenPeriods: 4, IncompleteAreas: 1), result.Counts);
        Assert.Equal("2026-11", repository.CurrentPeriod);
        Assert.All(result.Tasks, t => Assert.Equal("Theo khu vực", t.Assignment));
    }

    [Fact]
    public async Task Submitted_period_waits_for_the_manager_and_is_flagged_when_nobody_is_assigned()
    {
        var waiting = new OperationsWaitingRow[] { new("T10", "T", "Khu vực KV-1", "p1", Now.AddDays(-1), "Võ Thanh Sơn"), new("T09", "T", "Khu vực KV-2", "p2", Now.AddDays(-2), null) };
        var result = await new OperationsStaffDashboardService(new FakeOperationsRepository([], waiting), new FakeClock()).Get(Staff, default);

        Assert.Equal(["T09", "T10"], result.Waiting.Select(w => w.Code));
        Assert.True(result.Waiting[0].Unassigned);
        Assert.False(result.Waiting[1].Unassigned);
        Assert.All(result.Waiting, w => Assert.False(w.CanWithdraw));
    }

    [Fact]
    public async Task Only_operations_staff_can_read_the_dashboard()
    {
        var manager = new Actor(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "TP");
        var error = await Assert.ThrowsAsync<BusinessException>(() => new OperationsStaffDashboardService(new FakeOperationsRepository([], []), new FakeClock()).Get(manager, default));
        Assert.Equal(403, error.Status);
    }
}
