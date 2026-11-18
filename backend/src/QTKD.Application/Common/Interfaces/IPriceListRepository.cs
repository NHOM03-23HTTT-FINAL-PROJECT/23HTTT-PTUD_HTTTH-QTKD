using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Data access for SYS-PRC-01 (lập bảng giá dự thảo).</summary>
public interface IPriceListRepository
{
    /// <summary>The contract with its customer state; null when it is outside the actor's scope.</summary>
    Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct);
    Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct);
    /// <summary>Price lists of the contract that are not Cancelled, Superseded or Expired, with their lines.</summary>
    Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct);
    Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct);
    /// <summary>Runs <paramref name="validate"/> under a per-contract lock, then saves the Draft in the same transaction.</summary>
    Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        Func<Task> validate, CancellationToken ct);
}
