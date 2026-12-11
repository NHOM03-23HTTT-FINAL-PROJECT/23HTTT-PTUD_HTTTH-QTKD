using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class OutputRepository
{
    private IQueryable<AreaOutputSource> AreaSourceVersions => db.Set<AreaOutputSource>().AsNoTracking();

    private IQueryable<AreaOutputSource> ScopedAreaSources(Actor actor, Guid? areaId, DateTime now)
    {
        var areas = AssignedAreas(actor, now);
        return AreaSourceVersions.Where(s => areas.Contains(s.AreaId) && (!areaId.HasValue || s.AreaId == areaId));
    }

    /// <summary>Viewing one area's handovers: only Operations Staff are limited to their assigned areas.</summary>
    private IQueryable<AreaOutputSource> ViewedAreaSources(Actor actor, Guid? areaId, DateTime now) =>
        areaId.HasValue && actor.Role != nameof(UserRole.OperationsStaff)
            ? AreaSourceVersions.Where(s => s.AreaId == areaId)
            : ScopedAreaSources(actor, areaId, now);

    public async Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct)
    {
        var manager = areaId.HasValue;
        if (manager && actor.Role == nameof(UserRole.OperationsStaff)) await RequireAssignedArea(actor, areaId!.Value, now, ct);
        var sources = ViewedAreaSources(actor, areaId, now)
            .Where(s => !AreaSourceVersions.Any(next => next.SourceId == s.SourceId && next.Revision > s.Revision));
        return await (from s in sources
                      join contract in db.Contracts.AsNoTracking() on s.ContractId equals contract.ContractId
                      join customer in db.Set<Customer>().AsNoTracking() on contract.CustomerId equals customer.CustomerId
                      join service in db.Services.AsNoTracking() on s.ServiceId equals service.ServiceId
                      join managerUser in db.UserAccounts.AsNoTracking() on s.ConfirmedBy equals managerUser.UserId
                      from line in AllLines.Where(l => l.AreaSourceId == s.SourceId).DefaultIfEmpty()
                      let locked = AllPeriods.Any(p => p.ContractId == s.ContractId && p.BillingPeriod == s.BillingPeriod &&
                          p.Status == VolumeStatus.Locked && (p.ActiveUnlockId == null || line == null ||
                          !db.Set<OutputUnlockLine>().Any(l => l.UnlockId == p.ActiveUnlockId && l.LineId == line.VolumeLineId)))
                      where manager || (!locked && (line == null || line.AreaSourceRevision < s.Revision))
                      orderby s.ConfirmedAt descending, s.SourceId
                      select new AreaSourceItem(s.SourceId, s.Revision, s.Reference, s.ContractId, contract.ContractCode,
                          customer.CustomerName, s.BillingPeriod, s.AreaId, s.AreaCode, s.AreaName, s.ServiceId, service.ServiceName,
                          s.Quantity, s.Unit, s.PerformedAt, managerUser.FullName, s.ConfirmedAt, s.EvidenceName,
                          line == null ? null : line.VolumeLineId, line == null ? null : line.Version,
                          line == null ? null : line.AreaSourceRevision, locked)).ToListAsync(ct);
    }

    public async Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct)
    {
        var sources = ScopedAreaSources(actor, areaId, now).Where(s => s.SourceId == id);
        if (!await sources.AnyAsync(s => s.Revision == 1, ct)) throw new BusinessException("NOT_FOUND", 404);
        // Serialize receipts and new handovers on the immutable first revision.
        await db.Set<AreaOutputSource>().FromSqlInterpolated($"""
            SELECT * FROM qtkd.area_output_source WHERE source_id = {id} AND revision = 1 FOR UPDATE
            """).AsNoTracking().ToListAsync(ct);
        return await sources.OrderByDescending(s => s.Revision).FirstOrDefaultAsync(ct) ?? throw new BusinessException("NOT_FOUND", 404);
    }

    public async Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct) =>
        await ViewedAreaSources(actor, areaId, now).SingleOrDefaultAsync(s => s.SourceId == id && s.Revision == revision, ct)
        ?? throw new BusinessException("NOT_FOUND", 404);

    public Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct) =>
        AllLines.SingleOrDefaultAsync(l => l.AreaSourceId == sourceId, ct);

    public async Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string period, CancellationToken ct) =>
        (await db.Set<VolumePeriod>().FromSqlInterpolated($"""
            SELECT * FROM qtkd.volume_period WHERE contract_id = {contractId} AND billing_period = {period} FOR UPDATE
            """).ToListAsync(ct)).SingleOrDefault();

    public void AddAreaSource(AreaOutputSource source) => db.Add(source);

    public Task<AreaOutputSource?> AreaSourceWithReference(Guid areaId, Guid contractId, string reference, CancellationToken ct) =>
        AreaSourceVersions.FirstOrDefaultAsync(s => s.Revision == 1 && s.AreaId == areaId && s.ContractId == contractId && s.Reference == reference, ct);

    public async Task<OutputOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct)
    {
        await RequireAssignedArea(actor, areaId, now, ct);
        var contracts = await (from c in AreaHandoverContracts(areaId)
                               join customer in db.Set<Customer>() on c.CustomerId equals customer.CustomerId
                               where c.Status == ContractStatus.Signed || c.Status == ContractStatus.Active
                               orderby c.ContractCode
                               select new OutputContract(c.ContractId, c.ContractCode, customer.CustomerId, customer.CustomerName)).ToListAsync(ct);
        var services = await (from s in db.Services.AsNoTracking()
                              join mapping in db.AreaServices on s.ServiceId equals mapping.ServiceId
                              where mapping.AreaId == areaId
                              orderby s.ServiceName
                              select new OutputChoice(s.ServiceId, s.ServiceName, s.Unit)).ToListAsync(ct);
        return new(contracts, services, []);
    }

    public async Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct)
    {
        await RequireAssignedArea(actor, areaId, now, ct);
        return await AreaHandoverContracts(areaId).SingleOrDefaultAsync(c => c.ContractId == contractId, ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
    }

    private IQueryable<Contract> AreaHandoverContracts(Guid areaId) =>
        db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract &&
            db.Set<ContractItem>().Any(i => i.AreaId == areaId &&
                (i.ContractId == c.ContractId || db.Contracts.Any(a => a.ContractId == i.ContractId &&
                    a.ParentContractId == c.ContractId && a.DocumentType == ContractDocumentType.Appendix &&
                    (a.Status == ContractStatus.Signed || a.Status == ContractStatus.Active)))));

    private async Task RequireAssignedArea(Actor actor, Guid areaId, DateTime now, CancellationToken ct)
    {
        if (!await AssignedAreas(actor, now).ContainsAsync(areaId, ct)) throw new BusinessException("NOT_FOUND", 404);
    }
}
