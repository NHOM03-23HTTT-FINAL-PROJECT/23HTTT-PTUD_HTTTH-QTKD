using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class AreaOutputReads(QtkdDbContext db) : IAreaOutputSource
{
    public async Task<IReadOnlyList<AreaOutputLine>> LinesAsync(IReadOnlyCollection<Guid> areaIds, string firstPeriod, string lastPeriod, CancellationToken ct) =>
        await (from l in db.Set<VolumeLine>().AsNoTracking()
               join p in db.Set<VolumePeriod>().AsNoTracking() on l.VolumePeriodId equals p.VolumePeriodId
               join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
               join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
               join s in db.Services.AsNoTracking() on l.ServiceId equals s.ServiceId
               join a in db.Areas.AsNoTracking() on l.AreaId equals a.AreaId
               where l.AreaId != null && areaIds.Contains(l.AreaId.Value)
                   && string.Compare(p.BillingPeriod, firstPeriod) >= 0 && string.Compare(p.BillingPeriod, lastPeriod) <= 0
               select new AreaOutputLine(p.BillingPeriod, p.Status, c.ContractId, c.ContractCode, customer.CustomerName, s.ServiceName, l.Quantity,
                   l.Unit ?? s.Unit, a.AreaId, l.AreaCodeSnapshot ?? a.AreaCode, l.AreaNameSnapshot ?? a.AreaName))
            .ToListAsync(ct);
}
