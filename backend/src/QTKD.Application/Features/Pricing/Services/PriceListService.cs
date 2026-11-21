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
    private static readonly string[] AllowedContract = ["Signed"];

    private static void Require(Actor actor) { if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403); }

    private async Task<PriceContract> Eligible(Actor actor, string contractCode, CancellationToken ct)
    {
        var contract = await repository.FindContractAsync(actor, contractCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        // E1: checked at step 2 and again when saving.
        if (contract.CustomerSuspended) throw new BusinessException("CUSTOMER_SUSPENDED", 409, new { message = "Khách hàng đang bị tạm ngưng." });
        if (!AllowedContract.Contains(contract.Status))
            throw new BusinessException("CONTRACT_STATUS", 409, new { message = "Hợp đồng phải ở trạng thái Đã ký mới lập được bảng giá.", status = contract.Status });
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

        // E4: effective period.
        var from = ParseDate(request.EffectiveFrom, "effectiveFrom", errors);
        var to = ParseDate(request.EffectiveTo, "effectiveTo", errors);
        var end = await effectivity.EffectiveEndAsync(contract.Id, ContractCalendar.Today(time), ct);
        if (from is DateOnly f && to is DateOnly t)
        {
            if (f > t) errors["effectiveFrom"] = "Ngày bắt đầu không được sau ngày kết thúc.";
            else if (f < contract.StartDate || t > end)
                errors["effectiveTo"] = $"Thời gian hiệu lực phải nằm trong thời hạn hợp đồng ({contract.StartDate:yyyy-MM-dd} – {end:yyyy-MM-dd}).";
        }

        // E2/E3: scope and lines.
        var lines = new List<NewPriceLine>();
        if (request.Lines is not { Count: > 0 }) errors["lines"] = "Chưa xác định phạm vi áp dụng: chọn ít nhất một dịch vụ.";
        else
        {
            var seen = new HashSet<(Guid, Guid?)>();
            for (var i = 0; i < request.Lines.Count; i++)
            {
                var line = request.Lines[i];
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
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        var start = from!.Value;
        var finish = to!.Value;
        var code = await repository.CreateDraftAsync(actor, contract.Id, start, finish, lines, async () =>
        {
            // Re-check the conditions that may change between steps 2 and 8.
            await Eligible(actor, contractCode, ct);
            await CheckExisting(contract.Id, start, finish, lines, ct);
        }, ct);
        return Detail(await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404));
    }

    private async Task CheckExisting(Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, CancellationToken ct)
    {
        var wanted = lines.Select(l => (l.Item.ServiceId, l.Item.AreaId)).ToHashSet();
        bool Shares(PriceListView l) => l.Lines.Any(x => wanted.Contains((x.ServiceId, x.AreaId)));
        var live = await repository.LiveListsAsync(contractId, ct);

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
