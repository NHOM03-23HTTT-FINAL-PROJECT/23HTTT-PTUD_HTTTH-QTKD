using System.Text.Json;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Signatures;

namespace QTKD.Application.Features.Payments;

public sealed record PaymentFilter(string? Customer, string? Contract, string? Period, PaymentStatus? Status,
    string? Search, int Page = 1, int PageSize = 25);
public sealed record PaymentLookupPage<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
public sealed record PaymentHeader(Guid Id, string CustomerCode, string CustomerName, string ContractCode, string BillingPeriod,
    decimal Total, PaymentStatus Status, bool HasPendingRequest, DateTime UpdatedAt, PaymentProgress? Progress, string Code);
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
public sealed record StartPaymentSigning(string? CustomerName, string? CustomerEmail);
public sealed record PaymentSigningOptions(Guid StatementId, string Code, string Status, Guid CompanySignerId,
    string CompanySigner, string? CustomerName, string? CustomerEmail);
public sealed record PaymentSigningStatus(Guid Id, string Status, DateTime? CompanySignedAt, DateTime? CustomerSignedAt,
    DateTime? ResultAt, Guid? SignedFileId);
public sealed record PaymentSigningCallback(string? Token, string? Result, string? Reason);
public sealed record PaymentSigner(Guid Id, string Name, string Email);
public sealed record PaymentSigningDocument(Guid RoundId, int Version, Guid PaymentId, string Code, string Contract,
    string Period, string Customer, string TaxCode, string Address, string Representative, Guid PriceListId, int PriceVersion, Guid VolumePeriodId, int VolumeRevision,
    decimal Subtotal, decimal Tax, decimal Total, IReadOnlyList<PaymentLine> Lines);
public sealed record PaymentSigningPreview(PaymentSigningDocument Document, string CompanySigner, string CustomerSigner,
    DateTime? CompanySignedAt, DateTime ExpiresAt, string? PriceListCode = null)
{
    public IEnumerable<decimal?> LineTaxes => Document.Lines.Select(line =>
        line.TaxRate is decimal rate ? (decimal?)PaymentService.LineTax(line.Amount, rate) : null);
}
public sealed record PaymentSigningSource(PaymentSigningDocument Document, string? CustomerEmail, bool SourcesCurrent, bool HasPendingRequest,
    string? ApprovedSnapshot = null, string? PriceListCode = null);
public sealed record PaymentSigningRun(SigningSession Session, SigningEvidence Evidence, MailOutbox? Invitation);

public static class PaymentApprovalRoute
{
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
        if (snapshot is { ValueKind: JsonValueKind.Object } root &&
            root.TryGetProperty("workflow", out var workflow) && workflow.ValueKind == JsonValueKind.Object &&
            workflow.TryGetProperty("stages", out var stages))
        {
            if (stages.ValueKind != JsonValueKind.Array || order < 1 || order > stages.GetArrayLength())
                return null;

            var stage = stages[order - 1];
            return stage.ValueKind == JsonValueKind.String ? StageDepartment(stage.GetString()) : null;
        }

        // Legacy rounds may only have the step names copied at submission.
        return StageDepartment(name);
    }

    private static string? StageDepartment(string? name) => name?.Trim().ToUpperInvariant() switch
    {
        "ACCOUNTANT" or "DUYỆT KẾ TOÁN" or "KẾ TOÁN" or "ACCOUNTING" or "ACCOUNTING REVIEW" => "KTOAN",
        "BOARDMEMBER" or "BOARDCHAIR" or "PHÊ DUYỆT" or "BAN GIÁM ĐỐC" or "PHÊ DUYỆT BAN GIÁM ĐỐC" or "BOARD" or "BOARD APPROVAL" => "BGD",
        _ => null
    };

    public static ApprovalStep? Current(IReadOnlyList<ApprovalStep> steps) => steps
        .FirstOrDefault(s => s.StepStatus != ApprovalStepStatus.Completed || s.Decision != ApprovalDecision.Approve);
}
