using System.Text.Json.Nodes;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Common.Interfaces;

public interface IAppendixRepository
{
    Task<AppendixDocument?> GetAsync(Actor actor, string code, bool forUpdate, CancellationToken ct);
    /// <summary>Display names keyed by "service:CODE" or "area:CODE".</summary>
    Task<IReadOnlyDictionary<string, string>> CatalogNamesAsync(IReadOnlyCollection<string> codes, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());
    Task<ContractRecord?> ParentAsync(Actor actor, string code, bool forUpdate, CancellationToken ct);
    Task<IReadOnlyList<AppendixDocument>> ListAsync(Actor actor, AppendixQuery query, CancellationToken ct);
    Task<int> CountAsync(Actor actor, AppendixQuery query, CancellationToken ct);
    Task<string> SaveAsync(Actor actor, ContractRecord parent, AppendixDocument? current, AppendixDraft draft, DateOnly resolvedEnd, CancellationToken ct);
    Task CancelAsync(Guid id, Actor actor, string reason, CancellationToken ct);
    Task<JsonObject> OptionsAsync(CancellationToken ct);
    Task CheckResubmissionAsync(Guid appendixId, AppendixDraft draft, CancellationToken ct) => throw new NotSupportedException();
    /// <summary>Added service/area pairs of the draft that no live price list drafted with the appendix prices; labels for display.</summary>
    Task<IReadOnlyList<string>> UnpricedAdditionsAsync(Guid appendixId, AppendixDraft draft, CancellationToken ct) => throw new NotSupportedException();
}
public sealed record AppendixDocument(ContractRecord Document, AppendixDetails Details, AppendixParent Parent, string CreatorName);
public sealed record AppendixParent(Guid Id, string Code, string Title, string CustomerName, string ContractType, string Status, DateOnly EffectiveFrom, DateOnly EffectiveTo, int Version);
