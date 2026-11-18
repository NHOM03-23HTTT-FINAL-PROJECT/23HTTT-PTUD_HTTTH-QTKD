using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.customer</summary>
public sealed class Customer
{
    public string CustomerCode { get; set; } = "";
    public Guid CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string TaxCode { get; set; } = "";
    public string Address { get; set; } = "";
    public string LegalRepresentative { get; set; } = "";
    public string? ContactName { get; set; }
    public string? ContactTitle { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? CustomerGroup { get; set; }
    public string? InterestedServices { get; set; }
    public string[] ServiceGroups { get; set; } = [];
    public DateTime? CreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime? ProfileUpdatedAt { get; set; }
    public ActiveStatus Status { get; set; }
    public Guid AccountManagerId { get; set; }
    public int Version { get; set; }
    public DateTime? CustomerUpdatedAt { get; set; }
    public int FlowRevision { get; set; }
}
