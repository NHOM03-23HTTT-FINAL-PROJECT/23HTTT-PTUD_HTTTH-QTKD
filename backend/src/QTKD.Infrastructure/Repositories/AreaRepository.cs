using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using AuditLog = QTKD.Domain.Entities.AuditLog;
using Contract = QTKD.Domain.Entities.Contract;
using ContractDocumentType = QTKD.Domain.Enums.ContractDocumentType;
using ContractStatus = QTKD.Domain.Enums.ContractStatus;
using ContractItem = QTKD.Domain.Entities.ContractItem;
using Customer = QTKD.Domain.Entities.Customer;
using PriceList = QTKD.Domain.Entities.PriceList;
using PriceListLine = QTKD.Domain.Entities.PriceListLine;
using PriceListStatus = QTKD.Domain.Enums.PriceListStatus;
using VolumeLine = QTKD.Domain.Entities.VolumeLine;

namespace QTKD.Infrastructure.Repositories;

/// <summary>qtkd.area and its links through EF Core LINQ. Returns entities or records, never DTOs.</summary>
public sealed class AreaRepository(QtkdDbContext db) : IAreaRepository
{
    private const string AuditEntityType = "Area";

    public async Task<(IReadOnlyList<Area> Items, int Total)> SearchAsync(AreaSearch query, CancellationToken ct)
    {
        var areas = db.Areas.Include(a => a.ParentArea).AsNoTracking();
        if (query.Keyword is { } keyword)
            areas = areas.Where(a => a.AreaCode.ToLower().Contains(keyword) || a.AreaName.ToLower().Contains(keyword));
        if (query.Status is { } status) areas = areas.Where(a => a.Status == status);
        if (query.Types is { } types) areas = areas.Where(a => types.Contains(a.AreaType));
        if (query.Incomplete) areas = areas.Where(a => a.AreaM2 <= 0 || a.Capacity <= 0);
        if (query.Level is { } level) areas = areas.Where(a => a.Level == level);
        if (query.ParentAreaId is { } parentId) areas = areas.Where(a => a.ParentAreaId == parentId);
        if (query.ParentCode is { } parentCode)
            areas = areas.Where(a => a.ParentArea != null && a.ParentArea.AreaCode.ToLower() == parentCode);
        if (query.AreaIds is { } ids) areas = areas.Where(a => ids.Contains(a.AreaId));
        if (query.Staffing is { } staffing)
        {
            var current = db.AreaAssignments.Where(x => x.FromDate <= staffing.Now && (x.ToDate == null || x.ToDate > staffing.Now)
                && db.UserAccounts.Any(u => u.UserId == x.UserId && u.DepartmentId == staffing.DepartmentId && u.Status == UserStatus.Active));
            var horizon = staffing.Now.AddDays(30);
            areas = staffing.Expiring
                ? areas.Where(a => current.Any(x => x.AreaId == a.AreaId && x.ToDate <= horizon))
                : areas.Where(a => !current.Any(x => x.AreaId == a.AreaId));
        }
        if (query.Contract is { } contract)
            areas = areas.Where(a => db.Set<ContractItem>().Any(i => i.AreaId == a.AreaId
                && db.Set<Contract>().Any(c => c.ContractId == i.ContractId
                    && (c.ContractCode.ToLower().Contains(contract) || c.Title.ToLower().Contains(contract)))));
        if (query.Customer is { } customer)
            areas = areas.Where(a => db.Set<ContractItem>().Any(i => i.AreaId == a.AreaId
                && db.Set<Contract>().Any(c => c.ContractId == i.ContractId
                    && db.Set<Customer>().Any(k => k.CustomerId == c.CustomerId && (k.CustomerCode.ToLower().Contains(customer)
                        || k.CustomerName.ToLower().Contains(customer) || k.TaxCode.Contains(customer))))));

        var total = await areas.CountAsync(ct);
        var items = await areas.OrderBy(a => a.Level).ThenBy(a => a.AreaCode)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public Task<List<Area>> ListAllAsync(CancellationToken ct) =>
        db.Areas
            .Include(a => a.ParentArea)
            .Include(a => a.AreaAssignments)
            .OrderBy(a => a.Level).ThenBy(a => a.AreaCode)
            .ToListAsync(ct);

    public Task<Area?> FindAsync(string idOrCode, CancellationToken ct)
    {
        var isGuid = Guid.TryParse(idOrCode, out var id);
        var code = idOrCode.ToLower();
        return db.Areas
            .Include(a => a.ParentArea)
            .Include(a => a.AreaServices).ThenInclude(s => s.Service)
            .Include(a => a.AreaAssignments)
            .FirstOrDefaultAsync(a => (isGuid && a.AreaId == id) || a.AreaCode.ToLower() == code, ct);
    }

    public Task<Area?> FindByNameAsync(Guid? parentId, string name, Guid? except, CancellationToken ct)
    {
        var lower = name.ToLower();
        return db.Areas.Include(a => a.ParentArea)
            .FirstOrDefaultAsync(a => a.AreaId != except && a.ParentAreaId == parentId && a.AreaName.ToLower() == lower, ct);
    }

    public async Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.UserAccounts.AsNoTracking()
            .Where(u => ids.Contains(u.UserId))
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role, u.Status))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct) =>
        await db.UserAccounts.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active)
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role, u.Status))
            .ToListAsync(ct);

    public Task<AreaUserRecord?> FindUserAsync(Guid? userId, string? username, CancellationToken ct) =>
        db.UserAccounts.AsNoTracking()
            .Where(u => userId != null ? u.UserId == userId : u.Username == username)
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role, u.Status))
            .FirstOrDefaultAsync(ct);

    public Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct) =>
        db.AreaAssignments.FirstOrDefaultAsync(a => a.AreaId == areaId && a.UserId == userId && (a.ToDate == null || a.ToDate > now), ct);

    public Task<AreaAssignment?> FindAssignmentAsync(Guid areaId, Guid assignmentId, CancellationToken ct) =>
        db.AreaAssignments.FirstOrDefaultAsync(a => a.AreaId == areaId && a.AssignmentId == assignmentId, ct);

    public Task<List<Service>> ServicesAsync(CancellationToken ct) => db.Services.ToListAsync(ct);

    public async Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct) =>
        await db.AreaServices.AsNoTracking().Include(s => s.Service).Where(s => s.AreaId == areaId).ToListAsync(ct);

    public void Add(Area area) => db.Areas.Add(area);
    public void Add(AreaAssignment assignment) => db.AreaAssignments.Add(assignment);
    public void Remove(AreaAssignment assignment) => db.AreaAssignments.Remove(assignment);

    public async Task<AreaReferenceCounts> ReferencesAsync(Guid areaId, CancellationToken ct) => new(
        await db.Set<PriceListLine>().Where(l => l.AreaId == areaId).Select(l => l.PriceListId).Distinct().CountAsync(ct),
        await db.Set<ContractItem>().Where(i => i.AreaId == areaId).Select(i => i.ContractId).Distinct().CountAsync(ct),
        await db.Set<VolumeLine>().Where(v => v.AreaId == areaId).Select(v => v.VolumePeriodId).Distinct().CountAsync(ct));

    public async Task ReplaceServicesAsync(Guid areaId, IReadOnlyCollection<Guid> serviceIds, CancellationToken ct)
    {
        var existing = await db.AreaServices.Where(s => s.AreaId == areaId).ToListAsync(ct);
        db.AreaServices.RemoveRange(existing.Where(s => !serviceIds.Contains(s.ServiceId)));
        foreach (var serviceId in serviceIds.Where(id => existing.All(s => s.ServiceId != id)))
            db.AreaServices.Add(new AreaService { AreaId = areaId, ServiceId = serviceId });
    }

    public async Task SaveAsync(AreaAuditEntry? audit, CancellationToken ct)
    {
        if (audit is not null)
        {
            db.Add(new AuditLog
            {
                LogId = Guid.NewGuid(), EntityType = AuditEntityType, EntityId = audit.AreaId, Action = audit.Action,
                ActorId = audit.ActorId, StatusBefore = audit.StatusBefore, StatusAfter = audit.StatusAfter,
                Note = audit.Note, IpAddress = audit.IpAddress,
            });
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AreaHistoryRecord>> HistoryAsync(Guid areaId, CancellationToken ct) =>
        await (from l in db.Set<AuditLog>().AsNoTracking()
               where l.EntityType == AuditEntityType && l.EntityId == areaId
               join u in db.UserAccounts.AsNoTracking() on l.ActorId equals u.UserId into users
               from u in users.DefaultIfEmpty()
               orderby l.ActedAt
               select new AreaHistoryRecord(l.Action, l.ActedAt, l.StatusBefore, l.StatusAfter, l.Note,
                   u == null ? null : u.FullName, u == null ? null : u.Role))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AreaPriceListRecord>> PriceListsAsync(Guid areaId, CancellationToken ct)
    {
        var lines = await (from l in db.Set<PriceListLine>().AsNoTracking()
                           where l.AreaId == areaId
                           join s in db.Services.AsNoTracking() on l.ServiceId equals s.ServiceId into services
                           from s in services.DefaultIfEmpty()
                           select new { l.PriceListId, Name = s == null ? null : s.ServiceName })
            .ToListAsync(ct);
        var ids = lines.Select(l => l.PriceListId).Distinct().ToList();

        var lists = await (from p in db.Set<PriceList>().AsNoTracking()
                           where ids.Contains(p.PriceListId) && p.EffectiveFrom != null && p.EffectiveTo != null
                           join c in db.Set<Contract>().AsNoTracking() on p.ContractId equals c.ContractId into contracts
                           from c in contracts.DefaultIfEmpty()
                           join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId into customers
                           from cu in customers.DefaultIfEmpty()
                           orderby p.EffectiveFrom descending
                           select new
                           {
                               p.PriceListId, p.Version, p.EffectiveFrom, p.EffectiveTo, Effective = p.Status == PriceListStatus.Effective,
                               Title = c == null ? null : c.Title, Customer = cu == null ? null : cu.CustomerName,
                           })
            .ToListAsync(ct);

        return lists.Select(p =>
        {
            var names = lines.Where(l => l.PriceListId == p.PriceListId && l.Name != null).Select(l => l.Name).ToList();
            return new AreaPriceListRecord(p.PriceListId, p.Version, p.EffectiveFrom!.Value, p.EffectiveTo!.Value, p.Effective, p.Title,
                p.Customer, names.Count == 0 ? null : string.Join(", ", names));
        }).ToList();
    }

    public async Task<IReadOnlyList<AreaContractRecord>> ContractsAsync(Guid areaId, CancellationToken ct) =>
        await (from c in db.Set<Contract>().AsNoTracking()
               where db.Set<ContractItem>().Any(i => i.ContractId == c.ContractId && i.AreaId == areaId)
               join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId into customers
               from cu in customers.DefaultIfEmpty()
               orderby c.StartDate descending
               select new AreaContractRecord(c.Title, cu == null ? null : cu.CustomerName, c.StartDate, c.EndDate))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AffectedContractItem>> AffectedContractItemsAsync(IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
    {
        var rows = await (from i in db.Set<ContractItem>().AsNoTracking()
                          where i.AreaId != null && areaIds.Contains(i.AreaId.Value)
                          join c in db.Set<Contract>().AsNoTracking() on i.ContractId equals c.ContractId
                          where (c.Status == ContractStatus.Approved || c.Status == ContractStatus.Signed || c.Status == ContractStatus.Active)
                              && c.DocumentType == ContractDocumentType.Contract
                          join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                          join a in db.Areas.AsNoTracking() on i.AreaId equals a.AreaId
                          join o in db.UserAccounts.AsNoTracking() on c.OwnerId equals o.UserId
                          orderby c.ContractCode, s.ServiceName, a.AreaCode
                          select new
                          {
                              c.ContractId, c.ContractCode, c.OwnerId, OwnerStatus = o.Status,
                              DepartmentId = c.OwningDepartmentId ?? o.DepartmentId, s.ServiceName, a.AreaCode,
                          })
            .ToListAsync(ct);

        // The active Sales Manager of each owning department receives the notice when the owner left.
        var departments = rows.Select(r => r.DepartmentId).Distinct().ToList();
        var managers = await (from d in db.Departments.AsNoTracking()
                              where departments.Contains(d.DepartmentId)
                              join m in db.UserAccounts.AsNoTracking() on d.ManagerId equals m.UserId
                              where m.Role == UserRole.SalesManager && m.Status == UserStatus.Active
                              select new { d.DepartmentId, m.UserId })
            .ToDictionaryAsync(x => x.DepartmentId, x => x.UserId, ct);

        return rows.Select(r => new AffectedContractItem(r.ContractId, r.ContractCode, r.OwnerId,
                r.OwnerStatus == UserStatus.Active, managers.TryGetValue(r.DepartmentId, out var manager) ? manager : null,
                r.ServiceName, r.AreaCode))
            .ToList();
    }

    public void AddNotification(Guid recipientId, RecordType recordType, Guid recordId, string content, string sourceEventKey) =>
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = recipientId, RecordType = recordType, RecordId = recordId,
            Content = content, SourceEventKey = sourceEventKey, SendStatus = SendStatus.Pending, IsRead = false,
        });

    public async Task<IReadOnlyList<Guid>> AssignedAreaIdsAsync(Guid userId, DateTime now, CancellationToken ct) =>
        await db.AreaAssignments.AsNoTracking()
            .Where(a => a.UserId == userId && a.FromDate <= now && (a.ToDate == null || a.ToDate > now))
            .Select(a => a.AreaId).Distinct().ToListAsync(ct);

    public Task<Area?> FindDraftAsync(Guid ownerId, CancellationToken ct) =>
        db.Areas.IgnoreQueryFilters().Include(a => a.ParentArea)
            .FirstOrDefaultAsync(a => a.IsDraft && a.DraftOwnerId == ownerId, ct);

    public void Remove(Area draft) => db.Areas.Remove(draft);

    public Task<string?> EditDraftAsync(Guid areaId, Guid userId, CancellationToken ct) =>
        db.Database.SqlQuery<string?>($"SELECT (edit_drafts -> {userId.ToString()})::text AS \"Value\" FROM qtkd.area WHERE area_id = {areaId}")
            .FirstOrDefaultAsync(ct);

    public Task SaveEditDraftAsync(Guid areaId, Guid userId, string? json, CancellationToken ct) => json is null
        ? db.Database.ExecuteSqlInterpolatedAsync($"UPDATE qtkd.area SET edit_drafts = edit_drafts - {userId.ToString()} WHERE area_id = {areaId}", ct)
        : db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE qtkd.area SET edit_drafts = jsonb_set(edit_drafts, ARRAY[{userId.ToString()}], CAST({json} AS jsonb)) WHERE area_id = {areaId}", ct);
}
