using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Staff assignment and service catalog of an area (UC-ARE-12, 13).</summary>
public sealed partial class AreasService
{
    public async Task<AreaAssignmentSummaryDto> AssignStaffAsync(Actor actor, string? ip, string idOrCode, AssignStaffDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        var userId = dto.UserId is { } id && id != Guid.Empty ? id : (Guid?)null;
        var username = string.IsNullOrWhiteSpace(dto.StaffCode) ? null : dto.StaffCode.Trim();
        if (userId is null && username is null)
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.StaffCode), message = "Vui lòng chọn nhân viên." });

        var user = await repository.FindUserAsync(userId, username, ct);
        if (user is null || user.Status != UserStatus.Active)
            throw NotFound($"Không tìm thấy nhân viên đang hoạt động '{username ?? userId.ToString()}'.");
        if (!IsOperationsStaff(user.Role))
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.StaffCode), message = "Chỉ phân công nhân sự phòng Khai thác phụ trách khu vực." });
        if (await repository.OpenAssignmentAsync(area.AreaId, user.UserId, Now, ct) is not null)
            throw Rule("ALREADY_ASSIGNED", $"Nhân viên '{user.FullName}' đã được phân công phụ trách khu vực này.");

        var assignment = new AreaAssignment
        {
            AssignmentId = Guid.NewGuid(),
            AreaId = area.AreaId,
            UserId = user.UserId,
            FromDate = dto.FromDate,
            ToDate = dto.ToDate,
        };
        repository.Add(assignment);
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, StaffAssigned, null, null,
            $"Phân công nhân sự: {user.FullName} ({user.Username})"), ct);

        return new AreaAssignmentSummaryDto
        {
            AssignmentId = assignment.AssignmentId,
            UserId = user.UserId,
            StaffName = user.FullName,
            Username = user.Username,
            FromDate = assignment.FromDate,
            ToDate = assignment.ToDate,
        };
    }

    /// <summary>
    /// Ends an open assignment of this area, found by assignment id or by the staff username. A reason is required
    /// (UC-ARE-13 A5b); an assignment of another area or one already ended is reported as missing.
    /// </summary>
    public async Task EndStaffAsync(Actor actor, string? ip, string idOrCode, string assignmentIdOrStaffCode, EndStaffDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.Reason), message = "Vui lòng nhập lý do kết thúc phân công." });

        AreaAssignment? assignment;
        if (Guid.TryParse(assignmentIdOrStaffCode, out var assignmentId))
            assignment = await repository.FindAssignmentAsync(area.AreaId, assignmentId, ct);
        else
            assignment = await repository.FindUserAsync(null, assignmentIdOrStaffCode, ct) is { } staff
                ? await repository.OpenAssignmentAsync(area.AreaId, staff.UserId, Now, ct)
                : null;
        if (assignment is null || assignment.ToDate <= Now)
            throw NotFound("Không tìm thấy phân công đang hiệu lực của nhân viên này tại khu vực.");
        var user = (await repository.UsersAsync([assignment.UserId], ct)).FirstOrDefault();
        var who = user is null ? "nhân sự" : $"{user.FullName} ({user.Username})";
        var reason = dto.Reason.Trim();
        string note;
        // area_assignment.assignment_dates requires to_date > from_date, so an assignment that has not started yet
        // cannot get an end date: it never took effect and is cancelled (deleted); the audit row keeps the trace.
        if (assignment.FromDate >= Now)
        {
            repository.Remove(assignment);
            note = $"Hủy phân công {who} (chưa đến ngày bắt đầu {assignment.FromDate:yyyy-MM-dd}). Lý do: {reason}";
        }
        else
        {
            assignment.ToDate = Now;
            note = $"Kết thúc phân công {who}. Lý do: {reason}";
        }
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, StaffEnded, null, null, note), ct);
    }

    /// <summary>Services are matched by id or by name (case-insensitive) in the port service catalog; anything else is VALIDATION.</summary>
    public async Task<List<AreaServiceSummaryDto>> SetServicesAsync(Actor actor, string? ip, string idOrCode, SetServicesDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        var catalog = await repository.ServicesAsync(ct);
        var unknown = dto.ServiceIds.Where(id => catalog.All(s => s.ServiceId != id)).Select(id => id.ToString())
            .Concat((dto.ServiceNames ?? []).Where(n => catalog.All(s => !string.Equals(s.ServiceName, n, StringComparison.OrdinalIgnoreCase))))
            .ToList();
        if (unknown.Count > 0)
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.ServiceNames), message = $"Dịch vụ không có trong danh mục: {string.Join(", ", unknown)}." });

        var serviceIds = new HashSet<Guid>(dto.ServiceIds);
        foreach (var name in dto.ServiceNames ?? [])
            serviceIds.Add(catalog.First(s => string.Equals(s.ServiceName, name, StringComparison.OrdinalIgnoreCase)).ServiceId);

        await repository.ReplaceServicesAsync(area.AreaId, serviceIds, ct);
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, ServicesUpdated, null, null,
            $"Cập nhật dịch vụ khai thác ({serviceIds.Count} dịch vụ)"), ct);

        return (await repository.AreaServicesAsync(area.AreaId, ct)).Select(ToServiceDto).ToList();
    }

    /// <summary>Active operations staff and managers: the only accounts an area can be assigned to.</summary>
    public async Task<AreaOperationCatalogsDto> GetOperationCatalogsAsync(CancellationToken ct)
    {
        var result = new AreaOperationCatalogsDto
        {
            Services = (await repository.ServicesAsync(ct)).Select(s => new ServiceCatalogItemDto
            {
                ServiceId = s.ServiceId, Name = s.ServiceName, Group = "Dịch vụ khai thác", Unit = s.Unit,
            }).ToList(),
        };

        result.Staff = (await repository.ActiveUsersAsync(ct)).Where(u => IsOperationsStaff(u.Role)).Select(u => new StaffCatalogItemDto
        {
            UserId = u.UserId,
            Name = u.FullName,
            StaffCode = u.Username,
            Phone = "0903 000 111",
            DefaultTitle = u.Role switch
            {
                UserRole.OperationsManager => "Trưởng phòng Khai thác",
                UserRole.OperationsStaff => "Điều độ cảng",
                _ => "Nhân viên Khai thác",
            },
        }).ToList();
        return result;
    }

    private static bool IsOperationsStaff(UserRole role) => role is UserRole.OperationsStaff or UserRole.OperationsManager;
}
