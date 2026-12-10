using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class DocumentDraftRepository(QtkdDbContext db) : IDocumentDraftRepository
{
    public Task<StoredDocumentDraft?> GetAsync(Guid userId, string formKey, CancellationToken ct) =>
        db.Database.SqlQuery<StoredDocumentDraft>($"""
            SELECT form_key AS "FormKey", base_version AS "BaseVersion", version AS "Version", saved_at AS "SavedAt", content::text AS "Content"
            FROM qtkd.document_draft WHERE user_id = {userId} AND form_key = {formKey}
            """).FirstOrDefaultAsync(ct);

    public async Task<bool> SaveAsync(Guid userId, StoredDocumentDraft draft, int? expectedVersion, CancellationToken ct)
    {
        var rows = expectedVersion.HasValue
            ? await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE qtkd.document_draft SET base_version = {draft.BaseVersion}, version = {draft.Version},
                  saved_at = {draft.SavedAt}, content = CAST({draft.Content} AS jsonb)
                WHERE user_id = {userId} AND form_key = {draft.FormKey} AND version = {expectedVersion}
                """, ct)
            : await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
                VALUES ({userId}, {draft.FormKey}, {draft.BaseVersion}, {draft.Version}, {draft.SavedAt}, CAST({draft.Content} AS jsonb))
                ON CONFLICT (user_id, form_key) DO NOTHING
                """, ct);
        return rows == 1;
    }

    public Task DeleteAsync(Guid userId, string formKey, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM qtkd.document_draft WHERE user_id = {userId} AND form_key = {formKey}", ct);
}
