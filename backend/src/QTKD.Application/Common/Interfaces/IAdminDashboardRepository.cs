using QTKD.Domain.Identity;

namespace QTKD.Application.Common.Interfaces;

public interface IAdminDashboardRepository
{
    Task<IReadOnlyList<FailedNotificationRow>> FailedNotificationsAsync(CancellationToken ct);

    /// <summary>All departments and accounts, audit rows between from and to inclusive, and each account's last login up to to.</summary>
    Task<ActivitySource> ActivityAsync(DateTime from, DateTime to, CancellationToken ct);
}

public sealed record ActivityDepartment(Guid DepartmentId, string Name);
public sealed record ActivityAccount(Guid UserId, string FullName, string Username, Guid DepartmentId, UserStatus Status);
/// <summary>Details is the raw JSON of a failed login, null for other actions.</summary>
public sealed record ActivityLog(Guid? ActorId, string Action, DateTime ActedAt, string? Details);
public sealed record ActivitySource(IReadOnlyList<ActivityDepartment> Departments, IReadOnlyList<ActivityAccount> Accounts,
    IReadOnlyList<ActivityLog> Logs, IReadOnlyDictionary<Guid, DateTime> LastLogins);

public sealed record FailedNotificationRow(Guid Id, string Content, string Recipient, string RecordType, DateTime CreatedAt);
