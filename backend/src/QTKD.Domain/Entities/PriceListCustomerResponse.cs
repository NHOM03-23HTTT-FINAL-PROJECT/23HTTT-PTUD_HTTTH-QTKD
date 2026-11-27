using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.price_list_customer_response: append-only customer confirmation of one content version (SYS-PRC-02).</summary>
public sealed class PriceListCustomerResponse
{
    public Guid PriceListCustomerResponseId { get; set; }
    public Guid PriceListId { get; set; }
    public Guid? MailOutboxId { get; set; }
    public int Version { get; set; }
    public CustomerResult Result { get; set; }
    public string DocumentName { get; set; } = "";
    public string DocumentPath { get; set; } = "";
    public string DocumentContentType { get; set; } = "";
    public long DocumentSize { get; set; }
    public string Snapshot { get; set; } = "{}";
    public Guid RecordedBy { get; set; }
    public DateTime RecordedAt { get; set; }
}
