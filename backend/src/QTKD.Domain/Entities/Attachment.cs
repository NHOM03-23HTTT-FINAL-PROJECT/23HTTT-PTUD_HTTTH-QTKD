using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.attachment</summary>
public sealed class Attachment
{
    public long FileSize { get; set; }
    public string ContentType { get; set; } = "";
    public Guid AttachmentId { get; set; }
    public DocumentRecordType RecordType { get; set; }
    public Guid? ContractId { get; set; }
    public Guid? StatementId { get; set; }
    public Guid? VolumeLineId { get; set; }
    public Guid? RenewalProposalId { get; set; }
    public Guid? ChangeRequestId { get; set; }
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public Guid UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; }
}
