using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.payment_statement_line</summary>
public sealed class PaymentStatementLine
{
    public Guid LineId { get; set; }
    public Guid StatementId { get; set; }
    public Guid PriceListLineId { get; set; }
    public Guid VolumeLineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public bool IsMandatory { get; set; }
}
