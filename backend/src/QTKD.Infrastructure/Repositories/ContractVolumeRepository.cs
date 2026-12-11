using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractVolumeRepository(QtkdDbContext db) : IContractVolumeRepository
{
    public async Task<IReadOnlyList<LockedVolumeSnapshot>> LockedAsync(Guid contractId, CancellationToken ct) =>
        await (from p in db.Set<VolumePeriod>().AsNoTracking()
               join v in db.Set<VolumePeriodVersion>().AsNoTracking() on p.VolumePeriodId equals v.VolumePeriodId
               where p.ContractId == contractId && p.Status == VolumeStatus.Locked
               select new LockedVolumeSnapshot(p.BillingPeriod, v.Revision, v.LockedAt, v.Snapshot)).ToListAsync(ct);
}
