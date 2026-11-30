using System.Globalization;
using System.Text;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Drafts;

public sealed record DocumentDraftView(int Version, string SavedAt, int? BaseVersion, bool Stale, JsonElement Values);
public sealed record SaveDocumentDraft(int? Version, bool Force, int? BaseVersion, JsonElement Values);
public sealed record DocumentDraftSaved(int Version, string SavedAt);

/// <summary>
/// Unsaved create/edit forms of every kind of record, autosaved per user. Drafts skip every business check, are never
/// audited and only their author sees them; saving the record removes its draft.
/// </summary>
public sealed class DocumentDraftService(IDocumentDraftRepository drafts, IEnumerable<IDraftScope> scopes, TimeProvider time)
{
    public const int MaxBytes = 256 * 1024;

    public string PolicyFor(string formKey)
    {
        var key = DraftKeys.Parse(formKey);
        return Scope(key).Policy(key.Kind);
    }

    public async Task<DocumentDraftView?> Get(Actor actor, Guid session, string formKey, CancellationToken ct)
    {
        var current = await CurrentVersion(actor, session, formKey, ct);
        return await drafts.GetAsync(actor.Id, formKey, ct) is { } draft ? View(draft, current) : null;
    }

    public async Task<DocumentDraftSaved> Save(Actor actor, Guid session, string formKey, SaveDocumentDraft request, CancellationToken ct)
    {
        if (request.Values.ValueKind != JsonValueKind.Object) throw new BusinessException("VALIDATION", 422);
        var content = request.Values.GetRawText();
        if (Encoding.UTF8.GetByteCount(content) > MaxBytes)
            throw new BusinessException("VALIDATION", 422, new { message = "Bản nháp vượt quá dung lượng cho phép." });

        var current = await CurrentVersion(actor, session, formKey, ct);
        var existing = await drafts.GetAsync(actor.Id, formKey, ct);
        if (existing is not null && !request.Force && request.Version != existing.Version)
            throw new BusinessException("DRAFT_CHANGED", 409, new { message = "Bản nháp này đã được cập nhật ở nơi khác.", latest = View(existing, current) });

        var saved = new StoredDocumentDraft
        {
            FormKey = formKey,
            BaseVersion = current is null ? null : request.BaseVersion ?? existing?.BaseVersion ?? current,
            Version = (existing?.Version ?? 0) + 1,
            SavedAt = time.GetUtcNow().UtcDateTime,
            Content = content,
        };
        await drafts.SaveAsync(actor.Id, saved, ct);
        return new DocumentDraftSaved(saved.Version, Iso(saved.SavedAt));
    }

    /// <summary>The author can always remove their own draft, even after losing access to the record.</summary>
    public async Task Discard(Actor actor, string formKey, CancellationToken ct)
    {
        DraftKeys.Parse(formKey);
        await drafts.DeleteAsync(actor.Id, formKey, ct);
    }

    private Task<int?> CurrentVersion(Actor actor, Guid session, string formKey, CancellationToken ct)
    {
        var key = DraftKeys.Parse(formKey);
        return Scope(key).CurrentVersionAsync(actor, session, key, ct);
    }

    private IDraftScope Scope(DraftKey key) =>
        scopes.FirstOrDefault(s => s.Kinds.Contains(key.Kind)) ?? throw new BusinessException("VALIDATION", 422);

    private static DocumentDraftView View(StoredDocumentDraft draft, int? current)
    {
        using var values = JsonDocument.Parse(draft.Content);
        return new DocumentDraftView(draft.Version, Iso(draft.SavedAt), draft.BaseVersion,
            current is not null && draft.BaseVersion is not null && draft.BaseVersion != current, values.RootElement.Clone());
    }

    private static string Iso(DateTime at) => DateTime.SpecifyKind(at, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
}
