using QTKD.Application.Features.Contracts.Renewals;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

public interface IContractRenewalRepository
{
    /// <summary>Contract with its current end date; locks the contract row when <paramref name="lockRow"/> is set.</summary>
    Task<RenewalContract?> ContractAsync(string code, bool lockRow, CancellationToken ct);
    Task<RenewalContract?> ContractAsync(Guid id, bool lockRow, CancellationToken ct);
    Task<RenewalStatusFacts> StatusAsync(RenewalContract contract, CancellationToken ct);
    Task<RenewalProposal?> ProposalAsync(string code, CancellationToken ct);
    /// <summary>Locks the proposal's contract, then loads the proposal for update.</summary>
    Task<(RenewalContract Contract, RenewalProposal Proposal)?> LockProposalAsync(string code, CancellationToken ct);
    Task<RenewalProposal?> OpenProposalAsync(Guid contractId, CancellationToken ct);
    Task<ContractNonRenewal?> CurrentNonRenewalAsync(Guid contractId, CancellationToken ct);
    Task<IReadOnlyList<Attachment>> FilesAsync(Guid proposalId, CancellationToken ct);
    Task<IReadOnlyList<RenewalHistoryItem>> HistoryAsync(Guid proposalId, CancellationToken ct);
    Task<IReadOnlyList<EndNoticeItem>> NoticesAsync(Guid contractId, CancellationToken ct);
    Task<IReadOnlyList<NoticeRecipient>> EndNoticeRecipientsAsync(Guid contractId, CancellationToken ct);
    Task<Guid?> SalesManagerAsync(Guid? departmentId, CancellationToken ct);
    Task<RenewalAppendix?> AppendixAsync(string code, CancellationToken ct);
    Task<IReadOnlyList<PendingRenewalItem>> PendingAsync(Guid departmentId, CancellationToken ct);
    Task<string> NextCodeAsync(int year, CancellationToken ct);
    Task<string?> UserNameAsync(Guid userId, CancellationToken ct);

    /// <summary>Queues the end-of-contract notification to Operations and Accounting; saved with the next SaveAsync.</summary>
    Task<EndNoticeItem> AddEndNoticeAsync(RenewalContract contract, Guid? sentBy, CancellationToken ct);
    void Add(object entity);
    void Remove(object entity);
    void Notify(Guid recipient, Guid contractId, string content);
    void Audit(Guid? actor, string entityType, Guid entityId, string action, string? before, string? after, object? value, string? note = null);
    Task SaveAsync(CancellationToken ct);
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct);
}
