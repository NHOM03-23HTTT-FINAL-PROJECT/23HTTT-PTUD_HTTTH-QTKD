namespace QTKD.Application.Common.Interfaces;

public interface ISalesManagerDashboardRepository
{
    Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid manager, CancellationToken ct);
    Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid department, CancellationToken ct);
    Task<IReadOnlyList<SalesStatusCountRow>> StatusCountsAsync(Guid department, CancellationToken ct);
    Task<IReadOnlyList<SalesSuspendedRow>> SuspendedAsync(Guid department, int size, CancellationToken ct);
}

public sealed record SalesStatusCountRow(string Status, int Count);

/// <summary>Total là số khách hàng tạm ngưng của phòng, không bị giới hạn bởi số dòng lấy về.</summary>
public sealed record SalesSuspendedRow(string Code, string Name, string? Reason, DateTime? At, int Total);
