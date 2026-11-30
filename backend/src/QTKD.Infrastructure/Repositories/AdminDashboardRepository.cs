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
}
