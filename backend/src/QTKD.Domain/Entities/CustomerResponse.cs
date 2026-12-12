using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.customer_response: append-only customer answer, to one price list version or to the figures of one payment statement.</summary>
public sealed class CustomerResponse
{
    public Guid CustomerResponseId { get; set; }
    public Guid? PriceListId { get; set; }
    public Guid? StatementId { get; set; }
    public Guid? MailOutboxId { get; set; }
    public int? Version { get; set; }
    public CustomerResult Result { get; set; }
    public string DocumentName { get; set; } = "";
    public string DocumentPath { get; set; } = "";
    public string DocumentContentType { get; set; } = "";
    public long DocumentSize { get; set; }
    public string Snapshot { get; set; } = "{}";
    public Guid RecordedBy { get; set; }
    public DateTime RecordedAt { get; set; }
}
