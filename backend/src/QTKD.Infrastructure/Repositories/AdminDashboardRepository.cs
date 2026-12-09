using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class AdminDashboardRepository(QtkdDbContext db) : IAdminDashboardRepository
{
    public async Task<IReadOnlyList<FailedNotificationRow>> FailedNotificationsAsync(CancellationToken ct) =>
        await db.Database.SqlQuery<FailedNotificationRow>($"""
            SELECT n.notification_id AS "Id", n.content AS "Content", u.full_name AS "Recipient", n.record_type::text AS "RecordType",
                   n.created_at AS "CreatedAt"
            FROM qtkd.notification n JOIN qtkd.user_account u ON u.user_account_id = n.recipient_id
            WHERE n.send_status = 'Failed'
            ORDER BY n.created_at
            """).ToListAsync(ct);

    public async Task<ActivitySource> ActivityAsync(DateTime from, DateTime to, CancellationToken ct) => new(
        await db.Departments.AsNoTracking().Select(d => new ActivityDepartment(d.DepartmentId, d.DepartmentName)).ToListAsync(ct),
        await db.UserAccounts.AsNoTracking()
            .Select(u => new ActivityAccount(u.UserId, u.FullName, u.Username, u.DepartmentId, u.Status)).ToListAsync(ct),
        await db.AuditLogs.AsNoTracking().Where(l => l.ActedAt >= from && l.ActedAt <= to)
            .Select(l => new ActivityLog(l.ActorId, l.Action, l.ActedAt, l.Action == "LOGIN_FAILED" ? l.ValueAfter : null)).ToListAsync(ct),
        await db.AuditLogs.AsNoTracking().Where(l => l.Action == "LOGIN_SUCCESS" && l.ActorId != null && l.ActedAt <= to)
            .GroupBy(l => l.ActorId!.Value)
            .Select(g => new { g.Key, At = g.Max(l => l.ActedAt) })
            .ToDictionaryAsync(x => x.Key, x => x.At, ct));
}
