using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class CustomerRepository
{
    private static readonly Dictionary<string, string> NotificationDepartments = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Kinh doanh"] = "KD", ["Khai thác"] = "KT", ["Kế toán"] = "KTOAN", ["Pháp chế"] = "PC",
        ["KD"] = "KD", ["KT"] = "KT", ["KTOAN"] = "KTOAN", ["PC"] = "PC"
    };

    public async Task AddStatusNotifications(Guid decision, string[] departments, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Customer notifications must join the decision transaction.");
        // The actor's department is the minimum audience when no extra routing is configured.
        if (departments.Length == 0) departments = ["Kinh doanh"];
        if (departments.Any(d => d is null || !NotificationDepartments.ContainsKey(d)))
            throw new BusinessException("NOTIFICATION_CONFIGURATION_INVALID", 503);
        var codes = departments.Select(d => NotificationDepartments[d]).Distinct().ToArray();
        var recipients = await (from u in Users
                                join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                                where u.Status == UserStatus.Active && d.Code != null && codes.Contains(d.Code)
                                select new { u.UserId, Code = d.Code! }).ToArrayAsync(ct);
        // No anonymous queue item or fictional recipient: the request cannot be recorded yet.
        // This is a configuration/storage error before commit, not post-commit delivery failure (A9).
        if (codes.Any(code => !recipients.Any(r => r.Code == code)))
            throw new BusinessException("NOTIFICATION_RECIPIENTS_UNAVAILABLE", 503);
        var item = await (from d in db.Set<CustomerStatusDecision>().AsNoTracking()
                          join c in Customers on d.CustomerId equals c.CustomerId
                          where d.DecisionId == decision
                          select new { c.CustomerId, c.CustomerCode, d.DecisionType }).SingleAsync(ct);
        var action = item.DecisionType == CustomerDecisionType.Suspend ? "tạm ngưng" : "kích hoạt lại";
        var source = "customer:decision:" + decision.ToString("D");
        var existing = await db.Notifications.Where(n => n.SourceEventKey == source).Select(n => n.RecipientId).ToArrayAsync(ct);
        var now = await Now(ct);
        foreach (var recipient in recipients.Select(r => r.UserId).Distinct().Except(existing))
            db.Notifications.Add(new Notification
            {
                NotificationId = Guid.NewGuid(), SourceEventKey = source, RecipientId = recipient,
                RecordType = RecordType.Customer, RecordId = item.CustomerId, IsRead = false,
                Content = $"Khách hàng {item.CustomerCode} đã được {action}. Vui lòng phối hợp với phòng Kinh doanh theo phạm vi công việc.",
                SendStatus = SendStatus.Pending, CreatedAt = now
            });
        await db.SaveChangesAsync(ct);
    }
}
