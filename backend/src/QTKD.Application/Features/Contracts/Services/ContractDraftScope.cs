using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

/// <summary>Drafts of the contract and appendix forms: kept by sales staff for documents they can see.</summary>
public sealed class ContractDraftScope(IContractRepository contracts, IAppendixRepository appendices) : IDraftScope
{
    public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.ContractNew, DraftKeys.ContractEdit, DraftKeys.AppendixNew, DraftKeys.AppendixEdit];

    public string Policy(string kind) => "contracts.create";

    public async Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct)
    {
        if (!actor.CanViewContracts || !actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403);
        switch (key.Kind)
        {
            case DraftKeys.ContractNew:
                return null;
            case DraftKeys.AppendixNew:
                _ = await appendices.ParentAsync(actor, key.Code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
                return null;
            case DraftKeys.ContractEdit:
                return (await contracts.FindLifecycleAsync(actor, key.Code, ct) ?? throw new BusinessException("NOT_FOUND", 404)).Version;
            default:
                return (await appendices.GetAsync(actor, key.Code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404)).Document.Version;
        }
    }
}
