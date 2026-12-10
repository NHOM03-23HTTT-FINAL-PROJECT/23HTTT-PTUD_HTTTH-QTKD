using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using DbUser = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed class CustomerHistoryRepository(QtkdDbContext db) : ICustomerHistoryRepository
{
    private const string EntityType = "Customer";
    private IQueryable<DbUser> Users => db.Set<DbUser>().AsNoTracking();
    private IQueryable<AuditLog> Logs(Guid customer, string[] actions) => db.Set<AuditLog>().AsNoTracking()
        .Where(a => a.EntityType == EntityType && a.EntityId == customer && actions.Contains(a.Action));

    public async Task<HistoryCustomer?> FindVisible(Guid userId, string code, CancellationToken ct)
    {
        var viewer = await (from u in Users
                            join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                            where u.UserId == userId && u.Status == UserStatus.Active
                            select new { u.UserId, u.Role, u.DepartmentId, d.Code }).SingleOrDefaultAsync(ct);
        if (viewer is null) return null;
        var customers = db.Set<Customer>().AsNoTracking().Where(c => c.CustomerCode == code);
        if (viewer.Role != UserRole.SystemAdmin)
        {
            if (viewer.Code != "KD") return null;
            customers = viewer.Role == UserRole.SalesManager
                ? customers.Where(c => Users.Any(u => u.UserId == c.AccountManagerId && u.DepartmentId == viewer.DepartmentId))
                : customers.Where(c => c.AccountManagerId == viewer.UserId);
        }
        return await customers.Select(c => new HistoryCustomer(c.CustomerId, c.CustomerCode, c.CustomerName,
            c.Status == ActiveStatus.Active ? "Active" : "Suspended")).SingleOrDefaultAsync(ct);
    }

    public async Task<(CustomerHistoryRow[] Items, int Total)> List(Guid customer, CustomerHistoryFilter filter, CancellationToken ct)
    {
        var logs = Logs(customer, filter.Actions);
        if (filter.From is { } from) logs = logs.Where(a => a.ActedAt >= from);
        if (filter.To is { } to) logs = logs.Where(a => a.ActedAt < to);
        if (filter.ActorId is { } actor) logs = logs.Where(a => a.ActorId == actor);
        var total = await logs.CountAsync(ct);
        var items = await Rows(logs.OrderByDescending(a => a.ActedAt).ThenByDescending(a => a.LogId)
            .Skip((filter.Page - 1) * filter.Size).Take(filter.Size)).ToArrayAsync(ct);
        return (items, total);
    }

    public async Task<(Guid Id, string Name)[]> Actors(Guid customer, string[] actions, CancellationToken ct) =>
        (await (from a in Logs(customer, actions)
                join u in Users on a.ActorId equals u.UserId
                select new { u.UserId, u.FullName }).Distinct().ToListAsync(ct))
        .OrderBy(u => u.FullName, StringComparer.Ordinal).Select(u => (u.UserId, u.FullName)).ToArray();

    public Task<CustomerHistoryRow?> Find(Guid customer, Guid id, string[] actions, CancellationToken ct) =>
        Rows(Logs(customer, actions).Where(a => a.LogId == id)).SingleOrDefaultAsync(ct);

    // Rows are ordered before the join so the page keeps its order.
    private IQueryable<CustomerHistoryRow> Rows(IQueryable<AuditLog> logs) =>
        from a in logs
        from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
        select new CustomerHistoryRow(a.LogId, a.Action, a.ActorId, u == null ? null : u.FullName, a.ActedAt,
            a.StatusBefore, a.StatusAfter, a.ValueBefore, a.ValueAfter, a.Note);
}
