using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>
/// qtkd.mail_outbox: one outgoing message or send log for any record (contract signing, price list sends).
/// Non-email channels are written directly as Sent logs. Replaces qtkd.signing_mail.
/// </summary>
public sealed class MailOutbox
{
    public Guid Id { get; set; }
    public DocumentRecordType RecordType { get; set; }
    public Guid? ContractId { get; set; }
    public Guid? PaymentStatementId { get; set; }
    public Guid? PriceListId { get; set; }
    public Guid? SigningSessionId { get; set; }
    public string Purpose { get; set; } = "SigningInvitation";
    public string Channel { get; set; } = "Email";
    public string Party { get; set; } = "customer";
    public string Recipient { get; set; } = "";
    public string? Subject { get; set; }
    // Needed to deliver after a process restart. Never return or log a bearer URL contained in it.
    public string Body { get; set; } = "";
    public string? Payload { get; set; }
    public Guid? SourceId { get; set; }
    public int? ContentVersion { get; set; }
    public string State { get; set; } = "Pending";
    public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public DateTime? SentAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
}
