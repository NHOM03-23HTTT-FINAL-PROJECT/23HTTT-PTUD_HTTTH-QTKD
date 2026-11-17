using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Writes on the area itself: create, edit, move under another parent and change status (UC-ARE-02, 04).</summary>
public sealed partial class AreasService
{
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
        var notified = 0;
        if (dto.Status == ActiveStatus.Suspended)
        {
            var branch = Descendants(area.AreaId, all).ToList();
            foreach (var sub in branch)
            {
                sub.Status = ActiveStatus.Suspended;
                sub.RowVersion++;
            }
            notified = await NotifyAffectedContracts(area, [area.AreaId, .. branch.Select(a => a.AreaId)], ct);
        }

        var audit = new AreaAuditEntry(actor.Id, ip, area.AreaId, StatusChanged, oldStatus.ToString(), dto.Status.ToString(),
            dto.Reason.Trim());
        if (notified == 0)
        {
            await repository.SaveAsync(audit, ct);
        }
        else
        {
            // SYS-CTR-14 E1: the notices share the save with the suspension, so a failed write keeps the area Active.
            try
            {
                await repository.SaveAsync(audit, ct);
            }
            catch (Exception e) when (e is not (OperationCanceledException or BusinessException))
            {
                throw new BusinessException("NOTIFICATION_FAILED", 503, new
                {
                    message = "Không gửi được thông báo cho bộ phận Kinh doanh. Việc tạm ngưng chưa được lưu, vui lòng thử lại.",
                });
            }
        }

        return await WithHistory(area, ct);
    }

    /// <summary>
    /// SYS-CTR-14: one notice per Active contract with an item in the suspended branch, to its owner or, when the owner
    /// left (A4), to the Sales Manager of its department. The key carries the area's new row version, so one suspension
    /// never notifies the same contract twice. Returns the number of queued notices.
    /// </summary>
    private async Task<int> NotifyAffectedContracts(Area area, IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
    {
        var items = await repository.ActiveContractItemsAsync(areaIds, ct);
        var since = Now.AddHours(7).ToString("dd/MM/yyyy HH:mm");
        var count = 0;
        foreach (var contract in items.GroupBy(i => i.ContractId))
        {
            var first = contract.First();
            var recipient = first.OwnerActive ? first.OwnerId : first.SalesManagerId;
            if (recipient is null) continue;

            var lines = string.Join(", ", contract.Select(i => $"{i.ServiceName} · {i.AreaCode}"));
            repository.AddContractNotification(recipient.Value, contract.Key,
                $"Khu vực {area.AreaCode} - {area.AreaName} đã tạm ngưng từ {since}. Hợp đồng {first.ContractCode} có " +
                $"{contract.Count()} hạng mục bị ảnh hưởng: {lines}. Hợp đồng vẫn giữ hiệu lực; vui lòng trao đổi với " +
                "khách hàng và lập phụ lục chuyển địa điểm nếu cần.",
                $"area-suspended:{area.AreaId:N}:{area.RowVersion}:{contract.Key:N}");
            count++;
        }
        return count;
    }
}
