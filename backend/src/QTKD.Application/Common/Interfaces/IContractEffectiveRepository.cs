using QTKD.Domain.Contracts;

namespace QTKD.Application.Common.Interfaces;

public interface IContractEffectiveRepository
{
    Task<EffectiveContractRecord> GetAsync(Actor actor, string code, DateOnly at, CancellationToken ct);
}
public sealed record EffectiveContractRecord(Guid Id, string Code, int Version, string Status,
    DateOnly OriginalEnd, DateOnly EffectiveEnd, bool IsEffective, string OriginalContent,
    IReadOnlyList<EffectiveServiceRecord> Services, IReadOnlyList<AppendixEffect> ApplicableAppendices);
public sealed record EffectiveServiceRecord(string ServiceCode, string ServiceName, string Unit, string? AreaCode, string? AreaName);
