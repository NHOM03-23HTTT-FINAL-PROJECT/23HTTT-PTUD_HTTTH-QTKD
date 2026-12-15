using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Workflows;

/// <summary>One Board-level stage in the shared value-based approval/sign-approval route.</summary>
public sealed record BoardApprovalStage(UserRole Role, bool RequiresSignature);

/// <summary>Shared value-based Board routing rule used across Payments (#798/#799) and Contracts/PriceLists (#815).</summary>
public static class BoardApprovalPolicy
{
    public const decimal Threshold = 2_000_000_000m;

    /// <summary>
    /// Value-based Board routing stages:
    /// - &lt; 2,000,000,000 VND: Deputy Director (BoardMember) reviews and signs directly (1 Board stage).
    /// - &gt;= 2,000,000,000 VND: Deputy Director (BoardMember) reviews first, then General Director (BoardChair) signs last (2 Board stages).
    /// </summary>
    public static IReadOnlyList<BoardApprovalStage> ResolveStages(decimal contractValue) =>
        contractValue < Threshold
            ? [new(UserRole.BoardMember, true)]
            : [new(UserRole.BoardMember, false), new(UserRole.BoardChair, true)];

    public static UserRole FinalSignerRole(decimal contractValue) =>
        ResolveStages(contractValue)[^1].Role;

    /// <summary>Workflow stage names of a contract-side review: sales, legal, then the Board stages by value.</summary>
    public static string[] ReviewStages(decimal contractValue) =>
        ["SalesManager", "LegalStaff", .. ResolveStages(contractValue).Select(s => s.Role.ToString())];

    public static string RoleLabel(UserRole role) => role switch
    {
        UserRole.BoardChair => "Tổng Giám đốc (TGD)",
        UserRole.BoardMember => "Phó Giám đốc (PGĐ)",
        _ => role.ToString(),
    };
}
