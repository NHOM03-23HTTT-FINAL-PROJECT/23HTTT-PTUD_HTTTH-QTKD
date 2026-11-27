using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Customers;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

// Same storage as contract coordination: append-only audit rows, the newest state of each request wins.
public sealed partial class CustomerRepository
{
    private const string CoordinationType = "CustomerCoordination";
    private const string CoordinationRequested = "COORDINATION_REQUESTED";
    private const string CoordinationReplied = "COORDINATION_REPLIED";

    public async Task<CustomerCoordination[]> Coordinations(Guid? customer, string? department, CancellationToken ct)
    {
        var rows = await db.Set<AuditLog>().AsNoTracking()
            .Where(a => a.EntityType == CoordinationType && (customer == null || a.EntityId == customer))
            .Select(a => new { a.Action, a.ActedAt, a.ValueAfter }).ToListAsync(ct);
        return rows
            .Select(r => new { r.Action, r.ActedAt, Value = JsonSerializer.Deserialize<CustomerCoordination>(r.ValueAfter!)! })
            .Where(r => department == null || r.Value.Department == department)
            .GroupBy(r => r.Value.Id)
            .Select(g => g.OrderBy(r => r.Action == CoordinationReplied ? 0 : 1).ThenByDescending(r => r.ActedAt).First().Value)
            .OrderByDescending(v => v.RequestedAt).ThenBy(v => v.Department)
            .ToArray();
    }

    public async Task AddCoordination(Guid actor, CustomerCoordination value, bool isReply, CancellationToken ct)
    {
        db.Add(new AuditLog
        {
            EntityType = CoordinationType, EntityId = value.CustomerId, ActorId = actor,
            Action = isReply ? CoordinationReplied : CoordinationRequested, ActedAt = value.RepliedAt ?? value.RequestedAt,
            ValueAfter = JsonSerializer.Serialize(value), IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<(string Department, string Name)?> ActiveDepartment(Guid user, CancellationToken ct)
    {
        var row = await (from u in Users join d in db.Set<Department>().AsNoTracking() on u.DepartmentId equals d.DepartmentId
                         where u.UserId == user && u.Status == UserStatus.Active && !u.MustChangePassword && d.Code != null
                         select new { d.Code, u.FullName }).SingleOrDefaultAsync(ct);
        return row is null ? null : (row.Code!, row.FullName);
    }
}
