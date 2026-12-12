using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.payment_statement</summary>
public sealed class PaymentStatement
{
    public Guid StatementId { get; set; }
    public string Code { get; set; } = "";
    public Guid ContractId { get; set; }
    public string BillingPeriod { get; set; } = "";
    public Guid PriceListId { get; set; }
    public Guid VolumePeriodId { get; set; }
    public Guid? VolumePeriodVersionId { get; set; }
    public int VolumeRevision { get; set; }
    public string CustomerNameSnapshot { get; set; } = "";
    public string TaxCodeSnapshot { get; set; } = "";
    public string AddressSnapshot { get; set; } = "";
    public string RepresentativeSnapshot { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentStatus Status { get; set; }
    public Guid? OriginalStatementId { get; set; }
    public Guid CreatedBy { get; set; }
    public UserRole CreatedByRole { get; init; } = UserRole.Accountant;
    public DateTime CreatedAt { get; set; }
    public int Version { get; set; } = 1;
    public string? SubmissionNote { get; set; }
    public DateTime? IssuedAt { get; set; }
    public Guid? IssuedBy { get; set; }
    public Guid? IssuedFileId { get; set; }
    public string? IssuedFileSha256 { get; set; }
    public bool IsLocked { get; set; }
}
