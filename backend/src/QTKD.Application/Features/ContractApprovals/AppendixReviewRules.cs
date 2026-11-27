using QTKD.Domain.Enums;

namespace QTKD.Application.Features.ContractApprovals;

public static class AppendixReviewRules
{
    public static readonly IReadOnlyList<ContractStatus> RelatedStatuses =
    [
        ContractStatus.Submitted, ContractStatus.UnderReview, ContractStatus.RevisionRequested,
        ContractStatus.Approved, ContractStatus.Signed, ContractStatus.Active
    ];

    /// <summary>Inclusive ranges; a null end is open-ended.</summary>
    public static bool Overlaps(DateOnly fromA, DateOnly? untilA, DateOnly fromB, DateOnly? untilB) =>
        fromA <= (untilB ?? DateOnly.MaxValue) && fromB <= (untilA ?? DateOnly.MaxValue);
}
