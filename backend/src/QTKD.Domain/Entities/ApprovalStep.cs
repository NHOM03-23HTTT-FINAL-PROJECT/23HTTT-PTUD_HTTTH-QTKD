using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.approval_step</summary>
public sealed class ApprovalStep
{
    public Guid StepId { get; set; }
    public Guid RoundId { get; set; }
    public string StepName { get; set; } = "";
    public int StepOrder { get; set; }
    public Guid? AssigneeId { get; set; }
    public Guid? AssignedBy { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public ApprovalStepStatus StepStatus { get; set; }
    public ApprovalDecision? Decision { get; set; }
    public string? Comment { get; set; }
    public string? LegalConclusion { get; set; }
    public string? CompanySignatureCanvas { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
}
