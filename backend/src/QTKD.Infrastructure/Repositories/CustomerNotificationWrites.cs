using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class CustomerRepository
{
    private static readonly Dictionary<string, string> NotificationDepartments = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kinh doanh"] = "KD", ["Khai thác"] = "KT", ["Kế toán"] = "KTOAN", ["Pháp chế"] = "PC",
        ["KD"] = "KD", ["KT"] = "KT", ["KTOAN"] = "KTOAN", ["PC"] = "PC"
    };

    public async Task AddStatusNotifications(Guid decision, IReadOnlyDictionary<string, string> messages, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Customer notifications must join the decision transaction.");
        if (messages.Keys.Any(d => d is null || !NotificationDepartments.ContainsKey(d)))
            throw new BusinessException("NOTIFICATION_CONFIGURATION_INVALID", 503);
        var content = messages.GroupBy(m => NotificationDepartments[m.Key]).ToDictionary(g => g.Key, g => g.First().Value);
        var codes = content.Keys.ToArray();
        var item = await (from c in Customers
                          where c.StatusDecisionId == decision
                          select new { c.CustomerId, c.AccountManagerId }).SingleAsync(ct);
        // Sales only tells the people who can open the customer: its manager and the account manager.
        var recipients = await (from u in Users
                                join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                                where u.Status == UserStatus.Active && d.Code != null && codes.Contains(d.Code)
                                    && (d.Code != "KD" || u.Role == UserRole.SalesManager || u.UserId == item.AccountManagerId)
                                select new { u.UserId, Code = d.Code! }).ToArrayAsync(ct);
        // No anonymous queue item or fictional recipient: the request cannot be recorded yet.
        // This is a configuration/storage error before commit, not post-commit delivery failure (A9).
        if (codes.Any(code => !recipients.Any(r => r.Code == code)))
            throw new BusinessException("NOTIFICATION_RECIPIENTS_UNAVAILABLE", 503);
        var source = "customer:decision:" + decision.ToString("D");
        var existing = await db.Notifications.Where(n => n.SourceEventKey == source).Select(n => n.RecipientId).ToArrayAsync(ct);
        var now = await Now(ct);
        foreach (var recipient in recipients.DistinctBy(r => r.UserId).Where(r => !existing.Contains(r.UserId)))
            db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(), SourceEventKey = source, RecipientId = recipient.UserId,
                RecordType = RecordType.Customer, RecordId = item.CustomerId, IsRead = false,
                Content = content[recipient.Code], SendStatus = SendStatus.Pending, CreatedAt = now
            });
        await db.SaveChangesAsync(ct);
    }
}
