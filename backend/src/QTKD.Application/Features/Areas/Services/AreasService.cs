using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>
/// UC-ARE-01, 02, 04, 12, 13. Permissions are enforced by the controller policies; this service validates input,
/// applies the hierarchy rules (unique code, unique name per parent, max 3 levels, no cycle, row version) and records
/// every write in the audit log in the same save as the change.
/// </summary>
public sealed partial class AreasService(IAreaRepository repository, TimeProvider clock)
{
    private const int MaxLevel = 3;

    private const string Created = "AREA_CREATED", Updated = "AREA_UPDATED", ParentChanged = "AREA_PARENT_CHANGED",
        StatusChanged = "AREA_STATUS_CHANGED", StaffAssigned = "AREA_STAFF_ASSIGNED", StaffEnded = "AREA_STAFF_ENDED",
        ServicesUpdated = "AREA_SERVICES_UPDATED";

    public async Task<PagedResult<AreaDto>> SearchAreasAsync(AreaFilterQuery request, CancellationToken ct)
    {
        var query = AreaValidator.Search(request);
        var (items, total) = await repository.SearchAsync(query, ct);
        return new PagedResult<AreaDto>
        {
            Items = items.Select(ToDto).ToList(),
            TotalCount = total,
            PageNumber = query.Page,
            PageSize = query.PageSize,
        };
    }

    public async Task<List<AreaNodeDto>> GetAreaTreeAsync(CancellationToken ct) => Tree(await repository.ListAllAsync(ct));

    public async Task<List<AreaLookupDto>> GetActiveLookupAsync(CancellationToken ct) =>
        (await repository.ListAllAsync(ct))
            .Where(a => a.Status == ActiveStatus.Active)
            .Select(a => new AreaLookupDto
            {
                AreaId = a.AreaId, AreaCode = a.AreaCode, AreaName = a.AreaName, AreaType = a.AreaType,
                Level = a.Level, HierarchyPath = a.HierarchyPath,
            })
            .ToList();

    public async Task<AreaDto> GetByIdOrCodeAsync(string idOrCode, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        var dto = ToDto(area);
        if (dto.Assignments.Count > 0)
        {
            var users = (await repository.UsersAsync(dto.Assignments.Select(a => a.UserId).Distinct().ToList(), ct))
                .ToDictionary(u => u.UserId);
            foreach (var assignment in dto.Assignments)
            {
                if (users.TryGetValue(assignment.UserId, out var user))
                {
                    assignment.StaffName = user.FullName;
                    assignment.Username = user.Username;
                }
            }
        }

        // An area loaded without going through this API (seed, import) has no audit rows: the history stays empty.
        dto.History = await History(area.AreaId, ct);
        SetCreated(dto);
        return dto;
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private async Task<Area> Find(string idOrCode, CancellationToken ct) =>
        await repository.FindAsync(idOrCode, ct) ?? throw NotFound($"Không tìm thấy khu vực với mã hoặc ID '{idOrCode}'.");

    // 0 means the client did not send a version; anything else must match the stored one. The conflict carries the
    // stored record and its last change so the edit form can show what changed (UC-ARE-04 04.5).
    private async Task CheckVersion(Area area, int rowVersion, CancellationToken ct)
    {
        if (rowVersion <= 0 || area.RowVersion == rowVersion) return;
        var latest = await WithHistory(area, ct);
        var last = latest.History.LastOrDefault();
        throw new BusinessException("CONFLICT", 409, new
        {
            message = "Dữ liệu khu vực đã bị thay đổi bởi người khác. Vui lòng tải lại trang.",
            latest,
            updatedBy = last?.By,
            updatedAt = last?.At,
        });
    }

    // ARE-02: the name is unique among the areas directly under the same parent.
    private async Task CheckName(Guid? parentId, string name, Guid? except, CancellationToken ct)
    {
        if (await repository.FindByNameAsync(parentId, name, except, ct) is not { } same) return;
        throw new BusinessException("DUPLICATE_NAME", 400, new
        {
            message = $"Tên khu vực '{name}' đã tồn tại trong cùng khu vực cha.",
            existing = Ref(same),
            parent = same.ParentArea is { } parent ? Ref(parent) : null,
        });
    }

    /// <summary>Reason is one of the FE ParentRejection values: NOT_FOUND, SELF, DESCENDANT, MAX_LEVEL, SUBTREE_TOO_DEEP.</summary>
    private static BusinessException InvalidParent(string reason, string message) => new("INVALID_PARENT", 400, new { message, reason });

    private static object Ref(Area area) => new { code = area.AreaCode, name = area.AreaName };

    private static BusinessException Rule(string code, string message) => new(code, 400, new { message });

    private static BusinessException NotFound(string message) => new("NOT_FOUND", 404, new { message });
}
