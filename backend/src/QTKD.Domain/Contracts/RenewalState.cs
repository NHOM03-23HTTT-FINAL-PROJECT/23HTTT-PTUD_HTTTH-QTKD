using QTKD.Domain.Entities;

namespace QTKD.Domain.Contracts;

/// <summary>Renewal status of an Active contract, shared by the expiring list, the area contract tab and the contract page.</summary>
public static class RenewalState
{
    public const string None = "none";
    public const string Proposing = "proposing";
    public const string Approved = "approved";
    public const string AppendixInProgress = "appendix-in-progress";
    public const string Renewed = "renewed";
    public const string NotRenewed = "not-renewed";

    /// <summary>Filter value "none" ("Chưa có phụ lục gia hạn") covers these.</summary>
    public static readonly string[] WithoutAppendix = [None, Proposing, Approved];

    public static string Of(bool pendingExtension, bool extended, bool notRenewed, string? openProposal) =>
        pendingExtension ? AppendixInProgress
        : extended ? Renewed
        : notRenewed ? NotRenewed
        : openProposal == RenewalProposalStatus.Approved ? Approved
        : openProposal is not null ? Proposing
        : None;
}
