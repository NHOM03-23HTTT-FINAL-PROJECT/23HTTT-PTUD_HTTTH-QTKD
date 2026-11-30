namespace QTKD.Application.Common.Interfaces;

public interface IAdminDashboardRepository
{
    Task<IReadOnlyList<FailedNotificationRow>> FailedNotificationsAsync(CancellationToken ct);
}

public sealed record FailedNotificationRow(Guid Id, string Content, string Recipient, string RecordType, DateTime CreatedAt);
