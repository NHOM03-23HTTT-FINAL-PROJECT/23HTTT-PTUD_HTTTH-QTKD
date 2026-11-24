using QTKD.Application.Common.Interfaces;

namespace QTKD.UnitTests.Dashboard;

internal sealed class FakeOperationsRepository(IReadOnlyList<OperationsTaskRow> tasks, IReadOnlyList<OperationsWaitingRow> waiting) : IOperationsDashboardRepository
{
    public string? CurrentPeriod { get; private set; }

    public Task<IReadOnlyList<OperationsTaskRow>> TasksAsync(Guid user, DateTime now, string currentPeriod, CancellationToken ct)
    {
        CurrentPeriod = currentPeriod;
        return Task.FromResult(tasks);
    }
    public Task<IReadOnlyList<OperationsWaitingRow>> WaitingAsync(Guid user, Guid department, DateTime now, CancellationToken ct) => Task.FromResult(waiting);
    public Task<OperationsCountsRow> CountsAsync(Guid user, DateTime now, CancellationToken ct) => Task.FromResult(new OperationsCountsRow(6, 5, 4));
    public Task<IReadOnlyList<OperationsOutputRow>> OutputsAsync(Guid user, DateTime now, int size, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<OperationsOutputRow>>([new("KV-1", "Bến 1", "2026-11", "Draft", 820, "TEU")]);
    public Task<IReadOnlyList<OperationsTaskRow>> DepartmentTasksAsync(Guid department, DateTime now, CancellationToken ct) => Task.FromResult(tasks);
    public Task<IReadOnlyList<OperationsWaitingRow>> ReturnedPeriodsAsync(Guid department, DateTime now, CancellationToken ct) => Task.FromResult(waiting);
    public Task<IReadOnlyList<OperationsWorkloadRow>> WorkloadAsync(Guid department, DateTime now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<OperationsWorkloadRow>>([new("Đỗ Văn Khoa", 6, 4), new("Nguyễn Hữu Tín", 0, 0)]);
}
