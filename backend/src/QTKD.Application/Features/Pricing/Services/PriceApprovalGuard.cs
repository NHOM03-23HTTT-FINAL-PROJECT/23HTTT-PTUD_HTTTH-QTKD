using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Pricing;

/// <summary>Price lists must still satisfy the price rules when a reviewer approves them.</summary>
public sealed class PriceApprovalGuard(PriceApprovalService prices) : IApprovalGuard
{
    public async Task Check(ReviewDocument document, CancellationToken ct)
    {
        if (document.DocumentType != "price") return;
        try { await prices.CheckForApproval(document.Id, ct); }
        catch (BusinessException e) { throw new ReviewFailure(e.Status, e.Code); }
    }
}
