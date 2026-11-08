using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Persistence.Schema;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Transfers committed customer outbox rows to the common notification queue without duplicating recipients.</summary>
public sealed class CustomerNotificationOutboxRepository(QtkdDbContext db,
    ILogger<CustomerNotificationOutboxRepository>? logger = null) : ICustomerNotificationOutbox
{
    private static readonly Dictionary<string, string> DepartmentCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kinh doanh"] = "KD", ["Khai thác"] = "KT", ["Kế toán"] = "KTOAN", ["Pháp chế"] = "PC",
        ["KD"] = "KD", ["KT"] = "KT", ["KTOAN"] = "KTOAN", ["PC"] = "PC"
    };

    public async Task<int> EnqueuePendingAsync(int batchSize, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 1000);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var rows = db.Database.IsNpgsql()
            ? await db.Set<CustomerStatusOutbox>().FromSqlInterpolated($"""
                SELECT * FROM qtkd.customer_status_outbox WHERE status IN ('Pending','Failed')
                ORDER BY created_at, decision_id LIMIT {batchSize} FOR UPDATE SKIP LOCKED
                """).ToListAsync(ct)
            : await db.Set<CustomerStatusOutbox>().Where(o => o.Status == "Pending" || o.Status == "Failed")
                .OrderBy(o => o.CreatedAt).ThenBy(o => o.DecisionId).Take(batchSize).ToListAsync(ct);
        var forwarded = 0;
        foreach (var row in rows)
        {
            if (row.Attempts < int.MaxValue) row.Attempts++;
            string[] departments;
            try
            {
                using var document = JsonDocument.Parse(row.Payload);
                departments = document.RootElement.GetProperty("departments").Deserialize<string[]>()
                    ?? throw new JsonException("Missing notification departments.");
                if (departments.Any(d => d is null || !DepartmentCodes.ContainsKey(d)))
                    throw new JsonException("Unknown notification department.");
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                row.Status = "Failed";
                logger?.LogWarning("Customer notification {DecisionId} has invalid routing and remains queued", row.DecisionId);
                continue;
            }
            // Older decisions without applicable routing require no messages. Keep the receipt as history.
            if (departments.Length == 0) { row.Status = "Sent"; continue; }
            var codes = departments.Select(d => DepartmentCodes[d]).Distinct().ToArray();
            var recipients = await (from u in db.Set<UserAccount>().AsNoTracking()
                                    join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                                    where u.Status == UserStatus.Active && d.Code != null && codes.Contains(d.Code)
                                    select new { u.UserId, Code = d.Code! }).ToArrayAsync(ct);
            if (codes.Any(code => !recipients.Any(r => r.Code == code)))
            {
                row.Status = "Failed";
                logger?.LogWarning("Customer notification {DecisionId} has a department without active recipients and remains queued", row.DecisionId);
                continue;
            }
            var decision = await (from d in db.Set<CustomerStatusDecision>().AsNoTracking()
                                  join c in db.Set<Customer>().AsNoTracking() on d.CustomerId equals c.CustomerId
                                  where d.DecisionId == row.DecisionId
                                  select new { c.CustomerId, c.CustomerCode, d.DecisionType }).SingleAsync(ct);
            var action = decision.DecisionType == CustomerDecisionType.Suspend ? "tạm ngưng" : "kích hoạt lại";
            foreach (var recipient in recipients.Select(r => r.UserId).Distinct())
                db.Notifications.Add(new Notification
                {
                    NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.Customer,
                    RecordId = decision.CustomerId, Content = $"Khách hàng {decision.CustomerCode} đã được {action}. Vui lòng phối hợp với phòng Kinh doanh theo phạm vi công việc.",
                    SendStatus = SendStatus.Pending, IsRead = false, CreatedAt = DateTime.UtcNow
                });
            // Sent means transferred to the durable common queue. Its own SendStatus controls inbox publication/retry.
            row.Status = "Sent";
            forwarded++;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return forwarded;
    }
}
