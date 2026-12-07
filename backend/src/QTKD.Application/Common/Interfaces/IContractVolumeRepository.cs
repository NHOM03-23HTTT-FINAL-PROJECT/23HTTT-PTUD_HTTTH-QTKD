namespace QTKD.Application.Common.Interfaces;

public interface IContractVolumeRepository
{
    Task<IReadOnlyList<LockedVolumeSnapshot>> LockedAsync(Guid contractId, CancellationToken ct);
}

public sealed record LockedVolumeSnapshot(string BillingPeriod, int Revision, DateTime LockedAt, string Snapshot);
