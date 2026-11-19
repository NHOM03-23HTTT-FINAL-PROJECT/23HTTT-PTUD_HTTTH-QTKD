using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

public interface IContractWithdrawalRepository
{
    Task<IReadOnlyList<ChangeRequest>> RequestsAsync(Guid contractId, CancellationToken ct);
    Task AddAsync(ChangeRequest request, CancellationToken ct);
    Task DecideAsync(Guid id, Guid actor, bool approve, string? comment, CancellationToken ct);
    Task ReturnDraftAsync(Guid contractId, Guid roundId, CancellationToken ct);
}
