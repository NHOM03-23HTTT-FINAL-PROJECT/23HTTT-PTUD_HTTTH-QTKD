using System.Text.Json;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;

namespace QTKD.Application.Features.Payments;

public sealed record PaymentFilter(string? Customer, string? Contract, string? Period, PaymentStatus? Status,
    string? Search, int Page = 1, int PageSize = 25, PaymentStatus[]? Statuses = null);
public sealed record PaymentLookupPage<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
public sealed record PaymentHeader(Guid Id, string CustomerCode, string CustomerName, string ContractCode, string BillingPeriod,
    decimal Total, PaymentStatus Status, bool HasPendingRequest, DateTime UpdatedAt, PaymentProgress? Progress, string Code, Guid? CreatedById = null);
public sealed record PaymentProgress(Guid RoundId, Guid StepId, string Step, Guid? AssigneeId, string? Assignee,
    string? AssigningDepartment, DateTime WaitingSince);
public sealed record PaymentLine(Guid Id, string Service, string? Area, string Unit, decimal Quantity, decimal? UnitPrice,
    decimal Amount, decimal? TaxRate);
public sealed record PaymentEvent(DateTime At, string Action, string? Actor, string? Before, string? After, string? Note);
public sealed record PaymentRound(Guid Id, int Number, int DocumentVersion, string Result, string? SubmittedBy,
    DateTime SubmittedAt, DateTime? EndedAt, string? EndReason, IReadOnlyList<PaymentStep> Steps);
public sealed record PaymentRoundDetail(PaymentRound Round, string? SubmittedSnapshot);
public sealed record PaymentStep(Guid Id, string Name, int Order, string Status, Guid? AssigneeId, string? Assignee,
    string? AssignedBy, DateTime? AssignedAt, DateTime? AcceptedAt, string? Decision, string? DecidedBy, DateTime? DecidedAt, string? Comment);
public sealed record PaymentSession(Guid Id, string Status, string CompanySigner, Guid CompanySignerId, DateTime SentAt, DateTime? CompanySignedAt,
    DateTime? CustomerSignedAt, DateTime? ResultAt, string? Reason, Guid? SignedFileId, DateTime? ExpiresAt, string? InvitationStatus);
public sealed record PaymentRequest(Guid Id, string Type, string Status, string? Reason, string RequestedBy, DateTime RequestedAt,
    string? DecidedBy, DateTime? DecidedAt, string? ApproverComment);
public sealed record RelatedPayment(Guid Id, string Code, string Status);
public sealed record PaymentFile(Guid Id, string Name);
public sealed record PaymentLookupDetail(PaymentHeader Header, string? TaxCode, string? Address, string? Representative, decimal Subtotal,
    decimal TaxAmount, string PriceList, int PriceVersion, Guid VolumePeriodId, int VolumeRevision, object? Reconciliation,
    IReadOnlyList<PaymentLine> Lines, IReadOnlyList<PaymentRound> Rounds, IReadOnlyList<PaymentSession> Signing,
    IReadOnlyList<PaymentRequest> Requests, IReadOnlyList<PaymentEvent> History, IReadOnlyList<RelatedPayment> Related,
    IReadOnlyList<PaymentFile> Files, bool CanAssign);
public sealed record Assignee(Guid Id, string Name, string Role);
public sealed record AssignPayment(Guid RoundId, Guid StepId, Guid? AssigneeId, bool TakeOwnership = false);
public sealed record PaymentAssignment(Guid PaymentId, Guid RoundId, Guid StepId, string Step, Guid AssigneeId, string Assignee, DateTime? AssignedAt);
public sealed record PaymentAssignmentOptions(PaymentHeader Payment, IReadOnlyList<PaymentStep> PreviousSteps, IReadOnlyList<Assignee> Candidates);
public sealed record StartPaymentSigning(string? CustomerName, string? CustomerEmail, string? CustomerTitle = null);
public sealed record PaymentSigningOptions(Guid StatementId, string Code, string Status, Guid CompanySignerId,
    string CompanySigner, string? CustomerName, string? CustomerEmail, DateTime? CompanySignedAt = null);
public sealed record PaymentSigningStatus(Guid Id, string Status, DateTime? CompanySignedAt, DateTime? CustomerSignedAt,
    DateTime? ResultAt, Guid? SignedFileId);
