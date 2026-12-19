using QTKD.Application.Features.Contracts;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.ContractExits;

public sealed record ContractExitInput(string ContractCode, int Version, string Kind, string Title,
    string RequestingParty, DateOnly RequestedOn, DateOnly EffectiveOn, string Reason);
public sealed record ContractExitVersion(int Version);
public sealed record ContractExitAction(int Version, string Action, Guid? AssigneeId, string? Note,
    JsonElement? Result, string? SourceVersion, string? TargetStage, string[]? Items = null);
public sealed record ContractExitNegotiation(int Version, string Outcome, string Agreement, string? CustomerPosition, Guid[]? AttachmentIds);
public sealed record ContractExitCandidate(Guid Id, string Name);
public sealed record ContractExitParent(Guid Id, string Code, string Title, string CustomerName, Guid OwnerId,
    string Status, int Version, DateOnly StartDate, DateOnly EndDate, DateOnly? SignedOn, int? NoticeRequiredDays);
public sealed record ContractExitDocument(Guid Id, string Code, string Status, int Version, IReadOnlyList<ApprovalRoundRecord> Rounds);
public sealed record ContractExitBasis(string Version, bool CanConfirm, IReadOnlyList<string> Issues, object? Data);
public interface IContractExitBasis
{
    Task<ContractExitBasis> GetAsync(ContractExitCase request, string stage, CancellationToken ct);
}

/// <summary>Reference data shown beside a review; separate from the basis so it never invalidates a confirmation.</summary>
public interface IContractExitContext
{
    Task<object> GetAsync(ContractExitCase request, IReadOnlyCollection<string> stages, CancellationToken ct);
    Task<FileMetadata?> FileAsync(ContractExitCase request, Guid id, CancellationToken ct);
}

public interface IContractExitRepository
{
    Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct);
    Task<string> NextCode(string prefix, CancellationToken ct);
    Task<ContractExitParent> Parent(string code, bool locked, CancellationToken ct);
    Task<ContractExitParent> Parent(Guid id, bool locked, CancellationToken ct);
    async Task<IReadOnlyDictionary<Guid, (string Code, string Title, string CustomerName)>> ParentNames(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        var result = new Dictionary<Guid, (string, string, string)>();
        foreach (var id in ids) { var p = await Parent(id, false, ct); result[id] = (p.Code, p.Title, p.CustomerName); }
        return result;
    }
    Task<ContractExitCase> Find(string code, bool locked, CancellationToken ct);
    Task<ContractExitCase?> Open(Guid contractId, CancellationToken ct);
    Task<IReadOnlyList<ContractExitCase>> List(Actor actor, CancellationToken ct);
    Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string stage, CancellationToken ct);
    Task NotifyStage(ContractExitCase request, string stage, CancellationToken ct);
    Task<ContractExitDocument?> Document(Guid? id, CancellationToken ct);
    /// <summary>Creates or refreshes the exit document and starts a board-only approval round.</summary>
    Task SubmitDocument(ContractExitCase request, Actor actor, string title, string content, decimal value, CancellationToken ct);
    void Notify(ContractExitCase request, Guid recipient, string content);
    void Audit(ContractExitCase request, Actor actor, string action);
    void Add(ContractExitCase request);
    Task Save(CancellationToken ct);
}
