using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.approval_round</summary>
public sealed class ApprovalRound
{
    public Guid RoundId { get; set; }
    public DocumentRecordType RecordType { get; set; }
    public Guid? ContractId { get; set; }
    public Guid? StatementId { get; set; }
    public Guid? PriceListId { get; set; }
    public int RecordVersion { get; set; }
    public int RoundNo { get; set; }
    public Guid SubmittedBy { get; set; }
    public DateTime SubmittedAt { get; set; }
    public ApprovalResult Result { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndReason { get; set; }
    public string RecordSnapshot { get; set; } = "";
}