public sealed record PaymentSigningCallback(string? Token, string? Result, string? Reason, string? Canvas = null);
public sealed record PaymentSigner(Guid Id, string Name, string Email);
public sealed record PaymentCompanyRepresentative(PaymentSigner Signer, UserRole Role);
public sealed record PaymentBoardSignature(PaymentSigner Signer, DateTime SignedAt, string Canvas);
public sealed record PaymentSigningDocument(Guid RoundId, int Version, Guid PaymentId, string Code, string Contract,
    string Period, string Customer, string TaxCode, string Address, string Representative, Guid PriceListId, int PriceVersion, Guid VolumePeriodId, int VolumeRevision,
    decimal Subtotal, decimal Tax, decimal Total, IReadOnlyList<PaymentLine> Lines);
public sealed record PaymentSigningPreview(PaymentSigningDocument Document, string CompanySigner, string CustomerSigner,
    DateTime? CompanySignedAt, DateTime ExpiresAt, string? PriceListCode = null, UserRole? CompanySignerRole = null,
    string? CompanySignatureCanvas = null, string? CustomerSignerTitle = null)
{
    public IEnumerable<decimal?> LineTaxes => Document.Lines.Select(line =>
        line.TaxRate is decimal rate ? (decimal?)PaymentService.LineTax(line.Amount, rate) : null);
}
public sealed record PaymentSigningSource(PaymentSigningDocument Document, string? CustomerEmail, bool SourcesCurrent, bool HasPendingRequest,
    string? ApprovedSnapshot = null, string? PriceListCode = null)
{
    public int WorkflowVersion { get; init; } = 1;
    public PaymentCompanyRepresentative? FinalRepresentative { get; init; }
    public UserRole? FinalBoardRole { get; init; }
    public PaymentBoardSignature? BoardSignature { get; init; }
    public UserRole? CompanySignerRole => WorkflowVersion < PaymentApprovalRoute.DirectBoardRoutingMinVersion
        ? UserRole.BoardChair : FinalBoardRole ?? FinalRepresentative?.Role;
}
public sealed record PaymentSigningRun(SigningSession Session, SigningEvidence Evidence, MailOutbox? Invitation);

public sealed record PaymentRouteStageMetadata(
    int Order,
    string Type,
    string Department,
    UserRole? Role,
    bool RequiresSignature);

public static class PaymentApprovalRoute
{
    public const string AccountingReviewStepName = "Duyệt kế toán";
    public const string DeputyReviewStepName = "Duyệt Phó Giám đốc";
    public const string DeputySignStepName = "Ký duyệt (Phó Giám đốc)";
    public const string ChairSignStepName = "Ký duyệt (Tổng Giám đốc)";
    /// <summary>Legacy v2 Board step name kept for backward compatibility with in-flight v2 rounds.</summary>
    public const string BoardSignApprovalStepName = "Ký duyệt";

    public const string AccountingReviewType = "AccountingReview";
    public const string BoardReviewType = "BoardReview";
    public const string BoardSignApprovalType = "BoardSignApproval";

    public const string RouteKeyDeputySign = "DEPUTY_SIGN";
    public const string RouteKeyAccountingDeputySign = "ACCOUNTING_DEPUTY_SIGN";
    public const string RouteKeyDeputyChairSign = "DEPUTY_CHAIR_SIGN";
    public const string RouteKeyAccountingDeputyChairSign = "ACCOUNTING_DEPUTY_CHAIR_SIGN";

