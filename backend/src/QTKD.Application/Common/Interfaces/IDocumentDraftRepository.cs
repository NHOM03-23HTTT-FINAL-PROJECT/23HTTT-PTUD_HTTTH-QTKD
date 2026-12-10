namespace QTKD.Application.Common.Interfaces;

/// <summary>Autosaved create/edit forms of every kind of record, one per user and form.</summary>
public interface IDocumentDraftRepository
{
    Task<StoredDocumentDraft?> GetAsync(Guid userId, string formKey, CancellationToken ct);
    Task<bool> SaveAsync(Guid userId, StoredDocumentDraft draft, int? expectedVersion, CancellationToken ct);
    Task DeleteAsync(Guid userId, string formKey, CancellationToken ct);
}

public sealed class StoredDocumentDraft
{
    public string FormKey { get; set; } = "";
    /// <summary>Version of the edited record when editing started; null for a new record.</summary>
    public int? BaseVersion { get; set; }
    public int Version { get; set; }
    public DateTime SavedAt { get; set; }
    /// <summary>The form values as a JSON object.</summary>
    public string Content { get; set; } = "{}";
}
