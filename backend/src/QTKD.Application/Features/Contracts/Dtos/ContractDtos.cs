using System.Text.Json.Serialization;

namespace QTKD.Application.Features.Contracts;

public class ServiceDraft
{
    public string Id { get; set; } = string.Empty;
    public string ServiceCode { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public bool RequiresArea { get; set; }
    public string AreaCode { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? EstimatedQuantity { get; set; }
}

public class ContractDraft
{
    public string CustomerCode { get; set; } = string.Empty;
    public string SourceMode { get; set; } = string.Empty;
    public string TemplateCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ContractType { get; set; } = string.Empty;
    public string EffectiveFrom { get; set; } = string.Empty;
    public string EffectiveTo { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string PaymentTerm { get; set; } = string.Empty;
    public ServiceDraft[] Services { get; set; } = Array.Empty<ServiceDraft>();
    public string Content { get; set; } = string.Empty;
}

public class CreateContract
{
    public ContractDraft Draft { get; set; } = new ContractDraft();
}

public class UpdateContract
{
    public int BaseVersion { get; set; }
    public ContractDraft Draft { get; set; } = new ContractDraft();
}

public class CancelContract
{
    public int BaseVersion { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class CancellationDraft
{
    public int BaseVersion { get; set; }
    public string Party { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public class CancellationDecision
{
    public int BaseVersion { get; set; }
    public bool Approve { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class ContractQuery
{
    public const int ExpiryThresholdDays = 30;
    public string? DocumentType { get; set; } = "contract";
    public string? CustomerCode { get; set; }
    public Guid? OwnerId { get; set; }
    /// <summary>Applies only with the expiring filter.</summary>
    public string? RenewalStatus { get; set; }
    public DateOnly? EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Keyword { get; set; } = string.Empty;
    public string? Status { get; set; } = string.Empty;
    public string? AreaCode { get; set; } = string.Empty;
    public string? ContractType { get; set; } = string.Empty;
    public int Page { get; set; } = 1;
    public int Size { get; set; } = 10;
    public string? View { get; set; } = "all";
    public string[] Statuses { get; set; } = [];
    public string[] AreaCodes { get; set; } = [];
    public string[] ContractTypes { get; set; } = [];
    public Guid[] OwnerIds { get; set; } = [];
    public string[] RenewalStatuses { get; set; } = [];
    public string? Sort { get; set; }
    public bool Descending { get; set; }
}

public class FileMetadata
{
    public FileMetadata(Guid id, string name, long size, string contentType, string storageKey)
    {
        Id = id;
        Name = name;
        Size = size;
        ContentType = contentType;
        StorageKey = storageKey;
    }

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public long Size { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
}
