using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-01 – Lập bảng giá dự thảo.</summary>
public sealed class PriceListService(IPriceListRepository repository, IAppendixEffectivity effectivity, TimeProvider time,
    IDocumentDraftRepository? drafts = null)
{
    private static readonly PriceListStatus[] Unapproved = [PriceListStatus.Draft, PriceListStatus.Submitted, PriceListStatus.UnderReview,
        PriceListStatus.RevisionRequested, PriceListStatus.Rejected];
    private static readonly PriceListStatus[] Decided = [PriceListStatus.Approved, PriceListStatus.Effective];
    private static readonly string[] AllowedContract = ["Draft", "RevisionRequested", "Approved", "Signed", "Active"];

    private static void Require(Actor actor) { if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403); }

    private async Task<PriceContract> Eligible(Actor actor, string contractCode, CancellationToken ct)
    {
        var contract = await repository.FindContractAsync(actor, contractCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        // E1: checked at step 2 and again when saving.
        if (contract.CustomerSuspended) throw new BusinessException("CUSTOMER_SUSPENDED", 409, new { message = "Khách hàng đang bị tạm ngưng." });
        if (!AllowedContract.Contains(contract.Status))
            throw new BusinessException("CONTRACT_STATUS", 409, new { message = "Chỉ lập bảng giá khi hợp đồng là Nháp, Yêu cầu chỉnh sửa, Đã duyệt, Đã ký hoặc Có hiệu lực.", status = contract.Status });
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
            items = items.DistinctBy(i => i.ServiceId).Select(WithoutArea),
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
        var (from, to, lines) = Validate(request.EffectiveFrom, request.EffectiveTo, request.Lines, items, [], errors);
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
            // Runs inside the create transaction, so the draft stays when the save fails.
            if (drafts is not null && !request.PreserveFormDraft)
                await drafts.DeleteAsync(actor.Id, DraftKeys.PriceListNew, ct);
        }, ct);
        return Detail(await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404));
    }

    private async Task<(PriceAppendix Appendix, PriceContract Contract)> EligibleAppendix(Actor actor, string code, CancellationToken ct)
    {
        Require(actor);
        var appendix = await repository.FindAppendixAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (appendix.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403);
        if (appendix.Status is not ("Draft" or "RevisionRequested"))
            throw new BusinessException("APPENDIX_STATUS", 409, new { message = "Chỉ lập bảng giá khi phụ lục là Nháp hoặc Yêu cầu chỉnh sửa.", status = appendix.Status });
        return (appendix, await Eligible(actor, appendix.ParentCode, ct));
    }

    private static IEnumerable<PriceListView> LatestDecided(IReadOnlyList<PriceListView> live) =>
        live.Where(l => Decided.Contains(l.Status) && !live.Any(child => child.ParentId == l.Id));

    private static PriceContractItem WithoutArea(PriceContractItem item) => item with { AreaId = null, AreaCode = null, AreaName = null, AreaActive = true };

    /// <summary>True when one line prices the same work as the other; a line without an area prices its service everywhere.</summary>
    private static bool Overlaps((Guid Service, Guid? Area) a, (Guid Service, Guid? Area) b) =>
        a.Service == b.Service && (a.Area == null || b.Area == null || a.Area == b.Area);

    /// <summary>The source lines the appendix keeps, and the added services they do not price yet.</summary>
    private static (List<PriceListLineView> Carried, List<PriceAppendixChange> Additions) AppendixScope(PriceListView source, PriceAppendix appendix,
        IReadOnlyList<PriceContractItem> items)
    {
        var removed = appendix.Changes.Where(c => c.Operation == "remove").Select(c => (c.ServiceId, c.AreaId)).ToHashSet();
        bool Dropped(PriceListLineView line) => line.AreaId != null
            ? removed.Contains((line.ServiceId, line.AreaId))
            : removed.Any(r => r.ServiceId == line.ServiceId) && !items.Any(i => i.ServiceId == line.ServiceId && !removed.Contains((i.ServiceId, i.AreaId)));
        var carried = source.Lines.Where(l => !Dropped(l)).ToList();
        var additions = appendix.Changes.Where(c => c.Operation == "add" && !carried.Any(l => l.ServiceId == c.ServiceId && l.AreaId == null))
            .DistinctBy(c => c.ServiceId).ToList();
        return (carried, additions);
    }

    /// <summary>What a price list drafted with the appendix starts from: the latest approved lists, and the services the appendix adds or removes.</summary>
    public async Task<object> AppendixOptions(Actor actor, string appendixCode, CancellationToken ct)
    {
        var (appendix, contract) = await EligibleAppendix(actor, appendixCode, ct);
        var end = await effectivity.ResolveAppendixEndAsync(contract.Id, appendix.Status, appendix.EffectiveFrom, appendix.ApplicableUntil, ct);
        var sources = LatestDecided(await repository.LiveListsAsync(contract.Id, ct)).OrderBy(l => l.Code).ToList();
        var items = (await repository.ContractItemsAsync(contract.Id, ct)).Concat(await repository.AppendixItemsAsync(contract.Id, ct)).ToList();
        return new
        {
            appendix = new { appendix.Code, appendix.Title, appendix.Status, effectiveFrom = appendix.EffectiveFrom, endDate = end },
            contract = new { contract.Code, contract.Title, contract.CustomerCode, contract.CustomerName, contract.Status, contract.StartDate, endDate = end },
            sources = sources.Select(l =>
            {
                var (carried, additions) = AppendixScope(l, appendix, items);
                return new
                {
                    l.Code, status = l.Status.ToString(), l.VersionNo, l.EffectiveFrom, l.EffectiveTo,
                    lines = carried.Select(x => new { x.ServiceId, x.ServiceName, x.AreaId, x.AreaName, x.Unit, x.UnitPrice, x.TaxRate }),
                    additions = additions.Select(c => new { c.ServiceId, c.ServiceName, c.Unit })
                };
            })
        };
    }

    /// <summary>Drafts the next version of an approved list for the appendix: the existing lines (repriced as needed) plus the services it adds.</summary>
    public async Task<object> CreateForAppendix(Actor actor, string appendixCode, CreateAppendixPriceList request, CancellationToken ct)
    {
        var (appendix, contract) = await EligibleAppendix(actor, appendixCode, ct);
        var live = await repository.LiveListsAsync(contract.Id, ct);
        var source = LatestDecided(live).FirstOrDefault(l => l.Code == request.SourceCode)
            ?? throw new BusinessException("PRICE_SOURCE_INELIGIBLE", 409, new { message = "Chọn bảng giá đã duyệt hoặc đang áp dụng mới nhất làm căn cứ." });
        var items = (await repository.ContractItemsAsync(contract.Id, ct)).Concat(await repository.AppendixItemsAsync(contract.Id, ct)).ToList();
        var errors = new Dictionary<string, string>();
        var (from, to, lines) = Validate(request.EffectiveFrom, request.EffectiveTo, request.Lines, items, source.Lines, errors);
        var (carried, additions) = AppendixScope(source, appendix, items);
        if (lines.Count == request.Lines.Count && !lines.Select(l => (l.Item.ServiceId, l.Item.AreaId)).ToHashSet()
                .SetEquals(carried.Select(l => (l.ServiceId, l.AreaId)).Concat(additions.Select(c => (c.ServiceId, (Guid?)null)))))
            errors["lines"] = "Bảng giá phải gồm các dòng giá hiện có (trừ dịch vụ bị gỡ) và dòng giá của dịch vụ phụ lục bổ sung.";
        if (from is DateOnly f && to is DateOnly t && f <= t)
            await CheckAppendixPeriod(contract, appendix, source.Id, f, t, errors, ct);
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var start = from!.Value;
        var finish = to!.Value;
        var byId = live.ToDictionary(l => l.Id);
        var exclude = new HashSet<Guid> { source.Id };
        for (var id = source.ParentId; id is Guid next && byId.TryGetValue(next, out var ancestor) && exclude.Add(next); id = ancestor.ParentId) { }
        var code = await repository.CreateAppendixDraftAsync(actor, appendix, source, start, finish, lines, async () =>
        {
            await EligibleAppendix(actor, appendixCode, ct);
            await CheckExisting(contract.Id, start, finish, lines, exclude, ct);
        }, ct);
        return Detail(await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404));
    }

    private async Task CheckAppendixPeriod(PriceContract contract, PriceAppendix appendix, Guid sourceId, DateOnly from, DateOnly to,
        Dictionary<string, string> errors, CancellationToken ct)
    {
        var end = await effectivity.ResolveAppendixEndAsync(contract.Id, appendix.Status, appendix.EffectiveFrom, appendix.ApplicableUntil, ct);
        if (from < appendix.EffectiveFrom || to > end)
            errors["effectiveTo"] = $"Thời gian hiệu lực phải nằm trong thời gian áp dụng của phụ lục ({appendix.EffectiveFrom:yyyy-MM-dd} – {end:yyyy-MM-dd}).";
        else if (await repository.VersionDateRangeAsync(sourceId, from, null, ct) is not { } range)
            errors["effectiveTo"] = "Không xác định được thời gian hiệu lực hợp lệ cho phiên bản này.";
        else if (from < range.Earliest)
            errors["effectiveFrom"] = $"Ngày bắt đầu không được trước {range.Earliest:yyyy-MM-dd} (sau kỳ đã lập bảng thanh toán và hiệu lực của bảng giá gốc).";
    }

    /// <summary>Version of a price list the actor may edit, for keeping a draft of its edit form.</summary>
    public async Task<int> EditDraftVersion(Actor actor, string code, CancellationToken ct)
    {
        Require(actor);
        var p = await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (p.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người phụ trách bảng giá được chỉnh sửa." });
        RequireUnapproved(p);
        return p.Version;
    }

    /// <summary>Saves the edited content and returns whether the customer must be sent the list again.</summary>
    public async Task<bool> Update(Actor actor, string code, UpdatePriceList request, CancellationToken ct)
    {
        Require(actor);
        var p = await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (p.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403, new { message = "Chỉ người phụ trách bảng giá được chỉnh sửa." });
        RequireUnapproved(p);
        if (request.BaseVersion != p.Version) throw new BusinessException("PRICE_LIST_CHANGED", 409);

        var contract = await Eligible(actor, p.ContractCode, ct);
        var items = await repository.ContractItemsAsync(contract.Id, ct);
        if (p.AppendixId != null) items = items.Concat(await repository.AppendixItemsAsync(contract.Id, ct)).ToList();
        var errors = new Dictionary<string, string>();
        var (from, to, lines) = Validate(request.EffectiveFrom, request.EffectiveTo, request.Lines, items, p.Lines, errors);
        var reason = (request.Reason ?? "").Trim();
        if (reason.Length == 0) errors["reason"] = "Nhập lý do điều chỉnh.";
        else if (reason.Length > 2000) errors["reason"] = "Lý do điều chỉnh tối đa 2000 ký tự.";

        if (from is DateOnly f && to is DateOnly t && f <= t)
        {
            if (p.ParentId is Guid origin && p.AppendixId is Guid appendixId && await repository.FindAppendixAsync(actor, appendixId, ct)
                is { Status: not ("Signed" or "Active" or "Expired") } drafted)
                await CheckAppendixPeriod(contract, drafted, origin, f, t, errors, ct);
            else if (p.ParentId is Guid parent)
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
            lines.Select(l => (l.Item.ServiceId, l.Item.AreaId, l.Unit, l.UnitPrice, l.TaxRate)).ToHashSet()
                .SetEquals(p.Lines.Select(l => (l.ServiceId, l.AreaId, l.Unit, l.UnitPrice, l.TaxRate)));
        if (unchanged) throw new BusinessException("NO_CHANGES", 422, new { message = "Không có nội dung cần cập nhật." });

        // The list itself and the versions it would replace never count as conflicts.
        var live = (await repository.LiveListsAsync(contract.Id, ct)).ToDictionary(l => l.Id);
        var exclude = new HashSet<Guid> { p.Id };
        for (var id = p.ParentId; id is Guid next && live.TryGetValue(next, out var ancestor) && exclude.Add(next); id = ancestor.ParentId) { }

        await repository.UpdateDraftAsync(actor, p.Id, p.Version, start, finish, lines, reason, async () =>
        {
            await Eligible(actor, p.ContractCode, ct);
            await CheckExisting(contract.Id, start, finish, lines, exclude, ct);
            // Runs inside the update transaction, so the draft stays when the save fails.
            if (drafts is not null) await drafts.DeleteAsync(actor.Id, DraftKeys.EditPriceList(code), ct);
        }, ct);
        return (await repository.ActivityAsync([p.Id], ct)).Sends.Any(s => s.Version == p.Version);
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

    /// <summary>
    /// Parses the period and checks each line against the contract items; the contract-term check is left to the caller.
    /// Lines price a service; only lines already on <paramref name="existing"/> may keep their area.
    /// </summary>
    private static (DateOnly? From, DateOnly? To, List<NewPriceLine> Lines) Validate(string? effectiveFrom, string? effectiveTo,
        List<PriceLineInput>? input, IReadOnlyList<PriceContractItem> items, IReadOnlyList<PriceListLineView> existing, Dictionary<string, string> errors)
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
                var item = line.AreaId == null ? WithoutArea(ofService[0])
                    : existing.Any(x => x.ServiceId == line.ServiceId && x.AreaId == line.AreaId) ? ofService.FirstOrDefault(x => x.AreaId == line.AreaId) : null;
                if (item == null) { errors[key] = "Bảng giá lập theo dịch vụ, không chọn khu vực."; continue; }
                if (!item.AreaActive) { errors[key] = "Khu vực thực hiện không còn Hoạt động."; continue; }
                if (!seen.Add((line.ServiceId, line.AreaId))) { errors[key] = $"{item.ServiceCode} trùng dòng giá: mỗi loại dịch vụ chỉ có một đơn giá."; continue; }
                if (line.UnitPrice <= 0 || line.UnitPrice >= 1_000_000_000_000_000m || decimal.Round(line.UnitPrice, 2) != line.UnitPrice)
                { errors[key] = "Chưa nhập đơn giá hợp lệ (lớn hơn 0)."; continue; }
                if (line.TaxRate is < 0 or > 100 || decimal.Round(line.TaxRate, 2) != line.TaxRate) { errors[key] = "Thuế suất phải từ 0 đến 100."; continue; }
                lines.Add(new NewPriceLine(item, item.DefaultUnit, line.UnitPrice, line.TaxRate));
            }
        }
        return (from, to, lines);
    }

    private async Task CheckExisting(Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, IReadOnlySet<Guid> exclude, CancellationToken ct)
    {
        var wanted = lines.Select(l => (l.Item.ServiceId, l.Item.AreaId)).ToHashSet();
        bool Priced(PriceListLineView line) => wanted.Any(w => Overlaps(w, (line.ServiceId, line.AreaId)));
        bool Shares(PriceListView l) => l.Lines.Any(Priced);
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
        var conflicts = overlaps.SelectMany(l => l.Lines.Where(Priced)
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
