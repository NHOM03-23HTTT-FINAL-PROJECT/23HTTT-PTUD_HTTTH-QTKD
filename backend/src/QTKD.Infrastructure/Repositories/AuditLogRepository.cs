using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

/// <summary>qtkd.audit_log through EF Core LINQ. Reads only, plus INSERT for new rows; never UPDATE or DELETE.</summary>
public sealed class AuditLogRepository(QtkdDbContext db) : IAuditLogRepository
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private IQueryable<AuditLog> Logs => db.Set<AuditLog>().AsNoTracking();
    private IQueryable<UserAccount> Users => db.Set<UserAccount>().AsNoTracking();
    private IQueryable<Contract> Contracts => db.Set<Contract>().AsNoTracking();
    private IQueryable<QTKD.Domain.Entities.Area> Areas => db.Set<QTKD.Domain.Entities.Area>().AsNoTracking();

    public async Task<(IReadOnlyList<AuditLogRecord> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct)
    {
        var logs = Logs;
        if (query.From is { } from) logs = logs.Where(l => l.ActedAt >= from);
        if (query.To is { } to) logs = logs.Where(l => l.ActedAt <= to);
        if (query.ActorId is { } actor) logs = logs.Where(l => l.ActorId == actor);
        if (query.EntityType is { } type) logs = logs.Where(l => l.EntityType == type);
        if (query.EntityId is { } entity) logs = logs.Where(l => l.EntityId == entity);
        if (query.ObjectCode is { } objectCode)
        {
            var code = objectCode.ToUpper();
            logs = logs.Where(l =>
                Contracts.Any(c => c.ContractId == l.EntityId && c.ContractCode.ToUpper() == code)
                || Areas.Any(a => a.AreaId == l.EntityId && a.AreaCode.ToUpper() == code)
                || db.Set<Customer>().Any(c => c.CustomerId == l.EntityId && c.CustomerCode.ToUpper() == code)
                || db.Set<PriceList>().Any(p => p.PriceListId == l.EntityId && p.PriceListCode.ToUpper() == code));
        }
        if (query.Action is { } action) logs = logs.Where(l => l.Action == action);
        if (query.DepartmentId is { } department) logs = logs.Where(l => Users.Any(u => u.UserId == l.ActorId && u.DepartmentId == department));

        var total = await logs.CountAsync(ct);
        var items = await WithActor(logs
                .OrderByDescending(l => l.ActedAt)
                .ThenByDescending(l => l.LogId)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(ct);
        return (items, total);
    }

    public Task<AuditLogRecord?> FindAsync(Guid id, CancellationToken ct) =>
        WithActor(Logs.Where(l => l.LogId == id)).SingleOrDefaultAsync(ct);

    public async Task<AuditFilterOptions> OptionsAsync(CancellationToken ct)
    {
        var types = await Logs.Select(l => l.EntityType).Distinct().OrderBy(t => t).ToListAsync(ct);
        var actions = await Logs.Select(l => l.Action).Distinct().OrderBy(a => a).ToListAsync(ct);
        var actors = await Users
            .Where(u => Logs.Any(l => l.ActorId == u.UserId))
            .OrderBy(u => u.FullName)
            .Select(u => new AuditActorOption(u.UserId, u.FullName))
            .ToListAsync(ct);
        return new(types, actions, actors);
    }

    public async Task AppendAsync(AuditEntry entry, CancellationToken ct)
    {
        db.Add(new AuditLog
        {
            EntityType = entry.EntityType, EntityId = entry.EntityId, Action = entry.Action, ActorId = entry.ActorId,
            ValueAfter = entry.ValueAfter is null ? null : JsonSerializer.Serialize(entry.ValueAfter, Web),
            IpAddress = entry.IpAddress,
        });
        await db.SaveChangesAsync(ct);
    }

    // Entity ids are UUIDs, so a contract id never matches a row of another type: the first non-null lookup is the right one.
    private IQueryable<AuditLogRecord> WithActor(IQueryable<AuditLog> source) => source.Select(l => new AuditLogRecord(
        l.LogId, l.ActedAt, l.ActorId,
        Users.Where(u => u.UserId == l.ActorId).Select(u => u.FullName).FirstOrDefault(),
        l.Action, l.EntityType, l.EntityId, l.StatusBefore, l.StatusAfter, l.ValueBefore, l.ValueAfter, l.Note, l.IpAddress,
        Contracts.Where(c => c.ContractId == l.EntityId).Select(c => c.ContractCode).FirstOrDefault()
            ?? Areas.Where(a => a.AreaId == l.EntityId).Select(a => a.AreaCode).FirstOrDefault()
            ?? db.Set<Customer>().Where(c => c.CustomerId == l.EntityId).Select(c => c.CustomerCode).FirstOrDefault()
            ?? db.Set<PriceList>().Where(p => p.PriceListId == l.EntityId).Select(p => p.PriceListCode).FirstOrDefault()));
}
