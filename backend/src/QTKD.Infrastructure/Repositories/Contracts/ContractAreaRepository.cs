using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using Area = QTKD.Domain.Entities.Area;
using AreaService = QTKD.Domain.Entities.AreaService;
using Service = QTKD.Domain.Entities.Service;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractAreaRepository(QtkdDbContext db, IContractRepository contracts, IAppendixEffectivity effectivity) : IContractAreaRepository
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly ContractStatus[] Drafting = [ContractStatus.Draft, ContractStatus.RevisionRequested];
    private static readonly PriceListStatus[] Editable = [PriceListStatus.Draft, PriceListStatus.RevisionRequested, PriceListStatus.Rejected];

    /// <summary>Tells the Operations managers that newly added items wait for an area.</summary>
    internal static async Task NotifyPendingAsync(QtkdDbContext db, Contract document, IReadOnlyList<ContractItem> added, CancellationToken ct)
    {
        var services = added.Where(i => i.AreaId == null).Select(i => i.ServiceId).ToList();
        if (services.Count == 0 || !await db.Set<Service>().AnyAsync(s => services.Contains(s.ServiceId) && s.RequiresArea, ct)) return;
        var managers = await db.UserAccounts.Where(u => u.Role == UserRole.OperationsManager && u.Status == UserStatus.Active &&
            db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.ManagerId == u.UserId)).Select(u => u.UserId).ToListAsync(ct);
        db.Notifications.AddRange(managers.Select(id => new Notification
        {
            RecipientId = id, RecordType = RecordType.Contract, RecordId = document.ContractId,
            Content = NotificationKinds.AreaRequired(document.ContractCode, document.Title)
        }));
    }

    public async Task<ContractAreaQueue> PendingAsync(CancellationToken ct)
    {
        var usable = await UsableAreasAsync(ct);
        var rows = await (from i in db.Set<ContractItem>().AsNoTracking()
                          join c in db.Contracts.AsNoTracking() on i.ContractId equals c.ContractId
                          join s in db.Set<Service>().AsNoTracking() on i.ServiceId equals s.ServiceId
                          join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId
                          join o in db.UserAccounts.AsNoTracking() on c.OwnerId equals o.UserId
                          where Drafting.Contains(c.Status) && s.RequiresArea
                          select new
                          {
                              Contract = c, Item = i, Service = s, cu.CustomerName, Owner = o.FullName,
                              AreaCode = db.Set<Area>().Where(a => a.AreaId == i.AreaId).Select(a => a.AreaCode).FirstOrDefault(),
                              Parent = db.Contracts.Where(p => p.ContractId == c.ParentContractId).Select(p => p.ContractCode).FirstOrDefault(),
                              Changes = db.Set<AppendixDetails>().Where(d => d.ContractId == c.ContractId).Select(d => d.ServiceChanges).FirstOrDefault()
                          }).ToListAsync(ct);
        var waiting = rows.Where(r => (r.Item.AreaId is not Guid area || !usable.ContainsKey(area)) &&
            (r.Contract.DocumentType == ContractDocumentType.Contract ||
             r.Contract.DocumentType == ContractDocumentType.Appendix && Added(r.Changes, r.Service.ServiceCode, r.AreaCode))).ToList();
        var services = waiting.Select(r => r.Service.ServiceId).Distinct().ToList();
        var links = await (from l in db.Set<AreaService>().AsNoTracking()
                           join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                           where services.Contains(l.ServiceId)
                           select new { l.AreaId, s.ServiceCode }).ToListAsync(ct);
        return new(
            waiting.GroupBy(r => r.Contract.ContractId).Select(g =>
            {
                var first = g.First();
                var c = first.Contract;
                return new ContractAreaDocument(c.ContractCode, c.DocumentType == ContractDocumentType.Appendix ? "appendix" : "contract", first.Parent,
                    c.Title, first.CustomerName, c.StartDate, c.EndDate, first.Owner, c.UpdatedAt, c.Version,
                    g.OrderBy(r => r.Service.ServiceName).Select(r => new ContractAreaItem(r.Item.ItemId, r.Service.ServiceCode, r.Service.ServiceName,
                        r.Service.Unit, r.Item.EstimatedQuantity, r.AreaCode)).ToList());
            }).OrderBy(d => d.UpdatedAt).ToList(),
            links.Where(l => usable.ContainsKey(l.AreaId)).Select(l => new ContractAreaOption(l.ServiceCode, usable[l.AreaId].AreaCode, usable[l.AreaId].AreaName))
                .OrderBy(o => o.AreaCode, StringComparer.Ordinal).ToList());
    }

    public async Task AssignAsync(Actor actor, string code, AssignContractAreas request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var found = await db.Contracts.AsNoTracking().Where(c => c.ContractCode == code &&
                (c.DocumentType == ContractDocumentType.Contract || c.DocumentType == ContractDocumentType.Appendix))
            .Select(c => new { c.ContractId, c.ParentContractId }).SingleOrDefaultAsync(ct) ?? throw new BusinessException("NOT_FOUND", 404);
        // The parent is locked first, like every other write to an appendix.
        if (found.ParentContractId is Guid parentId)
            await db.Contracts.Where(c => c.ContractId == parentId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        await db.Contracts.Where(c => c.ContractId == found.ContractId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        var document = await db.Contracts.SingleAsync(c => c.ContractId == found.ContractId, ct);
        if (!Drafting.Contains(document.Status))
            throw new BusinessException("STATUS", 409, new { status = ContractRules.ToClientStatus(document.Status.ToString()) });
        ContractRules.RequireVersion(document.Version, request.BaseVersion);
        if (await contracts.HasPendingCancellationAsync(document.ContractId, ct)) throw new BusinessException("CANCELLATION_PENDING");

        var appendix = document.DocumentType == ContractDocumentType.Appendix;
        var details = appendix ? await db.Set<AppendixDetails>().SingleAsync(d => d.ContractId == document.ContractId, ct) : null;
        var items = await db.Set<ContractItem>().Where(i => i.ContractId == document.ContractId).ToListAsync(ct);
        var usable = await UsableAreasAsync(ct);
        var before = new JsonArray();
        var after = new JsonArray();
        var labels = new List<string>();
        foreach (var row in request.Assignments)
        {
            var item = items.SingleOrDefault(i => i.ItemId == row.ItemId) ?? throw new BusinessException("CONFLICT");
            var service = await db.Set<Service>().AsNoTracking().SingleAsync(s => s.ServiceId == item.ServiceId, ct);
            var previous = item.AreaId is Guid old ? await db.Set<Area>().AsNoTracking().SingleAsync(a => a.AreaId == old, ct) : null;
            if (!service.RequiresArea || appendix && !Added(details!.ServiceChanges, service.ServiceCode, previous?.AreaCode)) throw new BusinessException("CONFLICT");
            if (item.AreaId is Guid current && usable.ContainsKey(current)) throw new BusinessException("AREA_ALREADY_ASSIGNED", 409, new { items = new[] { service.ServiceName } });

            var chain = await AreaChains.LockAsync(db, row.AreaCode, ct);
            var area = chain.SingleOrDefault(a => a.AreaCode == row.AreaCode);
            if (area is null || chain.Any(a => a.Status != ActiveStatus.Active))
                throw new BusinessException("AREA_INACTIVE", 409, new { items = new[] { $"{service.ServiceName} · {row.AreaCode}" } });
            if (!await db.Set<AreaService>().AnyAsync(l => l.AreaId == area.AreaId && l.ServiceId == service.ServiceId, ct))
                throw new BusinessException("AREA_SERVICE_UNAVAILABLE", 409, new { items = new[] { $"{service.ServiceName} · {row.AreaCode}" } });
            if (items.Any(i => i.ItemId != item.ItemId && i.ServiceId == item.ServiceId && i.AreaId == area.AreaId))
                throw new BusinessException("AREA_DUPLICATE", 409, new { items = new[] { $"{service.ServiceName} · {row.AreaCode}" } });

            item.AreaId = area.AreaId;
            item.AreaNameSnapshot = area.AreaName;
            if (appendix) AssignChange(document, details!, service.ServiceCode, previous?.AreaCode, area.AreaCode);
            before.Add(new JsonObject { ["serviceCode"] = service.ServiceCode, ["areaCode"] = previous?.AreaCode });
            after.Add(new JsonObject { ["serviceCode"] = service.ServiceCode, ["areaCode"] = area.AreaCode });
            labels.Add($"{service.ServiceName} tại {area.AreaName}");
        }
        document.Version++;
        await db.SaveChangesAsync(ct);

        // Older draft price lines name their area; keep them on the item they price.
        foreach (var row in request.Assignments)
        {
            var area = items.Single(i => i.ItemId == row.ItemId).AreaId;
            await db.Set<PriceListLine>().Where(l => l.ContractItemId == row.ItemId && l.AreaId != null &&
                    db.Set<PriceList>().Any(p => p.PriceListId == l.PriceListId && Editable.Contains(p.Status)))
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.AreaId, area), ct);
        }
        if (appendix)
            await effectivity.ValidateDraftAsync(document.ParentContractId!.Value, document.ContractId,
                JsonSerializer.Deserialize<AppendixDraft>(document.Content, Web)!, ct);

        var status = document.Status.ToString();
        await contracts.AuditAsync(document.ContractId, "CONTRACT_AREAS_ASSIGNED", actor.Id, status, status,
            new JsonObject { ["services"] = before }, new JsonObject { ["services"] = after }, string.Join("; ", labels), ct);
        await contracts.NotifyAsync(document.OwnerId, document.ContractId, NotificationKinds.AreaAssigned(document.ContractCode, actor.Name, string.Join(", ", labels)), ct);
        await tx.CommitAsync(ct);
    }

    private static bool Added(string? changes, string serviceCode, string? areaCode) =>
        (JsonSerializer.Deserialize<AppendixServiceChange[]>(changes ?? "[]", Web) ?? [])
            .Any(c => c.Operation == "add" && c.ServiceCode == serviceCode && c.AreaCode == areaCode);

    private static void AssignChange(Contract document, AppendixDetails details, string serviceCode, string? from, string to)
    {
        var draft = JsonSerializer.Deserialize<AppendixDraft>(document.Content, Web)!;
        draft.ServiceChanges.Single(c => c.Operation == "add" && c.ServiceCode == serviceCode && c.AreaCode == from).AreaCode = to;
        document.Content = JsonSerializer.Serialize(draft, Web);
        details.ServiceChanges = JsonSerializer.Serialize(draft.ServiceChanges, Web);
    }

    /// <summary>Areas that are Active together with every ancestor.</summary>
    private async Task<Dictionary<Guid, Area>> UsableAreasAsync(CancellationToken ct)
    {
        var areas = await db.Set<Area>().AsNoTracking().ToDictionaryAsync(a => a.AreaId, ct);
        bool Usable(Area? area)
        {
            var seen = new HashSet<Guid>();
            while (area is { Status: ActiveStatus.Active } && seen.Add(area.AreaId))
            {
                if (area.ParentAreaId is not Guid parent) return true;
                area = areas.GetValueOrDefault(parent);
            }
            return false;
        }
        return areas.Values.Where(Usable).ToDictionary(a => a.AreaId);
    }
}
