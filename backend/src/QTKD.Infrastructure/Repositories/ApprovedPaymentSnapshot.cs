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
    public PriceListSource? PriceList { get; init; }
    public VolumeSource? Volume { get; init; }
    public CustomerSource? Customer { get; init; }

    internal sealed record PriceListSource(Guid PriceListId, int? VersionNo);
    internal sealed record VolumeSource(Guid VolumePeriodId, Guid? VolumePeriodVersionId, int? VolumeRevision);
    internal sealed record CustomerSource(string? Name, string? TaxCode, string? Address, string? Representative);

    internal sealed record Line(Guid LineId, Guid PriceListLineId, Guid VolumeLineId, decimal? Quantity,
        decimal? UnitPrice, decimal? Amount, bool? IsMandatory);

    public static bool Matches(string snapshot, PaymentStatement p, IReadOnlyList<PaymentStatementLine> lines, int volumeRevision, int priceVersion)
    {
        ApprovedPaymentSnapshot? approved;
        try { approved = JsonSerializer.Deserialize<ApprovedPaymentSnapshot>(snapshot, Options); }
        catch (JsonException) { return false; }

        if (approved?.Lines is not { Length: > 0 } submitted || submitted.Length != lines.Count)
            return false;

        var price = approved.PriceList ?? new PriceListSource(approved.PriceListId, approved.PriceVersion);
        var volume = approved.Volume ?? new VolumeSource(approved.VolumePeriodId, null, approved.VolumeRevision);
        var customer = approved.Customer ?? new CustomerSource(approved.CustomerNameSnapshot, approved.TaxCodeSnapshot,
            approved.AddressSnapshot, approved.RepresentativeSnapshot);
        if (approved.StatementId != p.StatementId || approved.ContractId != p.ContractId ||
            approved.BillingPeriod != p.BillingPeriod || approved.Subtotal != p.Subtotal ||
            approved.TaxAmount != p.TaxAmount || approved.TotalAmount != p.TotalAmount ||
            price.PriceListId != p.PriceListId || volume.VolumePeriodId != p.VolumePeriodId ||
            customer.Name != p.CustomerNameSnapshot || customer.TaxCode != p.TaxCodeSnapshot ||
            customer.Address != p.AddressSnapshot || customer.Representative != p.RepresentativeSnapshot ||
            volume.VolumePeriodVersionId.HasValue && volume.VolumePeriodVersionId != p.VolumePeriodVersionId ||
            volume.VolumeRevision.HasValue && volume.VolumeRevision != volumeRevision ||
            price.VersionNo.HasValue && price.VersionNo != priceVersion)
            return false;

        var current = lines.Select(l => new Line(l.LineId, l.PriceListLineId, l.VolumeLineId, l.Quantity, l.UnitPrice, l.Amount, l.IsMandatory));
        return submitted.OrderBy(l => l.LineId).SequenceEqual(current.OrderBy(l => l.LineId));
    }
}
