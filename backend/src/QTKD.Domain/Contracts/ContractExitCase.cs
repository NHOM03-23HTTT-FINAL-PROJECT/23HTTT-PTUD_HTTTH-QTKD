namespace QTKD.Domain.Contracts;

public sealed class ContractExitCase
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public Guid ContractId { get; set; }
    public Guid OwnerId { get; set; }
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string RequestingParty { get; set; } = "";
    public DateOnly RequestedOn { get; set; }
    public DateOnly EffectiveOn { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "draft";
    public int Version { get; set; } = 1;
    /// <summary>JSON array of negotiation rounds, kept as evidence.</summary>
    public string Negotiations { get; set; } = "[]";
    /// <summary>Cancellation agreement or termination record sent for approval and signing.</summary>
    public Guid? DocumentId { get; set; }
    public ICollection<ContractExitTask> Tasks { get; set; } = [];
    public ICollection<ContractExitFile> Files { get; set; } = [];
}

public sealed class ContractExitTask
{
    public Guid CaseId { get; set; }
    public string Stage { get; set; } = "";
    public string Status { get; set; } = "unassigned";
    public Guid? AssigneeId { get; set; }
    public string? Result { get; set; }
    public string? Note { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? SourceVersion { get; set; }
    public string History { get; set; } = "[]";
}

public sealed class ContractExitFile
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string StorageKey { get; set; } = "";
    public Guid UploadedBy { get; set; }
}
