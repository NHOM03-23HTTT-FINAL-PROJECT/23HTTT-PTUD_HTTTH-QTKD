namespace QTKD.Application.Features.Contracts;

public sealed class AppendixDraft
{
    public string Title { get; set; } = "";
    public string[] AdjustmentTypes { get; set; } = [];
    public string EffectiveFrom { get; set; } = "";
    public string? ApplicableUntil { get; set; }
    public string Reason { get; set; } = "";
    public string? NewContractEndDate { get; set; }
    public string? ExtensionBaseEndDate { get; set; }
    public AppendixServiceChange[] ServiceChanges { get; set; } = [];
    public string? TermsBefore { get; set; }
    public string? TermsAfter { get; set; }
    public string? OtherName { get; set; }
    public string? OtherBefore { get; set; }
    public string? OtherAfter { get; set; }
}
public sealed class AppendixServiceChange
{
    public string ServiceCode { get; set; } = "";
    public string? AreaCode { get; set; }
    public string Operation { get; set; } = "add";
}
public sealed class CreateAppendix
{
    public int BaseVersion { get; set; }
    public AppendixDraft Draft { get; set; } = new();
}
public sealed class UpdateAppendix
{
    public int Version { get; set; }
    public AppendixDraft Draft { get; set; } = new();
}
public sealed class CancelAppendix
{
    public int Version { get; set; }
    public string Reason { get; set; } = "";
}
public sealed class AppendixQuery
{
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 20;
    public string? Keyword { get; set; }
    public string? Status { get; set; }
    public string? ParentCode { get; set; }
    public string? CustomerCode { get; set; }
    public Guid? OwnerId { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? AreaCode { get; set; }
}
