using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-01 – Lập bảng giá dự thảo.</summary>
public sealed class PriceListService(IPriceListRepository repository, IAppendixEffectivity effectivity, TimeProvider time)
{
    public static readonly string[] Units = ["container", "tấn", "chuyến", "ngày lưu kho"];
    private static readonly PriceListStatus[] Unapproved = [PriceListStatus.Draft, PriceListStatus.Submitted, PriceListStatus.UnderReview,
        PriceListStatus.RevisionRequested, PriceListStatus.Rejected];
    private static readonly PriceListStatus[] Decided = [PriceListStatus.Approved, PriceListStatus.Effective];
    private static readonly string[] AllowedContract = ["Approved", "Signed", "Active"];

    private static void Require(Actor actor) { if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403); }

    private async Task<PriceContract> Eligible(Actor actor, string contractCode, CancellationToken ct)
    {
        var contract = await repository.FindContractAsync(actor, contractCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        // E1: checked at step 2 and again when saving.
        if (contract.CustomerSuspended) throw new BusinessException("CUSTOMER_SUSPENDED", 409, new { message = "Khách hàng đang bị tạm ngưng." });
        if (!AllowedContract.Contains(contract.Status))
            throw new BusinessException("CONTRACT_STATUS", 409, new { message = "Hợp đồng phải ở trạng thái Đã duyệt, Đã ký hoặc Có hiệu lực mới lập được bảng giá.", status = contract.Status });
        return contract;
    }

    /// <summary>Steps 2–5: contract, services/areas of the contract, and price lists of the same contract to review before creating.</summary>
    public async Task<object> Options(Actor actor, string contractCode, CancellationToken ct)
    {
        Require(actor);
        var contract = await Eligible(actor, contractCode, ct);
        var end = await effectivity.EffectiveEndAsync(contract.Id, ContractCalendar.Today(time), ct);
        var items = await repository.ContractItemsAsync(contract.Id, ct);
        var lists = await repository.LiveListsAsync(contract.Id, ct);
        return new
        {
            contract = new { contract.Code, contract.Title, contract.CustomerCode, contract.CustomerName, contract.Status, contract.StartDate, endDate = end },
            units = Units,
            items = items.Where(i => !i.RequiresArea || i.AreaActive),
            existingPriceLists = lists.Select(l => new { l.Code, status = l.Status.ToString(), l.VersionNo, l.EffectiveFrom, l.EffectiveTo, lineCount = l.Lines.Count })
        };
    }

    public async Task<object> Get(Actor actor, string code, CancellationToken ct)
    {
        if (!actor.CanViewContracts) throw new BusinessException("FORBIDDEN", 403);
        return Detail(await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404));
    }

    public async Task<object> Create(Actor actor, string contractCode, CreatePriceList request, CancellationToken ct)
    {
        Require(actor);
        var contract = await Eligible(actor, contractCode, ct);
        var items = await repository.ContractItemsAsync(contract.Id, ct);
        var errors = new Dictionary<string, string>();
        var (from, to, lines) = Validate(request.EffectiveFrom, request.EffectiveTo, request.Lines, items, errors);
        var end = await effectivity.EffectiveEndAsync(contract.Id, ContractCalendar.Today(time), ct);
        if (from is DateOnly f && to is DateOnly t && f <= t && (f < contract.StartDate || t > end))
            errors["effectiveTo"] = $"Thời gian hiệu lực phải nằm trong thời hạn hợp đồng ({contract.StartDate:yyyy-MM-dd} – {end:yyyy-MM-dd}).";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var start = from!.Value;
        var finish = to!.Value;
        var code = await repository.CreateDraftAsync(actor, contract.Id, start, finish, lines, async () =>
        {
            // Re-check the conditions that may change between steps 2 and 8.
            await Eligible(actor, contractCode, ct);
            await CheckExisting(contract.Id, start, finish, lines, new HashSet<Guid>(), ct);
        }, ct);
        return Detail(await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404));
    }

    /// <summary>Saves the edited content and returns whether the customer must be sent the list again.</summary>
    public async Task<bool> Update(Actor actor, string code, UpdatePriceList request, CancellationToken ct, bool completing = false)
    {
        Require(actor);
        var p = await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (p.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người phụ trách bảng giá được chỉnh sửa." });
        RequireUnapproved(p);
        if (request.BaseVersion != p.Version) throw new BusinessException("PRICE_LIST_CHANGED", 409);

        var contract = await Eligible(actor, p.ContractCode, ct);
        var items = await repository.ContractItemsAsync(contract.Id, ct);
        var errors = new Dictionary<string, string>();
        var (from, to, lines) = Validate(request.EffectiveFrom, request.EffectiveTo, request.Lines, items, errors);
        var reason = completing ? "Hoàn thiện bản nháp" : (request.Reason ?? "").Trim();
        if (reason.Length == 0) errors["reason"] = "Nhập lý do điều chỉnh.";
        else if (reason.Length > 2000) errors["reason"] = "Lý do điều chỉnh tối đa 2000 ký tự.";

        if (from is DateOnly f && to is DateOnly t && f <= t)
        {
            if (p.ParentId is Guid parent)
            {
                var range = await repository.VersionDateRangeAsync(parent, f, p.AppendixId, ct);
                if (range is not { } r) errors["effectiveTo"] = "Không xác định được thời gian hiệu lực hợp lệ cho phiên bản này.";
                else if (f < r.Earliest || t > r.End)
                    errors["effectiveTo"] = $"Thời gian hiệu lực phải nằm trong khoảng {r.Earliest:yyyy-MM-dd} – {r.End:yyyy-MM-dd}.";
            }
            else
            {
                var end = await effectivity.EffectiveEndAsync(contract.Id, ContractCalendar.Today(time), ct);
                if (f < contract.StartDate || t > end)
                    errors["effectiveTo"] = $"Thời gian hiệu lực phải nằm trong thời hạn hợp đồng ({contract.StartDate:yyyy-MM-dd} – {end:yyyy-MM-dd}).";
            }
        }
        if (p.ParentId != null && lines.Count == request.Lines.Count &&
            !lines.Select(l => (l.Item.ServiceId, l.Item.AreaId)).ToHashSet().SetEquals(p.Lines.Select(l => (l.ServiceId, l.AreaId))))
            errors["lines"] = "Phạm vi áp dụng của phiên bản mới không được thay đổi.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var start = from!.Value;
        var finish = to!.Value;
        var unchanged = start == p.EffectiveFrom && finish == p.EffectiveTo &&
            lines.Select(l => (l.Item.ServiceId, l.Item.AreaId, (string?)l.Unit, (decimal?)l.UnitPrice, l.TaxRate)).ToHashSet()
                .SetEquals(p.Lines.Select(l => (l.ServiceId, l.AreaId, l.Unit, l.UnitPrice, l.TaxRate)));
        if (unchanged && !completing) throw new BusinessException("NO_CHANGES", 422, new { message = "Không có nội dung cần cập nhật." });

        // The list itself and the versions it would replace never count as conflicts.
        var live = (await repository.LiveListsAsync(contract.Id, ct)).ToDictionary(l => l.Id);
        var exclude = new HashSet<Guid> { p.Id };
        for (var id = p.ParentId; id is Guid next && live.TryGetValue(next, out var ancestor) && exclude.Add(next); id = ancestor.ParentId) { }

        await repository.UpdateDraftAsync(actor, p.Id, p.Version, start, finish, lines, reason, async () =>
        {
            await Eligible(actor, p.ContractCode, ct);
            await CheckExisting(contract.Id, start, finish, lines, exclude, ct);
        }, ct);
        return (await repository.ActivityAsync([p.Id], ct)).Sends.Any(s => s.Version == p.Version);
    }

    /// <summary>Autosaves what the user has entered so far; missing or invalid fields are stored empty.</summary>
    public async Task<object> Autosave(Actor actor, string contractCode, AutosavePriceList request, CancellationToken ct)
    {
        Require(actor);
        var contract = await Eligible(actor, contractCode, ct);
        var items = await repository.ContractItemsAsync(contract.Id, ct);
        var from = DateOnly.TryParseExact(request.EffectiveFrom, "yyyy-MM-dd", out var f) ? f : (DateOnly?)null;
        var to = DateOnly.TryParseExact(request.EffectiveTo, "yyyy-MM-dd", out var t) ? t : (DateOnly?)null;
        if (from > to) to = null;

        var lines = new List<WorkingPriceLine>();
        var seen = new HashSet<(Guid, Guid?)>();
        foreach (var line in request.Lines ?? [])
        {
            var item = items.FirstOrDefault(x => x.ServiceId == line.ServiceId && x.AreaId == line.AreaId);
            if (item == null || !seen.Add((item.ServiceId, item.AreaId))) continue;
            var unit = Units.FirstOrDefault(u => u.Equals(line.Unit?.Trim(), StringComparison.OrdinalIgnoreCase));
            decimal? price = line.UnitPrice is > 0 and < 1_000_000_000_000_000m && decimal.Round(line.UnitPrice, 2) == line.UnitPrice ? line.UnitPrice : null;
            var tax = line.TaxRate is >= 0 and <= 100 && decimal.Round(line.TaxRate, 2) == line.TaxRate ? line.TaxRate : 0;
            lines.Add(new WorkingPriceLine(item, unit, price, tax));
        }
        var (code, version) = await repository.SaveWorkingDraftAsync(actor, contract.Id, request.Code, request.BaseVersion, from, to, lines, ct);
        return new { code, version };
    }

    /// <summary>The user's latest price list draft that is still incomplete, for restoring the form.</summary>
    public async Task<object?> IncompleteDraft(Actor actor, CancellationToken ct)
    {
        Require(actor);
        var p = await repository.FindIncompleteDraftAsync(actor, ct);
        return p == null ? null : new
        {
            p.Code, p.Version, p.ContractCode, p.CustomerCode, p.EffectiveFrom, p.EffectiveTo, savedAt = p.UpdatedAt,
            lines = p.Lines.Select(l => new { l.ServiceId, l.AreaId, l.Unit, l.UnitPrice, l.TaxRate })
        };
    }

    public Task DiscardDraft(Actor actor, string code, CancellationToken ct)
    {
        Require(actor);
        return repository.DeleteDraftAsync(actor, code, ct);
    }

    /// <summary>Cancels an unapproved list and returns whether a notice to the customer was queued.</summary>
    public async Task<bool> Cancel(Actor actor, string code, CancelPriceList request, CancellationToken ct)
    {
        Require(actor);
        var p = await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (p.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người phụ trách bảng giá được hủy bảng giá." });
        RequireUnapproved(p);
        var reason = (request.Reason ?? "").Trim();
        if (reason.Length == 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["reason"] = "Nhập lý do hủy." } });
        if (reason.Length > 2000) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["reason"] = "Lý do hủy tối đa 2000 ký tự." } });
        if (request.BaseVersion != p.Version) throw new BusinessException("PRICE_LIST_CHANGED", 409);
        return await repository.CancelAsync(actor, p.Id, p.Version, reason, ct);
    }

    private static void RequireUnapproved(PriceListView p)
    {
        switch (p.Status)
        {
            case PriceListStatus.Submitted or PriceListStatus.UnderReview:
                throw new BusinessException("PRICE_LIST_PENDING_APPROVAL", 409, new { status = p.Status.ToString(), message = "Bảng giá đang chờ duyệt: rút hồ sơ trình duyệt hoặc chờ kết quả duyệt." });
            case PriceListStatus.Approved or PriceListStatus.Effective:
                throw new BusinessException("PRICE_LIST_DECIDED", 409, new { status = p.Status.ToString(), message = "Bảng giá đã duyệt: tạo phiên bản mới để thay đổi giá." });
            case PriceListStatus.Superseded or PriceListStatus.Expired or PriceListStatus.Cancelled:
                throw new BusinessException("PRICE_LIST_CLOSED", 409, new { status = p.Status.ToString(), message = "Bảng giá đã kết thúc: lập bảng giá mới cho giai đoạn tiếp theo." });
        }
    }

    /// <summary>Parses the period and checks each line against the contract items; the contract-term check is left to the caller.</summary>
    private static (DateOnly? From, DateOnly? To, List<NewPriceLine> Lines) Validate(string? effectiveFrom, string? effectiveTo,
        List<PriceLineInput>? input, IReadOnlyList<PriceContractItem> items, Dictionary<string, string> errors)
    {
        var from = ParseDate(effectiveFrom, "effectiveFrom", errors);
        var to = ParseDate(effectiveTo, "effectiveTo", errors);
        if (from > to) errors["effectiveFrom"] = "Ngày bắt đầu không được sau ngày kết thúc.";

        var lines = new List<NewPriceLine>();
        if (input is not { Count: > 0 }) errors["lines"] = "Chưa xác định phạm vi áp dụng: chọn ít nhất một dịch vụ.";
        else
        {
            var seen = new HashSet<(Guid, Guid?)>();
            for (var i = 0; i < input.Count; i++)
            {
                var line = input[i];
                var key = $"lines[{i}]";
                var ofService = items.Where(x => x.ServiceId == line.ServiceId).ToList();
                if (line.ServiceId == Guid.Empty) { errors[key] = "Chưa chọn loại dịch vụ."; continue; }
                if (ofService.Count == 0) { errors[key] = "Dịch vụ không thuộc hợp đồng."; continue; }
                if (ofService[0].RequiresArea && line.AreaId == null) { errors[key] = "Chưa chọn khu vực thực hiện."; continue; }
                var item = ofService.FirstOrDefault(x => x.AreaId == line.AreaId);
                if (item == null) { errors[key] = "Khu vực không thuộc khu vực thực hiện của hợp đồng."; continue; }
                if (item.RequiresArea && !item.AreaActive) { errors[key] = "Khu vực thực hiện không còn Hoạt động."; continue; }
                if (!seen.Add((line.ServiceId, line.AreaId))) { errors[key] = $"{item.ServiceCode} trùng dòng giá: mỗi loại dịch vụ chỉ có một đơn giá."; continue; }
                var unit = Units.FirstOrDefault(u => u.Equals(line.Unit?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (unit == null) { errors[key] = $"Đơn vị tính phải là một trong: {string.Join(", ", Units)}."; continue; }
                if (line.UnitPrice <= 0 || line.UnitPrice >= 1_000_000_000_000_000m || decimal.Round(line.UnitPrice, 2) != line.UnitPrice)
                { errors[key] = "Chưa nhập đơn giá hợp lệ (lớn hơn 0)."; continue; }
                if (line.TaxRate is < 0 or > 100 || decimal.Round(line.TaxRate, 2) != line.TaxRate) { errors[key] = "Thuế suất phải từ 0 đến 100."; continue; }
                lines.Add(new NewPriceLine(item, unit, line.UnitPrice, line.TaxRate));
            }
        }
        return (from, to, lines);
    }

    private async Task CheckExisting(Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, IReadOnlySet<Guid> exclude, CancellationToken ct)
    {
        var wanted = lines.Select(l => (l.Item.ServiceId, l.Item.AreaId)).ToHashSet();
        bool Shares(PriceListView l) => l.Lines.Any(x => wanted.Contains((x.ServiceId, x.AreaId)));
        var live = (await repository.LiveListsAsync(contractId, ct)).Where(l => !exclude.Contains(l.Id)).ToList();

        // A1: an unapproved list of the same object is continued instead of creating another one.
        if (live.FirstOrDefault(l => Unapproved.Contains(l.Status) && Shares(l)) is { } open)
            throw new BusinessException("PRICE_LIST_EXISTS", 409, new { priceListCode = open.Code, status = open.Status.ToString(), message = "Đã có bảng giá chưa được duyệt cùng đối tượng; tiếp tục xử lý bảng giá đó." });

        // A2: overlap with an Approved/Effective list.
        var overlaps = live.Where(l => Decided.Contains(l.Status) && l.EffectiveFrom <= to && from <= l.EffectiveTo && Shares(l)).ToList();
        if (overlaps.Count == 0) return;
        var same = overlaps.FirstOrDefault(l => l.Lines.Select(x => (x.ServiceId, x.AreaId)).ToHashSet().SetEquals(wanted));
        if (same != null)
            throw new BusinessException("USE_NEW_VERSION", 409, new { priceListCode = same.Code, status = same.Status.ToString(), from = same.EffectiveFrom, to = same.EffectiveTo, scope = same.Lines.Select(x => x.ServiceName).Distinct(), next = "SYS-PRC-13", message = "Đây là thay đổi giá; hãy tạo phiên bản mới của bảng giá đã có." });
        var conflicts = overlaps.SelectMany(l => l.Lines.Where(x => wanted.Contains((x.ServiceId, x.AreaId)))
            .Select(x => new { priceListCode = l.Code, status = l.Status.ToString(), service = x.ServiceName, area = x.AreaName, from = l.EffectiveFrom, to = l.EffectiveTo })).ToList();
        throw new BusinessException("PRICE_OVERLAP", 409, new { conflicts });
    }

    private static DateOnly? ParseDate(string? value, string field, Dictionary<string, string> errors)
    {
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", out var date)) return date;
        errors[field] = "Nhập ngày theo định dạng yyyy-MM-dd.";
        return null;
    }

    private static object Detail(PriceListView p) => new
    {
        priceList = new
        {
            p.Id, p.Code, p.ContractCode, p.ContractTitle, p.ContractStart, p.ContractEnd, p.CustomerCode, p.CustomerName, p.VersionNo, status = p.Status.ToString(), p.EffectiveFrom, p.EffectiveTo,
            createdBy = p.CreatedByName, p.CreatedAt,
            lines = p.Lines.Select(l => new { l.ServiceId, l.ServiceName, l.AreaId, l.AreaName, l.Unit, l.UnitPrice, l.TaxRate })
        }
    };
}
