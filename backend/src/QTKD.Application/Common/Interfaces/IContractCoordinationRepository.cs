using QTKD.Application.Features.ContractApprovals;

namespace QTKD.Application.Common.Interfaces;

public interface IContractCoordinationRepository
{
    Task<IReadOnlyList<ReviewCoordination>> ListAsync(Guid? contractId, CancellationToken ct);
    Task<T> InLockedContractAsync<T>(Guid contractId, Func<Task<T>> action, CancellationToken ct);
    Task AssertReviewerAsync(ReviewActor actor, CancellationToken ct);
    Task AssertResponderAsync(Guid actorId, string department, CancellationToken ct);
    Task<bool> DepartmentExistsAsync(string department, CancellationToken ct);
    Task AppendAsync(Guid actorId, ReviewCoordination value, Guid? replyRecipientId, CancellationToken ct);
}
