using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class OperationsManagerDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Manager = new(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "TP");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private static OperationsTaskRow Row(string type, string code, string kind, int daysAgo, string? person = null, int? dueInDays = null) =>
        new(type, code, "Tên", "Chủ thể", kind, code, Now.AddDays(-daysAgo), person, dueInDays is int d ? DateOnly.FromDateTime(Now).AddDays(d) : null);

    private static OperationsManagerDashboardService Service(IReadOnlyList<OperationsTaskRow> tasks, IReadOnlyList<OperationsWaitingRow>? waiting = null) =>
        new(new FakeOperationsRepository(tasks, waiting ?? []), new FakeClock());

    [Fact]
    public async Task Expiring_assignment_comes_first_then_unassigned_areas_then_lock_requests()
    {
        var result = await Service([
            Row("Area", "KV-S", "AreaSuspended", 2),
            Row("VolumePeriod", "T10", "VolumeLock", 1, "Đỗ Văn Khoa"),
            Row("Area", "KV-U", "AreaUnassigned", 8),
            Row("Area", "KV-E", "AreaAssignmentExpiring", 30, "Đỗ Văn Khoa", dueInDays: 7),
        ]).Get(Manager, default);

        Assert.Equal(["KV-E", "KV-U", "T10", "KV-S"], result.Tasks.Select(t => t.Code));
        Assert.Equal(7, result.Tasks[0].DueInDays);
        Assert.Equal("Đỗ Văn Khoa", result.Tasks[0].Assignment);
        Assert.Equal("Chờ phân công", result.Tasks[1].Assignment);
        Assert.Equal(new OperationsManagerCounts(UnassignedAreas: 1, PendingLock: 1, SuspendedAreas: 1), result.Counts);
    }

    [Fact]
    public async Task Suspended_area_with_active_children_is_counted_and_noted()
    {
        var result = await Service([Row("Area", "KV-A", "AreaSuspendedWithChildren", 1)]).Get(Manager, default);

        Assert.Equal(1, result.Counts.SuspendedAreas);
        Assert.Equal("Còn phân khu con hoạt động", result.Tasks.Single().StatusNote);
    }

    [Fact]
    public async Task Returned_periods_wait_for_staff_and_workload_is_passed_through()
    {
        var waiting = new OperationsWaitingRow[] { new("T10", "T", "Khu vực KV-1", "p1", Now.AddDays(-2), "Đỗ Văn Khoa") };
        var result = await Service([], waiting).Get(Manager, default);

        Assert.Equal("Chờ hoàn thiện", result.Waiting.Single().StatusLabel);
        Assert.Equal("Đỗ Văn Khoa", result.Waiting.Single().Person);
        Assert.Equal([6, 0], result.Workload.Select(w => w.Areas));
    }

    [Fact]
    public async Task Only_operations_manager_can_read_the_dashboard()
    {
        var staff = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "NV");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service([]).Get(staff, default));
        Assert.Equal(403, error.Status);
    }
}
