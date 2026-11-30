using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Areas;

/// <summary>Drafts of the area create and edit forms.</summary>
public sealed class AreaDraftScope(AreasService areas) : IDraftScope
{
    public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.AreaNew, DraftKeys.AreaEdit];

    public string Policy(string kind) => kind == DraftKeys.AreaNew ? "areas.create" : "areas.update";

    public async Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct) =>
        key.Kind == DraftKeys.AreaNew ? null : await areas.EditDraftVersionAsync(actor, key.Code, ct);
}