    public static readonly IReadOnlySet<string> ValidRouteKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        RouteKeyDeputySign,
        RouteKeyAccountingDeputySign,
        RouteKeyDeputyChairSign,
        RouteKeyAccountingDeputyChairSign,
    };

    /// <summary>Minimum workflow version using direct Board routing (both v2 and v3 bypass Board assignment).</summary>
    public const int DirectBoardRoutingMinVersion = 2;
    public const int CurrentWorkflowVersion = 3;

    public static bool HasAccountingReviewStep(UserRole createdByRole) =>
        createdByRole != UserRole.AccountingManager;

    public static string BoardStepName(UserRole role, bool requiresSignature) => (role, requiresSignature) switch
    {
        (UserRole.BoardMember, false) => DeputyReviewStepName,
        (UserRole.BoardMember, true) => DeputySignStepName,
        (UserRole.BoardChair, true) => ChairSignStepName,
        (UserRole.BoardChair, false) => "Duyệt Tổng Giám đốc",
        _ => BoardSignApprovalStepName,
    };

    public static string RouteKeyFor(UserRole createdByRole, decimal contractValue)
    {
        var hasAccounting = HasAccountingReviewStep(createdByRole);
        var hasChairStage = contractValue >= BoardApprovalPolicy.Threshold;
        return (hasAccounting, hasChairStage) switch
        {
            (false, false) => RouteKeyDeputySign,
            (true, false) => RouteKeyAccountingDeputySign,
            (false, true) => RouteKeyDeputyChairSign,
            (true, true) => RouteKeyAccountingDeputyChairSign,
        };
    }

    public static int WorkflowVersion(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot)) return 1;
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return WorkflowVersion(document.RootElement);
        }
        catch (JsonException) { return 1; }
    }

    public static int WorkflowVersion(JsonElement? snapshot)
    {
        if (snapshot is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("workflow", out var workflow) && workflow.ValueKind == JsonValueKind.Object &&
            workflow.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number &&
            version.TryGetInt32(out var parsed) && parsed >= 1)
        {
            return parsed;
        }
        return 1;
    }

    public static UserRole? TargetBoardRole(string? snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot)) return null;
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return TargetBoardRole(document.RootElement);
        }
        catch (JsonException) { return null; }
    }

    public static UserRole? TargetBoardRole(JsonElement? snapshot)
    {
        if (snapshot is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("workflow", out var workflow) && workflow.ValueKind == JsonValueKind.Object &&
            workflow.TryGetProperty("targetBoardRole", out var role) && role.ValueKind == JsonValueKind.String &&
            Enum.TryParse<UserRole>(role.GetString(), ignoreCase: true, out var parsed) &&
            parsed is UserRole.BoardMember or UserRole.BoardChair)
        {
            return parsed;
        }
        return null;
    }

    public static PaymentRouteStageMetadata? ResolveStage(string? snapshot, int order, string? stepName)
    {
        if (string.IsNullOrWhiteSpace(snapshot))
            return ResolveLegacyStage(1, null, order, stepName);
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return ResolveStage(document.RootElement, order, stepName);
        }
        catch (JsonException) { return null; }
    }

    public static PaymentRouteStageMetadata? ResolveStage(JsonElement? snapshot, int order, string? stepName)
    {
        var version = WorkflowVersion(snapshot);
        if (version >= CurrentWorkflowVersion)
        {
            if (snapshot is not { ValueKind: JsonValueKind.Object } root
                || !root.TryGetProperty("workflow", out var workflow) || workflow.ValueKind != JsonValueKind.Object
                || !workflow.TryGetProperty("stages", out var stages) || stages.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var item in stages.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                if (!item.TryGetProperty("order", out var ordProp) || ordProp.ValueKind != JsonValueKind.Number
                    || !ordProp.TryGetInt32(out var ord) || ord != order)
                {
                    continue;
                }

                var type = item.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String
                    ? typeProp.GetString() ?? ""
                    : "";
                var dept = item.TryGetProperty("department", out var deptProp) && deptProp.ValueKind == JsonValueKind.String
                    ? deptProp.GetString()
                    : null;
                var requiresSignature = item.TryGetProperty("requiresSignature", out var sigProp)
                    && sigProp.ValueKind is JsonValueKind.True or JsonValueKind.False
                    && sigProp.GetBoolean();

                UserRole? parsedRole = null;
                if (item.TryGetProperty("role", out var roleProp) && roleProp.ValueKind == JsonValueKind.String
                    && Enum.TryParse<UserRole>(roleProp.GetString(), ignoreCase: true, out var r)
                    && r is UserRole.BoardMember or UserRole.BoardChair)
                {
                    parsedRole = r;
                }

                if (string.IsNullOrWhiteSpace(dept))
                    dept = type == AccountingReviewType ? "KTOAN" : "BGD";

                if (dept == "BGD" && parsedRole is null)
                    return null;

                return new PaymentRouteStageMetadata(order, type, dept, parsedRole, requiresSignature);
            }

            return null;
        }

        return ResolveLegacyStage(version, snapshot, order, stepName);
    }

    private static PaymentRouteStageMetadata? ResolveLegacyStage(int version, JsonElement? snapshot, int order, string? stepName)
    {
        var dept = LegacyDepartment(snapshot, order, stepName);
        if (dept is null) return null;
        if (dept == "KTOAN")
            return new PaymentRouteStageMetadata(order, AccountingReviewType, "KTOAN", null, false);

        if (version >= DirectBoardRoutingMinVersion)
        {
            var targetRole = TargetBoardRole(snapshot);
            if (targetRole is null) return null;
            return new PaymentRouteStageMetadata(order, BoardSignApprovalType, "BGD", targetRole, true);
        }

        return new PaymentRouteStageMetadata(order, BoardSignApprovalType, "BGD", null, false);
    }

    public static bool IsAllowedRole(string? snapshot, int order, string? stepName, string actorRole)
    {
        var version = WorkflowVersion(snapshot);
        var stage = ResolveStage(snapshot, order, stepName);
        return IsAllowedRole(stage, version, actorRole);
    }

    public static bool IsAllowedRole(PaymentRouteStageMetadata? stage, int workflowVersion, string actorRole)
    {
        if (stage is null) return false;
        return stage.Department switch
        {
            "KTOAN" => actorRole is nameof(UserRole.Accountant) or nameof(UserRole.AccountingManager),
            "BGD" when workflowVersion >= DirectBoardRoutingMinVersion =>
                stage.Role is { } target
                && string.Equals(actorRole, target.ToString(), StringComparison.Ordinal),
            "BGD" => actorRole is nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair),
            _ => false,
        };
    }

    public static bool IsAllowedRole(string? department, string actorRole, int workflowVersion = 1, UserRole? snapshotTargetBoardRole = null) =>
        department switch
        {
            "KTOAN" => actorRole is nameof(UserRole.Accountant) or nameof(UserRole.AccountingManager),
            "BGD" when workflowVersion >= DirectBoardRoutingMinVersion =>
                snapshotTargetBoardRole is { } target
                && string.Equals(actorRole, target.ToString(), StringComparison.Ordinal),
            "BGD" => actorRole is nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair),
            _ => false,
        };

    public static bool AllowsManualAssignment(string? department, int workflowVersion) =>
        department == "KTOAN" || department == "BGD" && workflowVersion < DirectBoardRoutingMinVersion;

    public static bool RequiresSignature(string? snapshot, int order, string? stepName) =>
        ResolveStage(snapshot, order, stepName)?.RequiresSignature ?? false;

    public static bool RequiresSignature(JsonElement? snapshot, int order, string? stepName) =>
        ResolveStage(snapshot, order, stepName)?.RequiresSignature ?? false;

    public static string? Department(string snapshot, int order, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(snapshot);
            return Department(document.RootElement, order, name);
        }
        catch (JsonException) { return null; }
    }

    public static string? Department(JsonElement? snapshot, int order, string name)
    {
        var stage = ResolveStage(snapshot, order, name);
        if (stage is not null) return stage.Department;
        // If snapshot explicitly specifies v3 stages array with out-of-range order, return null (preserve strict behavior)
        if (snapshot is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("workflow", out var workflow) && workflow.ValueKind == JsonValueKind.Object &&
            workflow.TryGetProperty("stages", out var stages) && stages.ValueKind == JsonValueKind.Array)
        {
            return null;
        }
        return StageDepartment(name);
    }

    private static string? LegacyDepartment(JsonElement? snapshot, int order, string? name)
    {
        if (snapshot is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("workflow", out var workflow) && workflow.ValueKind == JsonValueKind.Object &&
            workflow.TryGetProperty("stages", out var stages))
        {
            if (stages.ValueKind != JsonValueKind.Array || order < 1 || order > stages.GetArrayLength())
                return null;

            var stage = stages[order - 1];
            return stage.ValueKind == JsonValueKind.String ? StageDepartment(stage.GetString()) : null;
        }

        return StageDepartment(name);
    }

    private static string? StageDepartment(string? name) => name?.Trim().ToUpperInvariant() switch
    {
        "ACCOUNTANT" or "DUYỆT KẾ TOÁN" or "KẾ TOÁN" or "ACCOUNTING" or "ACCOUNTING REVIEW" => "KTOAN",
        "BOARDMEMBER" or "BOARDCHAIR" or "PHÊ DUYỆT" or "KÝ DUYỆT" or "KÝ DUYỆT BAN GIÁM ĐỐC" or "BOARD SIGN-APPROVAL"
            or "DUYỆT PHÓ GIÁM ĐỐC" or "KÝ DUYỆT (PHÓ GIÁM ĐỐC)" or "KÝ DUYỆT (TỔNG GIÁM ĐỐC)" or "DUYỆT TỔNG GIÁM ĐỐC"
            or "BAN GIÁM ĐỐC" or "PHÊ DUYỆT BAN GIÁM ĐỐC" or "BOARD" or "BOARD APPROVAL" => "BGD",
        _ => null
    };

    public static ApprovalStep? Current(IReadOnlyList<ApprovalStep> steps) => steps
        .FirstOrDefault(s => s.StepStatus != ApprovalStepStatus.Completed || s.Decision != ApprovalDecision.Approve);
}
