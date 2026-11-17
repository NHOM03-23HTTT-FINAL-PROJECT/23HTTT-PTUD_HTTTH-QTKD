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
public sealed class AreasService(IAreaRepository repository, TimeProvider clock)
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

    public async Task<AreaDto> CreateAreaAsync(Actor actor, string? ip, CreateAreaDto dto, CancellationToken ct)
    {
        var code = AreaValidator.Code(dto.AreaCode) ?? $"KV-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        AreaValidator.Technical(dto.AreaName, dto.AreaType, dto.AreaM2, dto.Capacity);
        var name = dto.AreaName.Trim();

        if (await repository.FindAsync(code, ct) is { } sameCode)
            throw new BusinessException("DUPLICATE_CODE", 400, new { message = $"Mã khu vực '{code}' đã tồn tại trong hệ thống.", existing = Ref(sameCode) });

        // The parent is named by id, or by code when the client only knows the code.
        var parentKey = dto.ParentAreaId?.ToString() ?? (string.IsNullOrWhiteSpace(dto.ParentCode) ? null : dto.ParentCode.Trim());
        Area? parent = null;
        if (parentKey is not null)
        {
            parent = await repository.FindAsync(parentKey, ct)
                ?? throw InvalidParent("NOT_FOUND", "Khu vực cấp cha được chọn không tồn tại.");
            if (parent.Level >= MaxLevel)
                throw InvalidParent("MAX_LEVEL", "Cây phân cấp khu vực tối đa chỉ cho phép 3 cấp (Cảng -> Bãi/Kho -> Block/Phân khu).");
        }
        await CheckName(parent?.AreaId, name, null, ct);

        var level = parent is null ? 1 : parent.Level + 1;
        var path = parent is null ? $"/{code}" : $"{parent.HierarchyPath}/{code}";

        var area = new Area
        {
            AreaId = Guid.NewGuid(),
            AreaCode = code,
            AreaName = name,
            AreaType = dto.AreaType.Trim(),
            ParentAreaId = parent?.AreaId,
            Level = level,
            HierarchyPath = path,
            Coordinates = dto.Coordinates,
            AreaM2 = dto.AreaM2,
            Capacity = dto.Capacity,
            TechnicalDescription = dto.TechnicalDescription,
            Status = ActiveStatus.Active,
            RowVersion = 1,
        };
        repository.Add(area);
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, Created, null, nameof(ActiveStatus.Active),
            $"Tạo mới khu vực {code} - {name}"), ct);

        return await WithHistory(area, ct);
    }

    public async Task<AreaDto> UpdateAreaAsync(Actor actor, string? ip, string idOrCode, UpdateAreaDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        await CheckVersion(area, dto.RowVersion, ct);
        AreaValidator.Technical(dto.AreaName, dto.AreaType, dto.AreaM2, dto.Capacity);
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.Reason), message = "Vui lòng nhập lý do cập nhật." });
        var name = dto.AreaName.Trim();
        await CheckName(area.ParentAreaId, name, area.AreaId, ct);

        // ARE-07: the code can change only while no price list, contract or output period references the area.
        var code = AreaValidator.Code(dto.AreaCode) ?? area.AreaCode;
        var codeChanged = !string.Equals(code, area.AreaCode, StringComparison.Ordinal);
        if (codeChanged)
        {
            var references = await repository.ReferencesAsync(area.AreaId, ct);
            if (references.Any)
                throw new BusinessException("CODE_LOCKED", 409, new
                {
                    message = $"Mã khu vực {area.AreaCode} đã có tham chiếu trong bảng giá, hợp đồng hoặc sản lượng nên không thể đổi (ARE-07).",
                    references = new { priceLists = references.PriceLists, contracts = references.Contracts, outputPeriods = references.OutputPeriods },
                });
            if (await repository.FindAsync(code, ct) is { } sameCode && sameCode.AreaId != area.AreaId)
                throw new BusinessException("DUPLICATE_CODE", 400, new { message = $"Mã khu vực '{code}' đã tồn tại trong hệ thống.", existing = Ref(sameCode) });

            // The code is the last segment of the path, so this area and every area below it get the new path.
            var oldPath = area.HierarchyPath;
            var newPath = oldPath[..(oldPath.LastIndexOf('/') + 1)] + code;
            foreach (var sub in Descendants(area.AreaId, await repository.ListAllAsync(ct)))
            {
                sub.HierarchyPath = newPath + sub.HierarchyPath[oldPath.Length..];
                sub.RowVersion++;
            }
            area.AreaCode = code;
            area.HierarchyPath = newPath;
        }

        area.AreaName = name;
        area.AreaType = dto.AreaType.Trim();
        area.Coordinates = dto.Coordinates;
        area.AreaM2 = dto.AreaM2;
        area.Capacity = dto.Capacity;
        area.TechnicalDescription = dto.TechnicalDescription;
        area.RowVersion++;
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, Updated, null, null, dto.Reason.Trim()), ct);

        return await WithHistory(area, ct);
    }

    public async Task<AreaDto> ChangeParentAsync(Actor actor, string? ip, string idOrCode, ChangeAreaParentDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        await CheckVersion(area, dto.RowVersion, ct);

        var all = await repository.ListAllAsync(ct);
        var targetParentId = dto.NewParentAreaId;
        // A parent code that matches nothing is an error, not a move to level 1.
        if (targetParentId is null && !string.IsNullOrWhiteSpace(dto.NewParentCode))
            targetParentId = all.FirstOrDefault(a => string.Equals(a.AreaCode, dto.NewParentCode.Trim(), StringComparison.OrdinalIgnoreCase))?.AreaId
                ?? throw InvalidParent("NOT_FOUND", "Khu vực cha mới không tồn tại.");

        if (area.ParentAreaId == targetParentId)
            return ToDto(area);
        if (targetParentId == area.AreaId)
            throw InvalidParent("SELF", "Không thể chọn chính khu vực này làm khu vực cha.");

        var descendants = Descendants(area.AreaId, all);
        var subtreeDepth = descendants.Count > 0 ? descendants.Max(s => s.Level - area.Level) : 0;
        int newLevel;
        string newPath;
        if (targetParentId is { } parentId)
        {
            var parent = all.FirstOrDefault(a => a.AreaId == parentId) ?? throw InvalidParent("NOT_FOUND", "Khu vực cha mới không tồn tại.");
            if (descendants.Any(s => s.AreaId == parent.AreaId))
                throw InvalidParent("DESCENDANT", "Không thể chọn khu vực con cháu làm khu vực cha (phát hiện vòng lặp phân cấp).");
            if (parent.Level >= MaxLevel)
                throw InvalidParent("MAX_LEVEL", "Khu vực cha đã ở cấp 3, không thể có phân khu con.");
            if (parent.Level + 1 + subtreeDepth > MaxLevel)
                throw InvalidParent("SUBTREE_TOO_DEEP", "Việc điều chuyển làm cho các phân khu con vượt quá độ sâu tối đa 3 cấp.");
            newLevel = parent.Level + 1;
            newPath = $"{parent.HierarchyPath}/{area.AreaCode}";
        }
        else
        {
            if (1 + subtreeDepth > MaxLevel)
                throw InvalidParent("SUBTREE_TOO_DEEP", "Việc điều chuyển làm cho các phân khu con vượt quá độ sâu tối đa 3 cấp.");
            newLevel = 1;
            newPath = $"/{area.AreaCode}";
        }
        // ARE-02 under the new parent as well.
        await CheckName(targetParentId, area.AreaName, area.AreaId, ct);

        var oldPath = area.HierarchyPath;
        var levelDelta = newLevel - area.Level;
        area.ParentAreaId = targetParentId;
        area.Level = newLevel;
        area.HierarchyPath = newPath;
        area.RowVersion++;
        foreach (var sub in descendants)
        {
            sub.Level += levelDelta;
            sub.HierarchyPath = newPath + sub.HierarchyPath[oldPath.Length..];
            sub.RowVersion++;
        }
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, ParentChanged, null, null,
            $"Điều chuyển khu vực cấp cha từ '{oldPath}' sang '{newPath}'"), ct);

        return await WithHistory(area, ct);
    }

    public async Task<AreaDto> ChangeStatusAsync(Actor actor, string? ip, string idOrCode, ChangeAreaStatusDto dto, CancellationToken ct)
    {
        var area = await Find(idOrCode, ct);
        await CheckVersion(area, dto.RowVersion, ct);
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BusinessException("VALIDATION", 400, new { field = nameof(dto.Reason), message = "Vui lòng nhập lý do thay đổi trạng thái." });
        if (area.Status == dto.Status)
            throw Rule("SAME_STATUS", "Khu vực đã ở trạng thái này.");

        var all = await repository.ListAllAsync(ct);
        // ARE-06: an area can only be reopened while every area above it is active.
        if (dto.Status == ActiveStatus.Active)
        {
            for (var parentId = area.ParentAreaId; parentId is not null;)
            {
                var parent = all.First(a => a.AreaId == parentId);
                if (parent.Status == ActiveStatus.Suspended)
                    throw new BusinessException("PARENT_SUSPENDED", 400, new
                    {
                        message = $"Khu vực cấp trên {parent.AreaCode} đang tạm ngưng. Mở lại khu vực cấp trên trước.",
                        parent = Ref(parent),
                    });
                parentId = parent.ParentAreaId;
            }
        }

        var oldStatus = area.Status;
        area.Status = dto.Status;
        area.RowVersion++;
        // Suspending a parent suspends the whole branch below it (ARE-06).
        if (dto.Status == ActiveStatus.Suspended)
        {
            foreach (var sub in Descendants(area.AreaId, all))
            {
                sub.Status = ActiveStatus.Suspended;
                sub.RowVersion++;
            }
        }
        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, StatusChanged, oldStatus.ToString(), dto.Status.ToString(),
            dto.Reason.Trim()), ct);

        return await WithHistory(area, ct);
    }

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

    /// <summary>What locks the area code (ARE-07): price lists, contracts and output periods referencing the area.</summary>
    public async Task<AreaReferencesDto> GetReferencesAsync(string idOrCode, CancellationToken ct)
    {
        var references = await repository.ReferencesAsync((await Find(idOrCode, ct)).AreaId, ct);
        return new AreaReferencesDto { PriceLists = references.PriceLists, Contracts = references.Contracts, OutputPeriods = references.OutputPeriods };
    }

    /// <summary>Empty when the area does not exist.</summary>
    public async Task<List<AreaPriceListDto>> GetPriceListsAsync(string idOrCode, CancellationToken ct)
    {
        if (await repository.FindAsync(idOrCode, ct) is not { } area) return [];
        return (await repository.PriceListsAsync(area.AreaId, ct)).Select(p => new AreaPriceListDto
        {
            Code = $"BG-{p.Version:D3}-{p.PriceListId.ToString()[..4].ToUpper()}",
            Customer = p.CustomerName ?? "Khách hàng",
            Contract = p.ContractTitle ?? "Hợp đồng dịch vụ",
            Services = p.ServiceNames ?? "Dịch vụ cảng",
            From = p.EffectiveFrom.ToString("yyyy-MM-dd"),
            To = p.EffectiveTo.ToString("yyyy-MM-dd"),
            Status = p.Effective ? "active" : "approved",
        }).ToList();
    }

    /// <summary>Empty when the area does not exist. Volume figures are placeholders until the output module exists.</summary>
    public async Task<AreaContractsDto> GetContractsAsync(string idOrCode, CancellationToken ct)
    {
        var result = new AreaContractsDto();
        if (await repository.FindAsync(idOrCode, ct) is not { } area) return result;

        result.Items = (await repository.ContractsAsync(area.AreaId, ct)).Select(c => new AreaContractItemDto
        {
            Code = c.Title,
            Customer = c.CustomerName ?? "Khách hàng",
            From = c.StartDate.ToString("yyyy-MM-dd"),
            To = c.EndDate.ToString("yyyy-MM-dd"),
            Volume = 0,
            VolumeUnit = "container",
        }).ToList();
        if (result.Items.Count > 0)
            result.Output = new AreaOutputSummaryDto { Period = Now.ToString("MM/yyyy"), Lifts = 0, StorageTeuDays = 0 };
        return result;
    }

    public async Task<AreaDashboardDto> GetDashboardAsync(CancellationToken ct)
    {
        var all = await repository.ListAllAsync(ct);
        var level1 = all.Where(a => a.Level == 1).ToList();
        var now = Now;
        var suspendedAreas = new List<SuspendedAreaDashboardDto>();
        foreach (var area in all.Where(a => a.Status == ActiveStatus.Suspended))
        {
            var statusChange = (await repository.HistoryAsync(area.AreaId, ct))
                .LastOrDefault(row => CurrentAction(row.Action) == StatusChanged
                    && string.Equals(row.StatusAfter, nameof(ActiveStatus.Suspended), StringComparison.OrdinalIgnoreCase));
            suspendedAreas.Add(new SuspendedAreaDashboardDto
            {
                Area = ToDto(area),
                Reason = statusChange?.Note,
                ChangedBy = statusChange?.ActorName,
                ChangedAt = statusChange?.ActedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            });
        }
        return new AreaDashboardDto
        {
            TotalAreas = all.Count,
            ActiveCount = all.Count(a => a.Status == ActiveStatus.Active),
            SuspendedCount = all.Count(a => a.Status == ActiveStatus.Suspended),
            Level1Count = level1.Count,
            Level1Names = level1.Select(a => a.AreaName).Take(3).ToList(),
            Level2Count = all.Count(a => a.Level == 2),
            Level3Count = all.Count(a => a.Level == 3),
            IncompleteCount = all.Count(a => a.AreaM2 <= 0 || a.Capacity <= 0),
            IncompleteAreas = all.Where(a => a.AreaM2 <= 0 || a.Capacity <= 0)
                .OrderBy(a => a.AreaCode).Take(5).Select(ToDto).ToList(),
            UnassignedAreas = all.Where(a => a.Status == ActiveStatus.Active
                    && !a.AreaAssignments.Any(assignment => assignment.FromDate <= now
                        && (assignment.ToDate == null || assignment.ToDate > now)))
                .OrderBy(a => a.AreaCode).Take(5).Select(ToDto).ToList(),
            SuspendedAreas = suspendedAreas
                .OrderByDescending(area => area.ChangedAt)
                .ThenBy(area => area.Area.AreaCode)
                .ToList(),
            // RowVersion is the available change-order signal on Area; code is only the deterministic tie-breaker.
            RecentAreas = all.OrderByDescending(a => a.RowVersion).ThenByDescending(a => a.AreaCode)
                .Take(5).Select(ToDto).ToList(),
            AreaTree = Tree(all),
        };
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static bool IsOperationsStaff(UserRole role) => role is UserRole.OperationsStaff or UserRole.OperationsManager;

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

    private async Task<AreaDto> WithHistory(Area area, CancellationToken ct)
    {
        var dto = ToDto(area);
        dto.History = await History(area.AreaId, ct);
        SetCreated(dto);
        return dto;
    }

    private static void SetCreated(AreaDto dto)
    {
        var created = dto.History.FirstOrDefault(h => h.Kind == "create");
        dto.CreatedAt = created?.At;
        dto.CreatedBy = created?.By;
        dto.CreatedByTitle = created?.ByTitle;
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
