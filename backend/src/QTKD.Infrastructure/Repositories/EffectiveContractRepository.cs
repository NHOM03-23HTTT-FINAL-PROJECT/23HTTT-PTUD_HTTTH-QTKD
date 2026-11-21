using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

public sealed class EffectiveContractRepository(QtkdDbContext db, IContractRepository contracts,
    AppendixEffectivity effectivity) : IContractEffectiveRepository
{
    public async Task<EffectiveContractRecord> GetAsync(Actor actor, string code, DateOnly at, CancellationToken ct)
    {
        var record = await contracts.FindAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var effects = await effectivity.Effects(record.Id, ct);
        var end = ContractEffectivity.End(record.EndDate, effects, at);
        var signed = record.Status is "Signed" or "Active" || await db.Set<SigningSession>().AsNoTracking()
            .AnyAsync(s => s.ContractId == record.Id && s.Status == SigningStatus.Succeeded, ct) ||
            await db.Set<AuditLog>().AsNoTracking().AnyAsync(a => a.EntityId == record.Id && a.Action == "CONTRACT_EXPIRED" &&
                (a.StatusBefore == "Signed" || a.StatusBefore == "Active"), ct);
        var effective = signed && record.Status != "Cancelled" && record.StartDate <= at && at <= end;
        var applicable = effective ? ContractEffectivity.Applicable(effects, at, end) : [];
        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                              from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == record.Id
                              select new EffectiveServiceRecord(s.ServiceCode, s.ServiceName, s.Unit,
                                  a == null ? null : a.AreaCode, a == null ? null : a.AreaName)).ToListAsync(ct);
        var keys = ContractEffectivity.Services(original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key), applicable);
        var changes = applicable.SelectMany(a => a.Services).ToList();
        var missing = changes.Where(s => s.Operation == "add" && keys.Contains(s.Key) &&
                                        !original.Any(o => o.ServiceCode == s.ServiceCode && o.AreaCode == s.AreaCode)).DistinctBy(s => s.Key).ToList();
        var serviceCodes = missing.Select(s => s.ServiceCode).ToArray();
        var areaCodes = missing.Select(s => s.AreaCode).ToArray();
        var services = await db.Services.AsNoTracking().Where(s => serviceCodes.Contains(s.ServiceCode)).ToListAsync(ct);
        var areas = await db.Areas.AsNoTracking().Where(a => areaCodes.Contains(a.AreaCode)).ToListAsync(ct);
        original.AddRange(missing.Select(s =>
        {
            var service = services.Single(x => x.ServiceCode == s.ServiceCode);
            return new EffectiveServiceRecord(service.ServiceCode, service.ServiceName, service.Unit, s.AreaCode,
                areas.SingleOrDefault(a => a.AreaCode == s.AreaCode)?.AreaName);
        }));
        return new(record.Id, code, record.Version, record.Status, record.EndDate, end, effective,
            record.Content, original.Where(s => keys.Contains(new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key)).ToList(), applicable);
    }
}
