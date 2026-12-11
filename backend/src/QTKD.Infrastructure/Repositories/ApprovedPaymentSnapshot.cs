using System.Text.Json;
using System.Text.Json.Serialization;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Repositories;

// The submitted format is shared with the approval round. Older rows encode decimals as strings.
internal sealed class ApprovedPaymentSnapshot
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public Guid StatementId { get; init; }
    public Guid ContractId { get; init; }
    public string? BillingPeriod { get; init; }
    public Guid PriceListId { get; init; }
    public Guid VolumePeriodId { get; init; }
    public int? VolumeRevision { get; init; }
    public int? PriceVersion { get; init; }
    public string? CustomerNameSnapshot { get; init; }
    public string? TaxCodeSnapshot { get; init; }
    public string? AddressSnapshot { get; init; }
    public string? RepresentativeSnapshot { get; init; }
    public decimal? Subtotal { get; init; }
    public decimal? TaxAmount { get; init; }
    public decimal? TotalAmount { get; init; }
    public Line[]? Lines { get; init; }

    internal sealed record Line(Guid LineId, Guid PriceListLineId, Guid VolumeLineId, decimal? Quantity,
        decimal? UnitPrice, decimal? Amount, bool? IsMandatory);

    public static bool Matches(string snapshot, PaymentStatement p, IReadOnlyList<PaymentStatementLine> lines, int volumeRevision, int priceVersion)
    {
        ApprovedPaymentSnapshot? approved;
        try { approved = JsonSerializer.Deserialize<ApprovedPaymentSnapshot>(snapshot, Options); }
        catch (JsonException) { return false; }

        if (approved?.Lines is not { Length: > 0 } submitted || submitted.Length != lines.Count ||
            approved.StatementId != p.StatementId || approved.ContractId != p.ContractId ||
            approved.BillingPeriod != p.BillingPeriod || approved.PriceListId != p.PriceListId ||
            approved.VolumePeriodId != p.VolumePeriodId || approved.Subtotal != p.Subtotal ||
            approved.TaxAmount != p.TaxAmount || approved.TotalAmount != p.TotalAmount ||
            approved.CustomerNameSnapshot != p.CustomerNameSnapshot || approved.TaxCodeSnapshot != p.TaxCodeSnapshot ||
            approved.AddressSnapshot != p.AddressSnapshot || approved.RepresentativeSnapshot != p.RepresentativeSnapshot ||
            approved.VolumeRevision.HasValue && approved.VolumeRevision != volumeRevision ||
            approved.PriceVersion.HasValue && approved.PriceVersion != priceVersion)
            return false;

        var current = lines.Select(l => new Line(l.LineId, l.PriceListLineId, l.VolumeLineId, l.Quantity, l.UnitPrice, l.Amount, l.IsMandatory));
        return submitted.OrderBy(l => l.LineId).SequenceEqual(current.OrderBy(l => l.LineId));
    }
}
