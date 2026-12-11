using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

public sealed class ContractVolumeService(IContractRepository contracts, IContractVolumeRepository volumes)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public async Task<ContractVolumes> Get(Actor actor, string code, CancellationToken ct)
    {
        // Other roles may open the contract but not its volumes; sales scope is enforced by FindAsync.
        if (actor.Role is not ("SalesStaff" or "SalesManager"))
            throw new BusinessException("FORBIDDEN", 403);
        var contract = await contracts.FindAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var snapshots = await volumes.LockedAsync(contract.Id, ct);
        return new(snapshots.GroupBy(s => s.BillingPeriod).OrderByDescending(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            var latest = g.MaxBy(s => s.Revision)!;
            var lines = JsonSerializer.Deserialize<Snapshot>(latest.Snapshot, Web)!.Groups
                .GroupBy(x => (x.Service, x.Unit))
                .Select(x => new ContractVolumeLine(x.Key.Service, x.Key.Unit, x.Sum(y => y.Quantity)))
                .OrderBy(x => x.Service).ThenBy(x => x.Unit).ToList();
            return new ContractVolumePeriod(g.Key, DateTime.SpecifyKind(latest.LockedAt, DateTimeKind.Utc), lines);
        }).ToList());
    }

    private sealed record Snapshot(OutputGroup[] Groups);
}

public sealed record ContractVolumes(IReadOnlyList<ContractVolumePeriod> Periods);
public sealed record ContractVolumePeriod(string BillingPeriod, DateTime LockedAt, IReadOnlyList<ContractVolumeLine> Lines);
public sealed record ContractVolumeLine(string Service, string Unit, decimal Quantity);
