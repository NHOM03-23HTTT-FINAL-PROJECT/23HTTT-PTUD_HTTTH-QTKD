using QTKD.Application.Features.Identity;
using QTKD.Application.Features.Signatures;

namespace QTKD.Application.Features.ContractApprovals;

/// <summary>Records the Board's last-step approval through the shared engine when the company signature is placed.</summary>
public sealed class BoardSignApproval(IContractApprovalEngine engine, IIdentityService identity) : IBoardSignApproval
{
    public async Task Approve(Guid documentId, Guid roundId, Guid stepId, int version, Guid signerId, string key, CancellationToken ct)
    {
        var actor = await ContractApprovalService.ResolveActor(identity, signerId, "board", ct);
        await engine.Execute(new(documentId, actor, new(roundId, stepId, version, "board"), "approve", "Ký duyệt", key), ct);
    }
}
