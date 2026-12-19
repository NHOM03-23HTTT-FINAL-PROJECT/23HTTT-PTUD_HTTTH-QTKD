using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Signatures;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class OutputRepository
{
    private IQueryable<VolumeLine> FilterLines(IQueryable<VolumeLine> lines, OutputFilter filter)
    {
        if (filter.CustomerId is Guid customer) lines = lines.Where(l => AllPeriods.Any(p =>
            p.VolumePeriodId == l.VolumePeriodId && db.Contracts.Any(c => c.ContractId == p.ContractId && c.CustomerId == customer)));
        if (filter.ContractId is Guid contract) lines = lines.Where(l => AllPeriods.Any(p => p.VolumePeriodId == l.VolumePeriodId && p.ContractId == contract));
        if (filter.ServiceId is Guid service) lines = lines.Where(l => l.ServiceId == service);
        if (filter.AreaId is Guid area) lines = lines.Where(l => l.AreaId == area);
        if (filter.CustomerIds is { Length: > 0 } customers) lines = lines.Where(l => AllPeriods.Any(p =>
            p.VolumePeriodId == l.VolumePeriodId && db.Contracts.Any(c => c.ContractId == p.ContractId && customers.Contains(c.CustomerId))));
        if (filter.ContractIds is { Length: > 0 } contracts) lines = lines.Where(l => AllPeriods.Any(p => p.VolumePeriodId == l.VolumePeriodId && contracts.Contains(p.ContractId)));
        if (filter.ServiceIds is { Length: > 0 } services) lines = lines.Where(l => services.Contains(l.ServiceId));
        if (filter.AreaIds is { Length: > 0 } areas) lines = lines.Where(l => l.AreaId.HasValue && areas.Contains(l.AreaId.Value));
        if (filter.Statuses is { Length: > 0 } statuses && statuses.Contains("Locked") != statuses.Contains("Open"))
        {
            var locked = statuses.Contains("Locked");
            lines = lines.Where(l => AllPeriods.Any(p => p.VolumePeriodId == l.VolumePeriodId && (p.Status == VolumeStatus.Locked && p.ActiveUnlockId == null) == locked));
        }
        if (!string.IsNullOrWhiteSpace(filter.Code))
        {
            var code = filter.Code.Trim();
            var upper = code.ToUpperInvariant();
            // Imported records may preserve their original case. UUID suffixes were stored in lowercase.
            var legacy = upper.StartsWith("SL-", StringComparison.Ordinal) && upper.Length == 40
                ? upper[..8] + upper[8..].ToLowerInvariant()
                : upper;
            lines = lines.Where(l => l.PublicCode == upper || l.RecordCode == code || l.RecordCode == legacy);
        }
        if (filter.From is DateOnly from) lines = lines.Where(l => l.PerformedAt >= LocalMidnight(from));
        if (filter.To is DateOnly to) lines = lines.Where(l => l.PerformedAt < LocalMidnight(to.AddDays(1)));
        if (filter.Status is "Locked" or "Open")
        {
            var locked = filter.Status == "Locked";
            lines = lines.Where(l => AllPeriods.Any(p => p.VolumePeriodId == l.VolumePeriodId && (p.Status == VolumeStatus.Locked && p.ActiveUnlockId == null) == locked));
        }
        return lines;
    }

    public async Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct)
    {
        // Date -> customer/contract -> service -> area -> lock state. Never derive choices from a page.
        var dated = FilterLines(ScopedLines(actor, now), filter with { CustomerId = null, ContractId = null, ServiceId = null, AreaId = null, Status = null, Code = null, CustomerIds = null, ContractIds = null, ServiceIds = null, AreaIds = null, Statuses = null });
        var customerRows = await (from c in db.Contracts.AsNoTracking()
                               join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                               where AllPeriods.Any(p => p.ContractId == c.ContractId && dated.Any(l => l.VolumePeriodId == p.VolumePeriodId))
                               select new { customer.CustomerId, customer.CustomerName })
            .Distinct().OrderBy(c => c.CustomerName).ToListAsync(ct);
        var customers = customerRows.Select(c => new OutputChoice(c.CustomerId, c.CustomerName)).ToArray();
        var selectedCustomers = filter.CustomerIds ?? [];
        var contracts = await (from c in db.Contracts.AsNoTracking()
                               join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                               where (!filter.CustomerId.HasValue || c.CustomerId == filter.CustomerId) &&
                                   (selectedCustomers.Length == 0 || selectedCustomers.Contains(c.CustomerId)) &&
                                   AllPeriods.Any(p => p.ContractId == c.ContractId && dated.Any(l => l.VolumePeriodId == p.VolumePeriodId))
                               orderby c.ContractCode
                               select new OutputContract(c.ContractId, c.ContractCode, customer.CustomerId, customer.CustomerName, null)).ToListAsync(ct);
        var scoped = FilterLines(dated, new(filter.CustomerId, filter.ContractId, null, null, null, null, null, CustomerIds: filter.CustomerIds, ContractIds: filter.ContractIds));
        var services = await db.Services.AsNoTracking().Where(s => scoped.Any(l => l.ServiceId == s.ServiceId))
            .OrderBy(s => s.ServiceName).Select(s => new OutputChoice(s.ServiceId, s.ServiceName, s.Unit, s.RequiresArea)).ToListAsync(ct);
        var serviced = FilterLines(scoped, new(null, null, filter.ServiceId, null, null, null, null, ServiceIds: filter.ServiceIds));
        var areas = await db.Areas.AsNoTracking().Where(a => serviced.Any(l => l.AreaId == a.AreaId))
            .OrderBy(a => a.AreaCode).Select(a => new OutputChoice(a.AreaId, a.AreaCode + " · " + a.AreaName, null, false)).ToListAsync(ct);
        var final = FilterLines(serviced, new(null, null, null, filter.AreaId, null, null, null, AreaIds: filter.AreaIds));
        var states = await AllPeriods.Where(p => final.Any(l => l.VolumePeriodId == p.VolumePeriodId))
            .Select(p => p.Status == VolumeStatus.Locked && p.ActiveUnlockId == null).Distinct().ToListAsync(ct);
        return new(customers, contracts, services, areas, states.Order().Select(locked => locked ? "Locked" : "Open").ToArray());
    }

    public async Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct)
    {
        Guid? contractId = query.ContractId;
        OutputListItem? line = null;
        if (lineId is Guid id)
        {
            line = await Get(actor, id, now, ct);
            if (contractId.HasValue && contractId != line.ContractId) throw new BusinessException("OUTPUT_INVALID", 422);
            contractId = line.ContractId;
        }
        var contracts = await (from c in EligibleContracts(actor, now)
                               join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                               where c.Status == ContractStatus.Signed || c.Status == ContractStatus.Active || c.Status == ContractStatus.Expired || c.Status == ContractStatus.Terminated
                               let signedAt = db.Set<SigningSession>().Where(s => s.ContractId == c.ContractId && s.Status == SigningStatus.Succeeded &&
                                   s.CompanySignedAt != null && s.CustomerSignedAt != null &&
                                   Attachments.Any(f => f.AttachmentId == s.SignedFileId && f.ContractId == c.ContractId) &&
                                   !db.Set<SigningEvidence>().Any(e => e.SigningSessionId == s.SigningSessionId && e.DocumentVersion != c.Version))
                                   .Max(s => s.CompanySignedAt > s.CustomerSignedAt ? s.CompanySignedAt : s.CustomerSignedAt)
                               where signedAt != null
                               orderby c.ContractCode
                               select new OutputContract(c.ContractId, c.ContractCode, customer.CustomerId, customer.CustomerName, signedAt)).ToListAsync(ct);
        DateTime? completedAt = null;
        OutputInputOptions Empty(string? error = null, bool locked = false) => new(contracts, [], [], [], contractId, completedAt, locked, error);
        if (contractId is not Guid selected) return Empty();
        var contract = await InputContract(actor, selected, now, ct);
        completedAt = await SigningCompletedAt(contract, ct);
        if (contract.Status is not (ContractStatus.Signed or ContractStatus.Active or ContractStatus.Expired or ContractStatus.Terminated or ContractStatus.Cancelled))
            return Empty("OUTPUT_CONTRACT_NOT_SIGNED");
        if (completedAt is null) return Empty("OUTPUT_SIGNING_EVIDENCE_MISSING");
        if (line?.PeriodStatus == "Locked") return Empty("OUTPUT_LOCKED", true);
        if (line?.InUnlockScope == false) return Empty("OUTPUT_UNLOCK_OUTSIDE_SCOPE", true);
        if (line?.AreaSourceId != null) return Empty("OUTPUT_SOURCE_RECHECK");
        if (query.PerformedAt is not { } at) return Empty();
        if (at.UtcDateTime < completedAt) return Empty("OUTPUT_BEFORE_CONTRACT_SIGNING");
        var date = LocalDate(at.UtcDateTime);
        var billing = date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        if (line != null && billing != line.BillingPeriod) return Empty("OUTPUT_INVALID");
        if (line?.PeriodStatus != "Adjusting" && await IsLocked(selected, billing, ct)) return Empty("OUTPUT_LOCKED", true);
        var effects = await appendices.Effects(selected, ct);
        var end = await appendices.End(selected, contract.EndDate, effects, date, ct);
        if (contract.Status == ContractStatus.Cancelled || date < contract.StartDate || date > end) return Empty("OUTPUT_OUTSIDE_TERM");
        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services on i.ServiceId equals s.ServiceId
                              from a in db.Areas.Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == selected
                              select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        var keys = ContractEffectivity.Services(original.Select(i => new ServiceAdjustment(i.ServiceCode, i.AreaCode, "add").Key),
            ContractEffectivity.Applicable(effects, date, end));
        var parts = keys.Select(key => key.Split('\u001f')).ToArray();
        var serviceCodes = parts.Select(k => k[0]).Distinct().ToArray();
        var areaCodes = parts.Where(k => k[1] != "").Select(k => k[1]).Distinct().ToArray();
        var services = await db.Services.AsNoTracking().Where(s => serviceCodes.Contains(s.ServiceCode)).OrderBy(s => s.ServiceName).ToListAsync(ct);
        var assigned = AssignedAreas(actor, now);
        var areas = await db.Areas.AsNoTracking().Where(a => areaCodes.Contains(a.AreaCode) && assigned.Contains(a.AreaId) && a.Status == ActiveStatus.Active)
            .OrderBy(a => a.AreaCode).ToListAsync(ct);
        var areaIds = areas.Select(a => a.AreaId).ToArray();
        var serviceIds = services.Select(s => s.ServiceId).ToArray();
        var links = await db.AreaServices.Where(a => areaIds.Contains(a.AreaId) && serviceIds.Contains(a.ServiceId))
            .Select(a => new { a.ServiceId, a.AreaId }).ToListAsync(ct);
        var allowed = links.Select(a => (a.ServiceId, a.AreaId)).ToHashSet();
        var byService = services.ToDictionary(s => s.ServiceCode);
        var byArea = areas.ToDictionary(a => a.AreaCode);
        var pairs = new List<OutputServiceArea>();
        foreach (var part in parts)
        {
            if (!byService.TryGetValue(part[0], out var service)) continue;
            if (part[1] == "" && !service.RequiresArea) pairs.Add(new(service.ServiceId, null));
            else if (byArea.TryGetValue(part[1], out var area) && allowed.Contains((service.ServiceId, area.AreaId))) pairs.Add(new(service.ServiceId, area.AreaId));
        }
        return new(contracts, services.Where(s => pairs.Any(p => p.ServiceId == s.ServiceId))
                .Select(s => new OutputChoice(s.ServiceId, s.ServiceName, s.Unit, s.RequiresArea)).ToArray(),
            areas.Where(a => pairs.Any(p => p.AreaId == a.AreaId)).Select(a => new OutputChoice(a.AreaId, a.AreaCode + " · " + a.AreaName)).ToArray(),
            pairs, selected, completedAt, false, null);
    }
}
