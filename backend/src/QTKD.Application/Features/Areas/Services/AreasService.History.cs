using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Change history of an area: timeline, filters and report export.</summary>
public sealed partial class AreasService
{
    private const string HistoryExported = "AREA_HISTORY_EXPORTED", PathField = "hierarchyPath";

    private static readonly Dictionary<string, string> FieldLabels = new()
    {
        ["areaCode"] = "Mã khu vực",
        ["areaName"] = "Tên khu vực",
        ["areaType"] = "Loại mặt bằng",
        ["coordinates"] = "Tọa độ",
        ["areaM2"] = "Diện tích (m²)",
        ["capacity"] = "Sức chứa thiết kế",
        ["technicalDescription"] = "Mô tả kỹ thuật",
        [PathField] = "Đường dẫn phân cấp",
    };

    private static readonly Dictionary<string, string> ActionLabels = new()
    {
        ["create"] = "Tạo mới",
        ["update"] = "Cập nhật",
        ["parent"] = "Đổi phân cấp",
        ["suspend"] = "Tạm ngưng",
        ["reactivate"] = "Kích hoạt lại",
        ["services"] = "Gán dịch vụ",
        ["staff"] = "Phân công nhân sự",
    };

    private static Dictionary<string, string?> TrackedFields(Area area) => new()
    {
        ["areaCode"] = area.AreaCode,
        ["areaName"] = area.AreaName,
        ["areaType"] = area.AreaType,
        ["coordinates"] = area.Coordinates,
        ["areaM2"] = area.AreaM2.ToString(CultureInfo.InvariantCulture),
        ["capacity"] = area.Capacity.ToString(CultureInfo.InvariantCulture),
        ["technicalDescription"] = area.TechnicalDescription,
    };

    /// <summary>JSON of the fields whose value changed; both null when nothing changed.</summary>
    private static (string? Before, string? After) FieldChanges(Dictionary<string, string?> before, Dictionary<string, string?> after)
    {
        var keys = before.Keys.Where(k => before[k] != after[k]).ToList();
        return keys.Count == 0
            ? (null, null)
            : (Json(keys.ToDictionary(k => k, k => before[k])), Json(keys.ToDictionary(k => k, k => after[k])));
    }

    private static readonly JsonSerializerOptions ReadableJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static string Json(Dictionary<string, string?> values) => JsonSerializer.Serialize(values, ReadableJson);

