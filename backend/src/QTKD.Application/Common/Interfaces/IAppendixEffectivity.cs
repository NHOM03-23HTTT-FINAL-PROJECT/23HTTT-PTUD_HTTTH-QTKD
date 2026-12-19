using QTKD.Application.Features.Contracts;

namespace QTKD.Application.Common.Interfaces;

public interface IAppendixEffectivity
{
    Task<DateOnly> ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct);
    Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct);

    /// <summary>EffectiveEndAsync for many contracts and dates with a fixed number of queries.</summary>
    Task<IReadOnlyDictionary<(Guid ParentId, DateOnly At), DateOnly>> EffectiveEndsAsync(
        IReadOnlyCollection<(Guid ParentId, DateOnly At)> keys, CancellationToken ct);

    Task<DateOnly> ResolveAppendixEndAsync(Guid parentId, string status, DateOnly from, DateOnly? until, CancellationToken ct);

    /// <summary>ResolveAppendixEndAsync for many appendices with a fixed number of queries; results keep the input order.</summary>
    Task<IReadOnlyList<DateOnly>> ResolveAppendixEndsAsync(
        IReadOnlyList<(Guid ParentId, string Status, DateOnly From, DateOnly? Until)> items, CancellationToken ct);
    Task RequireLiveParentAsync(Guid parentId, CancellationToken ct);
    Task ValidateRemovalAsync(Guid appendixId, CancellationToken ct);
    Task RequireLiveDocumentAsync(Guid documentId, CancellationToken ct);
    Task ValidateSigningAsync(Guid documentId, CancellationToken ct);
}
