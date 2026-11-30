using QTKD.Application.Features.Drafts;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Prices;

/// <summary>Drafts of the new and edit price list forms and of the new-version dialog.</summary>
public sealed class PriceDraftScope(PriceVersionService versions, PriceListService priceLists) : IDraftScope
{
    public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.PriceListNew, DraftKeys.PriceListEdit, DraftKeys.PriceRevision];

    public string Policy(string kind) => kind == DraftKeys.PriceRevision ? "prices.manage" : "contracts.create";

    public async Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct)
    {
        if (key.Kind == DraftKeys.PriceRevision) return await versions.RevisionDraftVersion(actor.Id, session, key.Code, ct);
        if (key.Kind == DraftKeys.PriceListEdit) return await priceLists.EditDraftVersion(actor, key.Code, ct);
        if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403);
        return null;
    }
}
