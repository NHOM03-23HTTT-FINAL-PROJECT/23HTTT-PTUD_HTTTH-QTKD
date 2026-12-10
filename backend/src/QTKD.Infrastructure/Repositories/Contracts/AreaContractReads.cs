using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

public partial class ContractRepository : IAreaContractSource
{
    private static readonly JsonSerializerOptions ServiceChangeJson = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AreaLinkedContract>> LinkedAsync(Actor actor, IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
    {
        var areaCodes = (await Areas.Where(a => areaIds.Contains(a.AreaId)).Select(a => a.AreaCode).ToListAsync(ct)).ToHashSet();

        // An appendix can bring a contract into an area its own items never named.
        var changes = await (from d in db.Set<AppendixDetails>().AsNoTracking()
                             join a in db.Contracts.AsNoTracking() on d.ContractId equals a.ContractId
                             where d.ServiceChanges != "[]" && a.ParentContractId != null
                             select new { ParentId = a.ParentContractId!.Value, d.ServiceChanges }).ToListAsync(ct);
        var added = changes.Where(c => (JsonSerializer.Deserialize<ServiceAdjustment[]>(c.ServiceChanges, ServiceChangeJson) ?? [])
                .Any(s => s.AreaCode is not null && areaCodes.Contains(s.AreaCode)))
            .Select(c => c.ParentId).ToHashSet().ToArray();

        var rows = await (from c in db.Contracts.AsNoTracking()
                          where c.DocumentType == ContractDocumentType.Contract && c.Status != ContractStatus.Rejected &&
                              c.Status != ContractStatus.Cancelled &&
                              (added.Contains(c.ContractId) || Items.Any(i => i.ContractId == c.ContractId && i.AreaId != null && areaIds.Contains(i.AreaId.Value)))
                          join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
                          join owner in Users on c.OwnerId equals owner.UserId
                          select new { Contract = c, customer.CustomerCode, customer.CustomerName, customer.TaxCode, owner.FullName }).ToListAsync(ct);
        var ids = rows.Select(r => r.Contract.ContractId).ToArray();
        var inScope = (await Scoped(actor).Where(c => ids.Contains(c.ContractId)).Select(c => c.ContractId).ToListAsync(ct)).ToHashSet();

        var appendices = (await AppendixEffectivityQuery.Read(db)
                .Where(r => r.Contract.ParentContractId != null && ids.Contains(r.Contract.ParentContractId.Value)).ToListAsync(ct))
            .ToLookup(r => r.Contract.ParentContractId!.Value, r => new AppendixEffect(r.Contract.ContractId, r.Contract.ContractCode,
                r.Contract.Status.ToString(), r.Details.EffectiveFrom, r.Details.ApplicableUntil, r.Details.OriginalEndDate,
                r.Details.NewContractEndDate, JsonSerializer.Deserialize<ServiceAdjustment[]>(r.Details.ServiceChanges, ServiceChangeJson) ?? [],
                HasSignature: r.Signed));
        var items = (await (from i in Items
                            join s in Services on i.ServiceId equals s.ServiceId
                            from a in Areas.Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                            where ids.Contains(i.ContractId)
                            select new { i.ContractId, s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct))
            .ToLookup(i => i.ContractId, i => new ServiceAdjustment(i.ServiceCode, i.AreaCode, "add").Key);
        var serviceNames = await Services.ToDictionaryAsync(s => s.ServiceCode, s => s.ServiceName, ct);
        var notRenewed = (await db.Set<ContractNonRenewal>().AsNoTracking().Where(n => ids.Contains(n.ContractId) && n.SupersededAt == null)
            .Select(n => n.ContractId).ToListAsync(ct)).ToHashSet();
        var proposals = await db.Set<RenewalProposal>().AsNoTracking()
            .Where(p => ids.Contains(p.ContractId) && RenewalProposalStatus.Open.Contains(p.Status))
            .ToDictionaryAsync(p => p.ContractId, p => p.Status, ct);

        var today = ContractCalendar.Today(clock ?? TimeProvider.System);
        var result = new List<AreaLinkedContract>();
        foreach (var row in rows)
        {
            var contract = row.Contract;
            var effects = appendices[contract.ContractId].ToList();
            var end = ContractEffectivity.End(contract.EndDate, effects, today);
            var applicable = contract.Status == ContractStatus.Active ? ContractEffectivity.Applicable(effects, today, end) : [];
            // A key is "service code, separator, area code".
            var services = ContractEffectivity.Services(items[contract.ContractId], applicable)
                .Select(key => key.Split('\u001f'))
                .Where(key => areaCodes.Contains(key[1]))
                .OrderBy(key => key[1]).ThenBy(key => key[0])
                .Select(key => new AreaContractServiceDto(serviceNames[key[0]], key[1]))
                .ToList();
            if (services.Count == 0) continue;
            var renewal = RenewalState.Of(effects.Any(a => a.NewEnd > end && a.Reserves), end > contract.EndDate,
                notRenewed.Contains(contract.ContractId), proposals.GetValueOrDefault(contract.ContractId));
            result.Add(new AreaLinkedContract(contract.ContractCode, contract.ContractType, contract.Status.ToString(), row.CustomerCode,
                row.CustomerName, row.TaxCode, row.FullName, contract.StartDate, end, renewal, inScope.Contains(contract.ContractId), services));
        }
        return result;
    }
}
