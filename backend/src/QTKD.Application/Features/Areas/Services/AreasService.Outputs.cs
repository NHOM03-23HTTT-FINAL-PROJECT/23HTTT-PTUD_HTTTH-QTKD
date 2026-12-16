using System.Globalization;
using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Areas;

/// <summary>Output volume recorded at an area by billing period: totals by measure and unit, detail rows and report export.</summary>
public sealed partial class AreasService
{
    private const string OutputExported = "AREA_OUTPUT_EXPORTED";
    private const int DefaultOutputPeriods = 3;

    private static readonly Dictionary<VolumeStatus, (string Key, string Label)> PeriodStatuses = new()
    {
        [VolumeStatus.Draft] = ("open", "Mở"),
        [VolumeStatus.Confirmed] = ("reconciled", "Đã đối soát"),
        [VolumeStatus.Locked] = ("locked", "Đã khóa kỳ"),
    };

    private static void RequireOutputViewer(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.OperationsStaff) or nameof(UserRole.OperationsManager) or nameof(UserRole.Accountant)
            or nameof(UserRole.AccountingManager) or nameof(UserRole.BoardMember) or nameof(UserRole.BoardChair)))
            throw new BusinessException("FORBIDDEN", 403, new { message = "Bạn không có quyền xem sản lượng." });
    }

    public async Task<AreaOutputsDto> GetOutputsAsync(Actor actor, string idOrCode, AreaOutputQuery query, CancellationToken ct)
    {
        RequireOutputViewer(actor);
        var area = await FindVisible(actor, idOrCode, ct);
        var view = await OutputView(actor, area, query, ct);
        return new AreaOutputsDto
        {
            From = view.From,
            To = view.To,
            CanOpenOutputs = actor.Role is nameof(UserRole.OperationsStaff) or nameof(UserRole.OperationsManager) or nameof(UserRole.Accountant)
                or nameof(UserRole.AccountingManager),
            Totals = view.Totals,
            Customers = view.Customers,
            Services = view.Services,
            SubAreas = view.SubAreas,
            Items = view.Rows,
        };
    }

    public async Task<AreaReportFile> ExportOutputsAsync(Actor actor, string? ip, string idOrCode, AreaOutputExportRequest request,
        CancellationToken ct)
    {
        RequireOutputViewer(actor);
        var format = ReportFormatOf(request.Format);
        var area = await FindVisible(actor, idOrCode, ct);
        var view = await OutputView(actor, area,
            new AreaOutputQuery(request.From, request.To, request.Customer, request.Service, request.SubArea, request.IncludeChildren), ct);

        var now = ContractCalendar.Local(Now);
        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(request.Customer)) filters.Add($"khách hàng {request.Customer.Trim()}");
        if (!string.IsNullOrWhiteSpace(request.Service)) filters.Add($"dịch vụ {request.Service.Trim()}");
        if (!string.IsNullOrWhiteSpace(request.SubArea)) filters.Add($"phân khu {request.SubArea.Trim()}");
        if (request.IncludeChildren) filters.Add("bao gồm khu vực con");
        var document = new ReportDocument(
            $"Sản lượng khu vực {area.AreaCode} – {area.AreaName}",
            [
                $"Kỳ: {PeriodText(view.From)} – {PeriodText(view.To)}",
                $"Điều kiện lọc: {(filters.Count == 0 ? "không" : string.Join("; ", filters))}",
                $"Tổng hợp: {(view.Totals.Count == 0 ? "chưa có sản lượng" : string.Join("; ", view.Totals.Select(t => $"{t.Label}: {Number(t.Quantity)} {t.Unit}")))}",
                $"Người xuất: {actor.Name}",
                $"Thời điểm xuất: {now:dd/MM/yyyy HH:mm:ss}",
            ],
            ["Kỳ", "Khách hàng/hãng tàu", "Số hợp đồng", "Dịch vụ", "Số lượng", "Đơn vị", "Khu vực", "Tình trạng kỳ"],
            view.Rows.Select(r => (IReadOnlyList<string>)
            [
                PeriodText(r.Period), r.Customer, r.Contract, r.Service, Number(r.Quantity), r.Unit, $"{r.AreaCode} – {r.AreaName}",
                PeriodStatuses.Values.First(s => s.Key == r.PeriodStatus).Label,
            ]).ToList());
        var content = reports!.Write(document, format);

        await repository.SaveAsync(new(actor.Id, ip, area.AreaId, OutputExported, null, null,
            $"Xuất sản lượng ({request.Format.ToLowerInvariant()}), kỳ {view.From} – {view.To}, {view.Rows.Count} dòng"), ct);
        var extension = format == ReportFormat.Pdf ? "pdf" : "xlsx";
        return new AreaReportFile(content, $"san-luong-{area.AreaCode}-{now:yyyyMMddHHmmss}.{extension}", ContentTypeOf(format));
    }

    private static string PeriodText(string period) => $"{period[5..]}/{period[..4]}";

    private static string Number(decimal value) => value.ToString("#,##0.###", CultureInfo.GetCultureInfo("vi-VN"));

    private sealed record OutputViewData(string From, string To, List<AreaOutputTotalDto> Totals, List<string> Customers, List<string> Services,
        List<AreaOutputAreaOptionDto> SubAreas, List<AreaOutputRowDto> Rows);

    private async Task<OutputViewData> OutputView(Actor actor, Area area, AreaOutputQuery query, CancellationToken ct)
    {
        var (from, to) = OutputPeriods(query.From, query.To);
        var all = await repository.ListAllAsync(ct);
        var visible = await VisibleAreaIds(actor, ct);
        var subAreas = Descendants(area.AreaId, all).Where(a => visible is null || visible.Contains(a.AreaId)).OrderBy(a => a.AreaCode).ToList();

        var root = area;
        if (!string.IsNullOrWhiteSpace(query.SubArea))
            root = subAreas.FirstOrDefault(a => a.AreaCode.Equals(query.SubArea.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["subArea"] = "Phân khu không thuộc khu vực." } });
        var areaIds = new List<Guid> { root.AreaId };
        if (query.IncludeChildren)
            areaIds.AddRange(Descendants(root.AreaId, all).Where(a => visible is null || visible.Contains(a.AreaId)).Select(a => a.AreaId));

        var lines = await outputs!.LinesAsync(areaIds, from, to, ct);
        var rows = lines
            .Where(l => Matches(l.CustomerName, query.Customer) && Matches(l.ServiceName, query.Service))
            .GroupBy(l => (l.Period, l.PeriodStatus, l.ContractId, l.ContractCode, l.CustomerName, l.ServiceName, l.Unit, l.AreaId, l.AreaCode, l.AreaName))
            .Select(g => new AreaOutputRowDto(g.Key.Period, g.Key.CustomerName, g.Key.ContractId, g.Key.ContractCode, g.Key.ServiceName,
                g.Sum(l => l.Quantity), g.Key.Unit, g.Key.AreaId, g.Key.AreaCode, g.Key.AreaName, PeriodStatuses[g.Key.PeriodStatus].Key))
            .OrderByDescending(r => r.Period, StringComparer.Ordinal).ThenBy(r => r.Customer).ThenBy(r => r.Contract)
            .ThenBy(r => r.Service).ThenBy(r => r.AreaCode)
            .ToList();
        return new OutputViewData(from, to,
            OutputTotals(rows),
            lines.Select(l => l.CustomerName).Distinct().Order().ToList(),
            lines.Select(l => l.ServiceName).Distinct().Order().ToList(),
            subAreas.Select(a => new AreaOutputAreaOptionDto(a.AreaCode, a.AreaName)).ToList(),
            rows);
    }

    private enum OutputMeasure
    {
        Other,
        Container20Ft,
        Container40Ft,
        Container45Ft,
        BulkCargo,
        VehicleVisits,
        StorageDays,
    }

    private static readonly (OutputMeasure Measure, string Label, string Unit)[] Measures =
    [
        (OutputMeasure.Container20Ft, "Container 20ft", "cont"),
        (OutputMeasure.Container40Ft, "Container 40ft", "cont"),
        (OutputMeasure.Container45Ft, "Container 45ft", "cont"),
        (OutputMeasure.BulkCargo, "Hàng rời", "tấn"),
        (OutputMeasure.VehicleVisits, "Lượt tàu / phương tiện", "lượt"),
        (OutputMeasure.StorageDays, "Lưu kho bãi", "TEU·ngày"),
    ];

    private static readonly Regex ContainerLength = new(@"\b(20|40|45)\s*[-–]?\s*(?:ft\b|feet\b|foot\b|[′'])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static OutputMeasure ClassifyMeasure(AreaOutputRowDto row)
    {
        var size = ContainerLength.Match($"{row.Unit} {row.Service}");
        if (size.Success)
            return size.Groups[1].Value switch
            {
                "20" => OutputMeasure.Container20Ft,
                "40" => OutputMeasure.Container40Ft,
                _ => OutputMeasure.Container45Ft,
            };

        if (row.Unit.Equals("tấn", StringComparison.OrdinalIgnoreCase) ||
            row.Service.Contains("hàng rời", StringComparison.OrdinalIgnoreCase))
            return OutputMeasure.BulkCargo;
        if (row.Unit.Equals("lượt", StringComparison.OrdinalIgnoreCase))
            return OutputMeasure.VehicleVisits;
        if (row.Service.Contains("lưu bãi", StringComparison.OrdinalIgnoreCase) ||
            row.Service.Contains("lưu kho", StringComparison.OrdinalIgnoreCase))
            return OutputMeasure.StorageDays;
        return OutputMeasure.Other;
    }

    private static List<AreaOutputTotalDto> OutputTotals(List<AreaOutputRowDto> rows)
    {
        if (rows.Count == 0) return [];
        var groups = rows.GroupBy(ClassifyMeasure).ToDictionary(g => g.Key, g => g.ToList());
        var totals = new List<AreaOutputTotalDto>();
        foreach (var (measure, label, unit) in Measures)
        {
            if (groups.TryGetValue(measure, out var group))
                totals.AddRange(group.GroupBy(r => r.Unit, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Key).Select(g => new AreaOutputTotalDto(g.Key, g.Sum(r => r.Quantity), label)));
            else
                totals.Add(new(unit, 0, label));
        }
        if (groups.TryGetValue(OutputMeasure.Other, out var other))
            totals.AddRange(other.GroupBy(r => (r.Service, r.Unit)).OrderBy(g => g.Key.Service).ThenBy(g => g.Key.Unit)
                .Select(g => new AreaOutputTotalDto(g.Key.Unit, g.Sum(r => r.Quantity), g.Key.Service)));
        return totals;
    }

    /// <summary>Defaults to the latest three billing periods up to the current month.</summary>
    private (string From, string To) OutputPeriods(string? from, string? to)
    {
        static DateOnly? Parse(string? value, string field) =>
            string.IsNullOrWhiteSpace(value) ? null
            : DateOnly.TryParseExact(value.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) ? month
            : throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { [field] = "Kỳ phải có dạng yyyy-MM." } });

        var today = ContractCalendar.Today(clock);
        var end = Parse(to, "to") ?? new DateOnly(today.Year, today.Month, 1);
        var start = Parse(from, "from") ?? end.AddMonths(1 - DefaultOutputPeriods);
        if (start > end)
            throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["to"] = "Đến kỳ phải sau hoặc bằng từ kỳ." } });
        return (start.ToString("yyyy-MM"), end.ToString("yyyy-MM"));
    }
}
