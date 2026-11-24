namespace QTKD.Application.Common.Interfaces;

public interface IOperationsDashboardRepository
{
    Task<IReadOnlyList<OperationsTaskRow>> TasksAsync(Guid user, DateTime now, string currentPeriod, CancellationToken ct);
    Task<IReadOnlyList<OperationsWaitingRow>> WaitingAsync(Guid user, Guid department, DateTime now, CancellationToken ct);
    Task<OperationsCountsRow> CountsAsync(Guid user, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<OperationsOutputRow>> OutputsAsync(Guid user, DateTime now, int size, CancellationToken ct);
    Task<IReadOnlyList<OperationsTaskRow>> DepartmentTasksAsync(Guid department, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<OperationsWaitingRow>> ReturnedPeriodsAsync(Guid department, DateTime now, CancellationToken ct);
    Task<IReadOnlyList<OperationsWorkloadRow>> WorkloadAsync(Guid department, DateTime now, CancellationToken ct);
}

/// <summary>Việc của khu vực được phân công. RecordType: Area, VolumePeriod. Kind của Nhân viên: AreaIncomplete, AreaSuspended, VolumeReturned, VolumeException, VolumeSummarize; của Trưởng phòng: AreaUnassigned, AreaAssignmentExpiring, VolumeLock, AreaSuspended, AreaSuspendedWithChildren. Ref là khóa mở hồ sơ (mã khu vực hoặc mã kỳ). Person là nhân viên liên quan, DueDate là hạn của việc.</summary>
public sealed record OperationsTaskRow(string RecordType, string Code, string Title, string Subject, string Kind, string Ref, DateTime Since, string? Person = null, DateOnly? DueDate = null);

public sealed record OperationsWaitingRow(string Code, string Title, string Subject, string Ref, DateTime Since, string? Person);

public sealed record OperationsCountsRow(int Areas, int ActiveAreas, int OpenPeriods);

public sealed record OperationsOutputRow(string AreaCode, string AreaName, string BillingPeriod, string Status, decimal Quantity, string Unit);

public sealed record OperationsWorkloadRow(string Name, int Areas, int OpenPeriods);
