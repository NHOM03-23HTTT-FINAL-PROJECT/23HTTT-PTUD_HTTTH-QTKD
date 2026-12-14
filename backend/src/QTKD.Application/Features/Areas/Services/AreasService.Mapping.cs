using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Tree building, DTO mapping and audit history of areas.</summary>
public sealed partial class AreasService
{
    private async Task<AreaDto> WithHistory(Actor actor, Area area, CancellationToken ct)
    {
        var dto = ToDto(area);
        await PopulateHistory(actor, dto, ct);
        return dto;
    }

    private async Task PopulateHistory(Actor actor, AreaDto dto, CancellationToken ct)
    {
        var history = await History(dto.AreaId, ct);
        var created = history.FirstOrDefault(h => h.Kind == "create");
        dto.CreatedAt = created?.At;
        dto.CreatedBy = created?.By;
        dto.CreatedByTitle = created?.ByTitle;
        if (CanViewHistory(actor)) dto.History = history;
    }

    private static List<Area> Descendants(Guid parentId, List<Area> all)
    {
        var list = new List<Area>();
        foreach (var child in all.Where(a => a.ParentAreaId == parentId))
        {
            list.Add(child);
            list.AddRange(Descendants(child.AreaId, all));
        }
        return list;
    }

    private static List<AreaNodeDto> Tree(List<Area> all)
    {
        var nodes = all.ToDictionary(a => a.AreaId, a => new AreaNodeDto
        {
            AreaId = a.AreaId, AreaCode = a.AreaCode, AreaName = a.AreaName, AreaType = a.AreaType, Level = a.Level,
            HierarchyPath = a.HierarchyPath, AreaM2 = a.AreaM2, Capacity = a.Capacity, Status = a.Status,
        });
        var roots = new List<AreaNodeDto>();
        foreach (var area in all)
        {
            if (area.ParentAreaId is { } parentId && nodes.TryGetValue(parentId, out var parent))
                parent.Children.Add(nodes[area.AreaId]);
            else
                roots.Add(nodes[area.AreaId]);
        }
        return roots;
    }

    private static AreaDto ToDto(Area area) => new()
    {
        AreaId = area.AreaId,
        AreaCode = area.AreaCode,
        AreaName = area.AreaName,
        AreaType = area.AreaType,
        ParentAreaId = area.ParentAreaId,
        ParentAreaName = area.ParentArea?.AreaName,
        ParentAreaCode = area.ParentArea?.AreaCode,
        Level = area.Level,
        HierarchyPath = area.HierarchyPath,
        Coordinates = area.Coordinates,
        AreaM2 = area.AreaM2,
        Capacity = area.Capacity,
        TechnicalDescription = area.TechnicalDescription,
        Status = area.Status,
        RowVersion = area.RowVersion,
        Services = area.AreaServices.Select(ToServiceDto).ToList(),
        Assignments = area.AreaAssignments.Select(a => new AreaAssignmentSummaryDto
        {
            AssignmentId = a.AssignmentId, UserId = a.UserId, FromDate = a.FromDate, ToDate = a.ToDate,
        }).ToList(),
    };

    private static AreaServiceSummaryDto ToServiceDto(AreaService link) => new()
    {
        ServiceId = link.ServiceId,
        ServiceName = link.Service?.ServiceName ?? string.Empty,
        Unit = link.Service?.Unit ?? string.Empty,
        IsMandatory = link.Service?.IsMandatory ?? false,
    };

    // audit_log is append-only: rows written before the rename keep the old action names.
    private static string CurrentAction(string action) => action switch
    {
        "CREATE" => Created,
        "UPDATE" => Updated,
        "CHANGE_PARENT" => ParentChanged,
        "CHANGE_STATUS" => StatusChanged,
        "ASSIGN_STAFF" => StaffAssigned,
        "END_STAFF" => StaffEnded,
        "SET_SERVICES" => ServicesUpdated,
        _ => action,
    };

    private async Task<List<AreaHistoryEntryDto>> History(Guid areaId, CancellationToken ct)
    {
        var list = new List<AreaHistoryEntryDto>();
        var version = 1;
        foreach (var row in await repository.HistoryAsync(areaId, ct))
        {
            var action = CurrentAction(row.Action);
            if (action is HistoryExported or OutputExported) continue;
            if (action is StatusChanged or Updated or ParentChanged) version++;
            var (kind, title, detail) = action switch
            {
                StatusChanged when string.Equals(row.StatusAfter, nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase) =>
                    ("status", "Tạm ngưng khu vực", $"Chuyển Hoạt động → Tạm ngưng (phiên bản {version})"),
                StatusChanged => ("status", "Mở lại hoạt động", $"Chuyển Tạm ngưng → Hoạt động (phiên bản {version})"),
                Created => ("create", "Tạo mới khu vực", row.Note ?? "Khởi tạo hồ sơ khu vực"),
                Updated => ("update", "Chỉnh sửa thông tin", "Cập nhật thông số mặt bằng và quy chuẩn kỹ thuật"),
                ParentChanged => ("update", "Điều chuyển khu vực cha", row.Note ?? "Điều chuyển vị trí phân cấp"),
                StaffAssigned => ("assignment", "Phân công nhân sự", row.Note ?? "Gán nhân sự phụ trách địa bàn"),
                StaffEnded => ("assignment", "Kết thúc phân công", row.Note ?? "Rút nhân sự khỏi địa bàn"),
                ServicesUpdated => ("assignment", "Cập nhật dịch vụ khai thác", row.Note ?? "Cập nhật danh mục dịch vụ"),
                _ => ("update", "Chỉnh sửa thông tin", row.Note ?? "Cập nhật hồ sơ"),
            };
            list.Add(new AreaHistoryEntryDto
            {
                Kind = kind,
                Action = title,
                By = row.ActorName ?? "Không xác định",
                // Same labels as the FE role catalog (constants/roles.ts).
                ByTitle = row.ActorRole switch
                {
                    UserRole.SalesStaff => "Nhân viên Kinh doanh",
                    UserRole.SalesManager => "Trưởng phòng Kinh doanh",
                    UserRole.OperationsStaff => "Nhân viên Khai thác",
                    UserRole.OperationsManager => "Trưởng phòng Khai thác",
                    UserRole.Accountant => "Nhân viên Kế toán",
                    UserRole.AccountingManager => "Kế toán trưởng",
                    UserRole.LegalStaff => "Nhân viên Pháp chế",
                    UserRole.LegalManager => "Trưởng phòng Pháp chế",
                    UserRole.BoardMember => "Giám đốc",
                    UserRole.BoardChair => "Tổng Giám đốc",
                    UserRole.SystemAdmin => "Quản trị hệ thống",
                    _ => "",
                },
                At = row.ActedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Version = version,
                Detail = detail,
                // Only status changes and updates store the user's reason in the note; elsewhere the note is the detail.
                Reason = action is StatusChanged or Updated ? row.Note : null,
            });
        }
        return list;
    }
}
