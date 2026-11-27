using QTKD.Application.Features.Contracts;

namespace QTKD.Application.Common.Interfaces;

public interface IAppendixEffectivity
{
    Task<DateOnly> ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct);
    Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct);
    Task<DateOnly> ResolveAppendixEndAsync(Guid parentId, string status, DateOnly from, DateOnly? until, CancellationToken ct);
    Task RequireLiveParentAsync(Guid parentId, CancellationToken ct);
    Task ValidateRemovalAsync(Guid appendixId, CancellationToken ct);
    Task RequireLiveDocumentAsync(Guid documentId, CancellationToken ct);
    Task ValidateSigningAsync(Guid documentId, CancellationToken ct);
}
