using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using AuditLog = QTKD.Infrastructure.Persistence.Schema.AuditLog;
using Contract = QTKD.Infrastructure.Persistence.Schema.Contract;
using ContractItem = QTKD.Infrastructure.Persistence.Schema.ContractItem;
using Customer = QTKD.Infrastructure.Persistence.Schema.Customer;
using PriceList = QTKD.Infrastructure.Persistence.Schema.PriceList;
using PriceListLine = QTKD.Infrastructure.Persistence.Schema.PriceListLine;
using PriceListStatus = QTKD.Infrastructure.Persistence.Schema.PriceListStatus;
using UserAccount = QTKD.Infrastructure.Persistence.Schema.UserAccount;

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
        if (query.Level is { } level) areas = areas.Where(a => a.Level == level);
        if (query.ParentAreaId is { } parentId) areas = areas.Where(a => a.ParentAreaId == parentId);
        if (query.ParentCode is { } parentCode)
            areas = areas.Where(a => a.ParentArea != null && a.ParentArea.AreaCode.ToLower() == parentCode);

        var total = await areas.CountAsync(ct);
        var items = await areas.OrderBy(a => a.Level).ThenBy(a => a.AreaCode)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public Task<List<Area>> ListAllAsync(CancellationToken ct) =>
        db.Areas.OrderBy(a => a.Level).ThenBy(a => a.AreaCode).ToListAsync(ct);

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

    public Task<bool> CodeExistsAsync(string code, CancellationToken ct)
    {
        var lower = code.ToLower();
        return db.Areas.AnyAsync(a => a.AreaCode.ToLower() == lower, ct);
    }

    public Task<bool> NameExistsAsync(Guid? parentId, string name, Guid? except, CancellationToken ct)
    {
        var lower = name.ToLower();
        return db.Areas.AnyAsync(a => a.AreaId != except && a.ParentAreaId == parentId && a.AreaName.ToLower() == lower, ct);
    }

    public async Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.UserAccounts.AsNoTracking()
            .Where(u => ids.Contains(u.UserId))
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct) =>
        await db.UserAccounts.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active)
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role))
            .ToListAsync(ct);

    public Task<AreaUserRecord?> FindUserAsync(string staffCode, CancellationToken ct) =>
        db.UserAccounts.AsNoTracking()
            .Where(u => u.Username == staffCode || u.FullName == staffCode)
            .Select(u => new AreaUserRecord(u.UserId, u.FullName, u.Username, u.Role))
            .FirstOrDefaultAsync(ct);

    public async Task<AreaUserRecord> UserForAssignmentAsync(Guid? userId, string? staffCode, CancellationToken ct)
    {
        UserAccount? user = null;
        if (userId is { } id && id != Guid.Empty)
            user = await db.UserAccounts.FirstOrDefaultAsync(u => u.UserId == id, ct);
        else if (!string.IsNullOrWhiteSpace(staffCode))
            user = await db.UserAccounts.FirstOrDefaultAsync(u => u.Username == staffCode || u.FullName == staffCode, ct);

        user ??= await db.UserAccounts.FirstOrDefaultAsync(ct);
        if (user is null)
        {
            user = new UserAccount
            {
                UserId = Guid.NewGuid(),
                Username = staffCode ?? "NV-KT-0001",
                FullName = staffCode ?? "Nhân viên Khai thác",
                CompanyEmail = "khaithac@cang.vn",
                Role = UserRole.OperationsStaff,
                Status = UserStatus.Active,
            };
            db.UserAccounts.Add(user);
        }

        return new AreaUserRecord(user.UserId, user.FullName, user.Username, user.Role);
    }

    public Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct) =>
        db.AreaAssignments.FirstOrDefaultAsync(a => a.AreaId == areaId && a.UserId == userId && (a.ToDate == null || a.ToDate > now), ct);

    public Task<AreaAssignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken ct) =>
        db.AreaAssignments.FirstOrDefaultAsync(a => a.AssignmentId == assignmentId, ct);

    public Task<List<Service>> ServicesAsync(CancellationToken ct) => db.Services.ToListAsync(ct);

    public async Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct) =>
        await db.AreaServices.AsNoTracking().Include(s => s.Service).Where(s => s.AreaId == areaId).ToListAsync(ct);

    public void Add(Area area) => db.Areas.Add(area);
    public void Add(AreaAssignment assignment) => db.AreaAssignments.Add(assignment);
    public void Add(Service service) => db.Services.Add(service);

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
                           where ids.Contains(p.PriceListId)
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
            return new AreaPriceListRecord(p.PriceListId, p.Version, p.EffectiveFrom, p.EffectiveTo, p.Effective, p.Title,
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
}
