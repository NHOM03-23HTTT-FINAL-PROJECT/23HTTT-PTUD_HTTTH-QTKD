namespace QTKD.Domain.Contracts;

public sealed class AppendixDetails
{
    public Guid ContractId { get; set; }
    public Guid CreatedBy { get; set; }
    public string AdjustmentTypes { get; set; } = "[]";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? ApplicableUntil { get; set; }
    public DateOnly? OriginalEndDate { get; set; }
    public DateOnly? NewContractEndDate { get; set; }
    public string ServiceChanges { get; set; } = "[]";
    public string? TermsBefore { get; set; }
    public string? TermsAfter { get; set; }
    public string? OtherName { get; set; }
    public string? OtherBefore { get; set; }
    public string? OtherAfter { get; set; }
    public string Reason { get; set; } = "";
}
