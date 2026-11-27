using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

public interface IPriceApprovalRepository
{
    Task<T> LockedAsync<T>(Actor actor, string code, Func<PriceApprovalData, Task<T>> action, CancellationToken ct);
    Task<PriceApprovalData?> ReadAsync(Actor actor, string code, CancellationToken ct);
    Task<IReadOnlyList<PriceApprover>> CandidatesAsync(CancellationToken ct);
    Task<IReadOnlyList<PriceApprover>> AssignmentManagersAsync(CancellationToken ct);
    Task<bool> CanSubmitAsync(Actor actor, CancellationToken ct);
    Task<Guid?> SalesManagerAsync(Guid? department, Guid owner, CancellationToken ct);
    Task<bool> CanAssignAsync(Actor actor, CancellationToken ct);
    Task<bool> CanApproveAsync(Actor actor, CancellationToken ct);
    Task<IReadOnlyList<PriceApprovalConflict>> ConflictingAsync(PriceApprovalData data, CancellationToken ct);
    Task<bool> HasBilledFromAsync(Guid priceListId, DateOnly from, CancellationToken ct);
    Task<object?> BasisAsync(PriceApprovalData data, CancellationToken ct);
    Task<Attachment?> BasisFileAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IEnumerable<Guid> ids, CancellationToken ct);
    void AddRound(ApprovalRound round, IEnumerable<ApprovalStep> steps);
    void Notify(Guid recipient, Guid list, string content);
    void Audit(Actor actor, PriceList list, string action, string before, object details, string? note);
    Task<IReadOnlyList<PriceTask>> TasksAsync(Actor actor, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Việc cần làm trên dashboard. Kind: ReadyToSubmit, NeedsRevision, Rejected, SendOfficial, ReviewStep, Approve, Assign, AccountingNotice.</summary>
public sealed record PriceTask(string Code, string Customer, string Kind, string Status, DateTime Since, DateOnly EffectiveFrom, DateOnly EffectiveTo, string? Detail);
public sealed record PriceApprover(Guid Id, string Name);
public sealed record PriceApprovalConflict(string PriceListCode, string Status, string Service, string? Area, DateOnly From, DateOnly To);
public sealed record PriceApprovalData(PriceList List, Contract Contract, Customer Customer,
    IReadOnlyList<PriceListLine> Lines, List<ApprovalRound> Rounds, List<ApprovalStep> Steps);
