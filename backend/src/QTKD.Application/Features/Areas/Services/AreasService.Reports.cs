using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Read-only views: references that lock the code, price lists, contracts and the dashboard.</summary>
public sealed partial class AreasService
{
    /// <summary>What locks the area code (ARE-07): price lists, contracts and output periods referencing the area.</summary>
    public async Task<AreaReferencesDto> GetReferencesAsync(Actor actor, string idOrCode, CancellationToken ct)
    {
        var references = await repository.ReferencesAsync((await FindVisible(actor, idOrCode, ct)).AreaId, ct);
        return new AreaReferencesDto { PriceLists = references.PriceLists, Contracts = references.Contracts, OutputPeriods = references.OutputPeriods };
    }

    /// <summary>One row per price line of the area; empty when the area does not exist.</summary>
    public async Task<List<AreaPriceListDto>> GetPriceListsAsync(Actor actor, string idOrCode, AreaPriceListQuery query, CancellationToken ct)
    {
        PriceListStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var name = query.Status.Trim();
            if (name.Equals("active", StringComparison.OrdinalIgnoreCase)) status = PriceListStatus.Effective;
            else if (Enum.TryParse<PriceListStatus>(name, true, out var parsed) && Enum.IsDefined(parsed)) status = parsed;
            else throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["status"] = "Trạng thái không hợp lệ." } });
        }
        if (await repository.FindAsync(idOrCode, ct) is not { } area || !await CanSee(actor, area, ct)) return [];

        return (from p in await prices!.ViewableAsync(actor, ct)
                where (status is null || p.Status == status) && (Matches(p.CustomerCode, query.Customer) || Matches(p.CustomerName, query.Customer))
                from l in p.Lines
                where l.AreaId == area.AreaId && Matches(l.ServiceName, query.Service)
                orderby p.Status == PriceListStatus.Effective descending, p.EffectiveFrom descending, p.Code, l.ServiceName
                select new AreaPriceListDto
                {
                    Code = p.Code,
                    Customer = p.CustomerName,
                    Contract = p.ContractTitle,
                    Services = l.ServiceName,
                    UnitPrice = l.UnitPrice,
                    Unit = l.Unit,
                    From = p.EffectiveFrom.ToString("yyyy-MM-dd"),
                    To = p.EffectiveTo.ToString("yyyy-MM-dd"),
                    Status = p.Status == PriceListStatus.Effective ? "active" : JsonNamingPolicy.CamelCase.ConvertName(p.Status.ToString()),
                }).ToList();
    }

    private static bool Matches(string value, string? filter) =>
        string.IsNullOrWhiteSpace(filter) || value.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Empty when the area does not exist. Volume figures are placeholders until the output module exists.</summary>
    public async Task<AreaContractsDto> GetContractsAsync(Actor actor, string idOrCode, CancellationToken ct)
    {
        var result = new AreaContractsDto();
        if (await repository.FindAsync(idOrCode, ct) is not { } area || !await CanSee(actor, area, ct)) return result;

        result.Items = (await repository.ContractsAsync(area.AreaId, ct)).Select(c => new AreaContractItemDto
        {
            Code = c.Title,
            Customer = c.CustomerName ?? "Khách hàng",
            From = c.StartDate.ToString("yyyy-MM-dd"),
            To = c.EndDate.ToString("yyyy-MM-dd"),
            Volume = 0,
            VolumeUnit = "container",
        }).ToList();
        if (result.Items.Count > 0)
            result.Output = new AreaOutputSummaryDto { Period = Now.ToString("MM/yyyy"), Lifts = 0, StorageTeuDays = 0 };
        return result;
    }

    public async Task<AreaDashboardDto> GetDashboardAsync(Actor actor, CancellationToken ct)
    {
        var all = await VisibleAreas(actor, ct);
        var level1 = all.Where(a => a.Level == 1).ToList();
        var now = Now;
        var suspendedAreas = new List<SuspendedAreaDashboardDto>();
        var byId = (await repository.ListAllAsync(ct)).ToDictionary(a => a.AreaId);
        var suspensions = new Dictionary<Guid, AreaHistoryRecord?>();
        foreach (var area in all.Where(a => a.Status == ActiveStatus.Suspended))
        {
            // Suspending a parent logs only on the parent, so the cause is the latest suspension up the chain.
            AreaHistoryRecord? statusChange = null;
            for (var node = area; node is not null; node = node.ParentAreaId is { } parentId ? byId.GetValueOrDefault(parentId) : null)
            {
                if (!suspensions.TryGetValue(node.AreaId, out var own))
                    suspensions[node.AreaId] = own = (await repository.HistoryAsync(node.AreaId, ct))
                        .LastOrDefault(row => CurrentAction(row.Action) == StatusChanged
                            && string.Equals(row.StatusAfter, nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase));
                if (own is not null && (statusChange is null || own.ActedAt > statusChange.ActedAt)) statusChange = own;
            }
            suspendedAreas.Add(new SuspendedAreaDashboardDto
            {
                Area = ToDto(area),
                Reason = statusChange?.Note,
                ChangedBy = statusChange?.ActorName,
                ChangedAt = statusChange?.ActedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            });
        }
        return new AreaDashboardDto
        {
            TotalAreas = all.Count,
            ActiveCount = all.Count(a => a.Status == ActiveStatus.Active),
            SuspendedCount = all.Count(a => a.Status == ActiveStatus.Suspended),
            Level1Count = level1.Count,
            Level1Names = level1.Select(a => a.AreaName).Take(3).ToList(),
            Level2Count = all.Count(a => a.Level == 2),
            Level3Count = all.Count(a => a.Level == 3),
            IncompleteCount = all.Count(a => a.AreaM2 <= 0 || a.Capacity <= 0),
            IncompleteAreas = all.Where(a => a.AreaM2 <= 0 || a.Capacity <= 0)
                .OrderBy(a => a.AreaCode).Take(5).Select(ToDto).ToList(),
            UnassignedAreas = all.Where(a => a.Status == ActiveStatus.Active
                    && !a.AreaAssignments.Any(assignment => assignment.FromDate <= now
                        && (assignment.ToDate == null || assignment.ToDate > now)))
                .OrderBy(a => a.AreaCode).Take(5).Select(ToDto).ToList(),
            SuspendedAreas = suspendedAreas
                .OrderByDescending(area => area.ChangedAt)
                .ThenBy(area => area.Area.AreaCode)
                .ToList(),
            // RowVersion is the available change-order signal on Area; code is only the deterministic tie-breaker.
            RecentAreas = all.OrderByDescending(a => a.RowVersion).ThenByDescending(a => a.AreaCode)
                .Take(5).Select(ToDto).ToList(),
            AreaTree = Tree(all),
        };
    }

    private async Task<bool> CanSee(Actor actor, Area area, CancellationToken ct) =>
        await VisibleAreaIds(actor, ct) is not { } visible || visible.Contains(area.AreaId);
}
