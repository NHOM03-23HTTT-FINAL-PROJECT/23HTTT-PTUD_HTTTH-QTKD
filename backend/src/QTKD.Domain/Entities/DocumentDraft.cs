namespace QTKD.Domain.Entities;

/// <summary>An autosaved, unsaved create/edit form of one user.</summary>
public sealed class DocumentDraft
{
    public Guid UserId { get; set; }
    public string FormKey { get; set; } = null!;
    public int? BaseVersion { get; set; }
    public int Version { get; set; }
    public DateTime SavedAt { get; set; }
    public string Content { get; set; } = null!;
}