    private static void RequireHistoryViewer(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.OperationsManager) or nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair)))
            throw new BusinessException("FORBIDDEN", 403, new { message = "Bạn không có quyền xem lịch sử biến động." });
    }

    public async Task<AreaHistoryPageDto> GetHistoryAsync(Actor actor, string idOrCode, AreaHistoryQuery query, CancellationToken ct)
    {
        RequireHistoryViewer(actor);
        if (query.Page < 1 || query.Size is not (10 or 20 or 50))
            throw new BusinessException("VALIDATION", 422);
        var area = await Find(idOrCode, ct);
        var (all, filtered) = await HistoryEvents(area, query.From, query.To, query.ActorId, query.Action, ct);
        return new AreaHistoryPageDto
        {
            Total = filtered.Count,
            Page = query.Page,
            Size = query.Size,
            Actors = all.Where(e => e.ActorId is not null).GroupBy(e => e.ActorId!.Value)
                .Select(g => new AreaHistoryActorDto(g.Key, g.First().Dto.ActorCode ?? "", g.First().Dto.ActorName))
                .OrderBy(a => a.Name).ToList(),
            Items = filtered.Skip((query.Page - 1) * query.Size).Take(query.Size).Select(e => e.Dto).ToList(),
        };
    }

    public async Task<AreaReportFile> ExportHistoryAsync(Actor actor, string? ip, string idOrCode, AreaHistoryExportRequest request,
        CancellationToken ct)
    {
        RequireHistoryViewer(actor);
        var format = ReportFormatOf(request.Format);
        var area = await Find(idOrCode, ct);
        var (_, events) = await HistoryEvents(area, request.From, request.To, request.ActorId, request.Action, ct);

        var now = ContractCalendar.Local(Now);
        var filters = new List<string>();
        if (request.From is not null || request.To is not null)
            filters.Add($"thời gian {request.From?.ToString("dd/MM/yyyy") ?? "…"} – {request.To?.ToString("dd/MM/yyyy") ?? "…"}");
        if (request.ActorId is not null)
            filters.Add($"người thực hiện {events.FirstOrDefault()?.Dto.ActorName ?? request.ActorId.ToString()}");
        if (!string.IsNullOrEmpty(request.Action)) filters.Add($"hành động {ActionLabels[request.Action]}");
        var document = new ReportDocument(
            $"Lịch sử biến động khu vực {area.AreaCode} – {area.AreaName}",
            [
                $"Điều kiện lọc: {(filters.Count == 0 ? "không" : string.Join("; ", filters))}",
                $"Người xuất: {actor.Name}",
                $"Thời điểm xuất: {now:dd/MM/yyyy HH:mm:ss}",
            ],
            ["Thời điểm", "Người thực hiện", "Hành động", "Trạng thái", "Chi tiết thay đổi", "Lý do"],
            events.Select(e => (IReadOnlyList<string>)
            [
                ContractCalendar.Local(e.ActedAt).ToString("yyyy-MM-dd HH:mm:ss"),
                e.Dto.ActorCode is null ? e.Dto.ActorName : $"{e.Dto.ActorCode} – {e.Dto.ActorName}",
                e.Dto.InheritedFrom is null ? e.Dto.ActionLabel : $"{e.Dto.ActionLabel} (theo khu vực cha {e.Dto.InheritedFrom})",
                e.Dto.StatusBefore is null ? "" : $"{e.Dto.StatusBefore} → {e.Dto.StatusAfter}",
                ChangeText(e.Dto),
                e.Dto.Reason ?? "",
            ]).ToList());
        var content = reports!.Write(document, format);

        // The export row is written after the file is built, so a failed export leaves no trace of a download.
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, HistoryExported, null, null,
            $"Xuất lịch sử biến động ({request.Format.ToLowerInvariant()}), {events.Count} sự kiện"), ct);
        var extension = format == ReportFormat.Pdf ? "pdf" : "xlsx";
        return new AreaReportFile(content, $"lich-su-{area.AreaCode}-{now:yyyyMMddHHmmss}.{extension}", ContentTypeOf(format));
    }

    private static string ChangeText(AreaHistoryEventDto e)
    {
        if (e.BeforeMissing) return "Không có dữ liệu trước thay đổi";
        if (e.Changes.Count > 0) return string.Join("\n", e.Changes.Select(c => $"{c.Label}: {c.Before ?? "(trống)"} → {c.After ?? "(trống)"}"));
        return e.Detail ?? "";
    }

    private static ReportFormat ReportFormatOf(string? format) => format?.ToLowerInvariant() switch
    {
        "xlsx" => ReportFormat.Xlsx,
        "pdf" => ReportFormat.Pdf,
        _ => throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["format"] = "Chọn định dạng .xlsx hoặc .pdf." } }),
    };

    private static string ContentTypeOf(ReportFormat format) => format == ReportFormat.Pdf
        ? "application/pdf"
        : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private sealed record HistoryEvent(DateTime ActedAt, Guid? ActorId, AreaHistoryEventDto Dto);

    /// <summary>Every event of the area, newest first, plus the ones matching the filter.</summary>
    private async Task<(List<HistoryEvent> All, List<HistoryEvent> Filtered)> HistoryEvents(Area area, DateOnly? from, DateOnly? to,
        Guid? actorId, string? action, CancellationToken ct)
    {
        if (from is not null && to is not null && from > to)
            throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["to"] = "Đến ngày phải sau hoặc bằng từ ngày." } });
        if (!string.IsNullOrEmpty(action) && !ActionLabels.ContainsKey(action))
            throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["action"] = "Loại hành động không hợp lệ." } });

        var own = (await repository.HistoryAsync(area.AreaId, ct)).ToList();
        var events = own.Select(row => ToEvent(row, null)).OfType<HistoryEvent>().ToList();

        // A suspended parent suspends the branch and a moved parent moves its paths, but only the parent gets the audit row.
        var since = own.Count > 0 ? own.Min(r => r.ActedAt) : DateTime.MinValue;
        var byId = (await repository.ListAllAsync(ct)).ToDictionary(a => a.AreaId);
        for (var parentId = area.ParentAreaId; parentId is { } id && byId.TryGetValue(id, out var parent); parentId = parent.ParentAreaId)
        {
            foreach (var row in await repository.HistoryAsync(parent.AreaId, ct))
            {
                var current = CurrentAction(row.Action);
                var reaches = current == ParentChanged
                    || (current == StatusChanged && string.Equals(row.StatusAfter, nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase));
                if (reaches && row.ActedAt >= since && ToEvent(row, parent.AreaCode) is { } inherited) events.Add(inherited);
            }
        }

        events = events.OrderByDescending(e => e.ActedAt).ToList();
        var filtered = events.Where(e =>
                (from is null || DateOnly.FromDateTime(ContractCalendar.Local(e.ActedAt)) >= from) &&
                (to is null || DateOnly.FromDateTime(ContractCalendar.Local(e.ActedAt)) <= to) &&
                (actorId is null || e.ActorId == actorId) &&
                (string.IsNullOrEmpty(action) || e.Dto.Action == action))
            .ToList();
        return (events, filtered);
    }

    private static HistoryEvent? ToEvent(AreaHistoryRecord row, string? inheritedFrom)
    {
        var current = CurrentAction(row.Action);
        var suspended = string.Equals(row.StatusAfter, nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase);
        var action = current switch
        {
            Created => "create",
            Updated => "update",
            ParentChanged => "parent",
            StatusChanged => suspended ? "suspend" : "reactivate",
            ServicesUpdated => "services",
            StaffAssigned or StaffEnded => "staff",
            _ => null,
        };
        if (action is null) return null;

        var before = Values(row.ValueBefore);
        var after = Values(row.ValueAfter);
        var changes = after.Keys.Union(before.Keys)
            .Select(k => new AreaFieldChangeDto(k, FieldLabels.GetValueOrDefault(k, k), before.GetValueOrDefault(k), after.GetValueOrDefault(k)))
            .ToList();
        var label = current == StaffEnded ? "Kết thúc phân công nhân sự" : ActionLabels[action];
        return new HistoryEvent(row.ActedAt, row.ActorId, new AreaHistoryEventDto
        {
            At = row.ActedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ActorCode = row.ActorUsername,
            ActorName = row.ActorName ?? "Không xác định",
            Action = action,
            ActionLabel = label,
            StatusBefore = StatusLabel(row.StatusBefore),
            StatusAfter = StatusLabel(row.StatusAfter),
            Changes = changes,
            BeforeMissing = current == Updated && row.ValueBefore is null,
            // Status changes and updates keep the user's reason in the note; elsewhere the note describes the change.
            Reason = current is StatusChanged or Updated ? row.Note : null,
            Detail = current is StatusChanged or Updated ? null : row.Note,
            InheritedFrom = inheritedFrom,
        });
    }

    private static Dictionary<string, string?> Values(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? [];

    private static string? StatusLabel(string? status) => status switch
    {
        null => null,
        _ when status.Equals(nameof(ActiveStatus.Active), StringComparison.OrdinalIgnoreCase) => "Hoạt động",
        _ when status.Equals(nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase) => "Tạm ngưng",
        _ => status,
    };
}
