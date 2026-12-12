using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.change_request</summary>
public sealed class ChangeRequest
{
    public Guid RequestId { get; set; }
    public ChangeRequestType RequestType { get; set; }
    public DocumentRecordType RecordType { get; set; }
    public Guid? ContractId { get; set; }
    public Guid? StatementId { get; set; }
    public string Reason { get; set; } = "";
    public ChangeRequestStatus Status { get; set; }
    public Guid RequestedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public string? ApproverComment { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? Description { get; set; }
    public string? Source { get; set; }
    public PaymentStatus? StatementStatus { get; set; }
    public List<Guid> LineIds { get; set; } = [];
    public string? WithdrawnReason { get; set; }
    public DateTime? WithdrawnAt { get; set; }
}
