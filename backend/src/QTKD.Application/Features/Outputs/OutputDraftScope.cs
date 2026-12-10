using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Outputs;

/// <summary>Drafts of the output entry and adjustment forms.</summary>
public sealed class OutputDraftScope(OutputService outputs) : IDraftScope
{
    public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.OutputNew, DraftKeys.OutputEdit, DraftKeys.OutputUnlock];

    public string Policy(string kind) => kind switch
    {
        DraftKeys.OutputNew => "outputs.create",
        DraftKeys.OutputUnlock => "outputs.lock",
        _ => "outputs.adjust",
    };

    public Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct)
    {
        if (key.Kind == DraftKeys.OutputNew) return outputs.DraftVersion(actor, null, ct);
        return Guid.TryParse(key.Code, out var id)
            ? key.Kind == DraftKeys.OutputUnlock ? outputs.UnlockDraftVersion(actor, id, ct) : outputs.DraftVersion(actor, id, ct)
            : throw new BusinessException("VALIDATION", 422);
    }
}
