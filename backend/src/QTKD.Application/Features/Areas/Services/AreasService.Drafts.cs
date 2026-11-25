using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Areas;

/// <summary>
/// Autosaved drafts. A new area is kept as its author's draft row until it is created; unsaved edits of an area are
/// kept per user beside the area. Drafts skip every business check, are never audited and only their author sees them.
/// </summary>
public sealed partial class AreasService
{
    private static readonly JsonSerializerOptions DraftJson = new(JsonSerializerDefaults.Web);

    private sealed record StoredEditDraft(int BaseVersion, int Version, string SavedAt, AreaDraftValues Values);

    public async Task<AreaDraftDto?> GetDraftAsync(Actor actor, CancellationToken ct)
    {
        if (await repository.FindDraftAsync(actor.Id, ct) is not { } draft) return null;
        return new AreaDraftDto
        {
            Version = draft.RowVersion,
            SavedAt = Iso(draft.DraftSavedAt ?? Now),
            Values = new AreaDraftValues
            {
                AreaCode = draft.AreaCode, AreaName = draft.AreaName, AreaType = draft.AreaType,
                ParentCode = draft.ParentArea?.AreaCode, Coordinates = draft.Coordinates, Address = draft.DraftAddress,
                AreaM2 = draft.AreaM2 > 0 ? draft.AreaM2 : null, Capacity = draft.Capacity > 0 ? draft.Capacity : null,
                TechnicalDescription = draft.TechnicalDescription,
            },
        };
    }

    public async Task<AreaDraftSavedDto> SaveDraftAsync(Actor actor, SaveAreaDraftDto dto, CancellationToken ct)
    {
        var values = dto.Values ?? new AreaDraftValues();
        var draft = await repository.FindDraftAsync(actor.Id, ct);
        if (draft is null && IsEmpty(values)) return new AreaDraftSavedDto();
        if (draft is not null && !dto.Force && dto.Version != draft.RowVersion)
            throw DraftConflict(await GetDraftAsync(actor, ct));

        // An invalid choice is dropped instead of rejected: a draft never fails on its content.
        var parent = string.IsNullOrWhiteSpace(values.ParentCode) ? null : await repository.FindAsync(values.ParentCode.Trim(), ct);
        if (parent is not null && parent.Level >= MaxLevel) parent = null;

        if (draft is null)
        {
            draft = new Area { AreaId = Guid.NewGuid(), IsDraft = true, DraftOwnerId = actor.Id, Status = ActiveStatus.Active, RowVersion = 0 };
            repository.Add(draft);
        }
        draft.AreaCode = DraftCode(values.AreaCode);
        draft.AreaName = Clip(values.AreaName, 200);
        draft.AreaType = Clip(values.AreaType, 100);
        draft.ParentAreaId = parent?.AreaId;
        draft.Level = parent is null ? 1 : parent.Level + 1;
        draft.HierarchyPath = $"{parent?.HierarchyPath}/{draft.AreaCode}";
        draft.Coordinates = Blank(values.Coordinates);
        draft.DraftAddress = Blank(values.Address);
        draft.AreaM2 = values.AreaM2 ?? 0;
        draft.Capacity = values.Capacity ?? 0;
        draft.TechnicalDescription = Blank(values.TechnicalDescription);
        draft.DraftSavedAt = Now;
        draft.RowVersion++;
        await repository.SaveAsync(null, ct);
        return new AreaDraftSavedDto { Version = draft.RowVersion, SavedAt = Iso(draft.DraftSavedAt.Value) };
    }

    public async Task DiscardDraftAsync(Actor actor, CancellationToken ct)
    {
        if (await repository.FindDraftAsync(actor.Id, ct) is not { } draft) return;
        repository.Remove(draft);
        await repository.SaveAsync(null, ct);
    }

    public async Task<AreaDraftDto?> GetEditDraftAsync(Actor actor, string idOrCode, CancellationToken ct)
    {
        var area = await FindVisible(actor, idOrCode, ct);
        if (await StoredEdit(area.AreaId, actor, ct) is not { } stored) return null;
        return new AreaDraftDto
        {
            Version = stored.Version, SavedAt = stored.SavedAt, Values = stored.Values,
            BaseVersion = stored.BaseVersion, Stale = stored.BaseVersion != area.RowVersion,
        };
    }

    public async Task<AreaDraftSavedDto> SaveEditDraftAsync(Actor actor, string idOrCode, SaveAreaDraftDto dto, CancellationToken ct)
    {
        var area = await FindVisible(actor, idOrCode, ct);
        var existing = await StoredEdit(area.AreaId, actor, ct);
        if (existing is not null && !dto.Force && dto.Version != existing.Version)
            throw DraftConflict(await GetEditDraftAsync(actor, idOrCode, ct));

        var stored = new StoredEditDraft(dto.BaseVersion ?? existing?.BaseVersion ?? area.RowVersion, (existing?.Version ?? 0) + 1,
            Iso(Now), dto.Values ?? new AreaDraftValues());
        await repository.SaveEditDraftAsync(area.AreaId, actor.Id, JsonSerializer.Serialize(stored, DraftJson), ct);
        return new AreaDraftSavedDto { Version = stored.Version, SavedAt = stored.SavedAt };
    }

    public async Task DiscardEditDraftAsync(Actor actor, string idOrCode, CancellationToken ct) =>
        await repository.SaveEditDraftAsync((await FindVisible(actor, idOrCode, ct)).AreaId, actor.Id, null, ct);

    /// <summary>A draft that cannot be read is treated as missing; the next save replaces it.</summary>
    private async Task<StoredEditDraft?> StoredEdit(Guid areaId, Actor actor, CancellationToken ct)
    {
        var json = await repository.EditDraftAsync(areaId, actor.Id, ct);
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonSerializer.Deserialize<StoredEditDraft>(json, DraftJson); }
        catch (JsonException) { return null; }
    }

    private static BusinessException DraftConflict(AreaDraftDto? latest) => new("DRAFT_CONFLICT", 409, new
    {
        message = "Bản nháp này đã được cập nhật ở nơi khác.",
        latest,
    });

    private static bool IsEmpty(AreaDraftValues v) =>
        new[] { v.AreaCode, v.AreaName, v.AreaType, v.ParentCode, v.Coordinates, v.Address, v.TechnicalDescription }.All(string.IsNullOrWhiteSpace)
        && v.AreaM2 is null && v.Capacity is null;

    /// <summary>A code that would not be accepted on creation is kept empty.</summary>
    private static string DraftCode(string? code)
    {
        var clean = (code ?? "").Trim().ToUpperInvariant();
        return clean.Length <= 50 && Regex.IsMatch(clean, @"^[A-Z0-9_-]*$") ? clean : "";
    }

    private static string Clip(string? value, int max)
    {
        var clean = (value ?? "").Trim();
        return clean.Length > max ? clean[..max] : clean;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Iso(DateTime at) => at.ToString("yyyy-MM-ddTHH:mm:ssZ");
}
