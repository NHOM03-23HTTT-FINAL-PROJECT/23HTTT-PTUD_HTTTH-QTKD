using System.Globalization;
using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Areas.Import;

/// <summary>Checks and imports areas from the xlsx template with the same rules as creating one area.</summary>
public sealed class AreaImportService(IAreaImportRepository repository, IAreaImportWorkbook workbook, IContractFileStorage storage,
    TimeProvider clock, IAreaGeocoder geocoder)
{
    public const long MaxFileSize = 5 * 1024 * 1024;
    public const int MaxAddressLookups = 60;
    private const string NoCoordinates = "Không tìm được tọa độ từ địa chỉ";
    private const int MaxLevel = 3;
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public static IReadOnlyList<AreaImportType> Types { get; } =
        AreaValidator.TypeAliases.Select(t => new AreaImportType(t.Key, t.Value[1])).ToList();

    public AreaImportFile Template() => new("bieu-mau-nhap-khu-vuc.xlsx", Xlsx, workbook.Template(Types));

    public async Task<AreaImportCheckDto> CheckAsync(string fileName, byte[] content, CancellationToken ct)
    {
        var lines = Evaluate(Read(fileName, content), await repository.AreasAsync(ct));
        var rows = lines.Select(Result).ToList();
        return new(fileName, rows.Count, rows.Count(r => r.Valid), rows.Count(r => !r.Valid), rows);
    }

    /// <summary>The checked file with Kết quả and Ghi chú columns, before anything is imported.</summary>
    public async Task<AreaImportFile> CheckReportAsync(string fileName, byte[] content, CancellationToken ct)
    {
        var lines = Evaluate(Read(fileName, content), await repository.AreasAsync(ct));
        return new(ReportName(fileName), Xlsx, workbook.Report(content, ReportCells(lines)));
    }

    /// <summary>Checks the file again against the latest catalog and creates the rows that are still valid.</summary>
    public async Task<AreaImportResultDto> ImportAsync(Actor actor, string? ip, string fileName, byte[] content, CancellationToken ct)
    {
        var input = Read(fileName, content);
        var preview = Evaluate(input, await repository.AreasAsync(ct)).Where(l => l.Valid).ToList();
        await Locate(preview, ct);
        var locationByRow = preview.ToDictionary(l => l.Row, l => (l.Coordinates, l.Warning));

        StagedContractFile? source = null, saved = null;
        var keep = false;
        try
        {
            var result = await repository.WithCatalogLockAsync(async () =>
            {
                var lines = Evaluate(input, await repository.AreasAsync(ct));
                var valid = lines.Where(l => l.Valid).OrderBy(l => l.FileParent is null ? 0 : 1).ThenBy(l => l.Level).ThenBy(l => l.Row).ToList();
                if (valid.Count == 0)
                    throw new BusinessException("IMPORT_NO_VALID_ROWS", 409, new
                    {
                        message = "Không còn dòng hợp lệ để nhập.",
                        rows = lines.Select(Result).ToList(),
                    });

                foreach (var line in valid.Where(l => l.Coordinates is null && l.Address is not null))
                {
                    if (locationByRow.TryGetValue(line.Row, out var location))
                    {
                        line.Coordinates = location.Coordinates;
                        line.Warning = location.Warning;
                    }
                    else line.Warning = NoCoordinates;
                }

                var now = clock.GetUtcNow().UtcDateTime;
                var code = await repository.NextCodeAsync(now.Add(Vietnam).Year, ct);
                var created = new Dictionary<ImportLine, Area>();
                var audits = new List<AreaAuditEntry>();
                foreach (var line in valid)
                {
                    var parent = line.FileParent is { } fileParent ? created[fileParent] : line.Parent;
                    var area = new Area
                    {
                        AreaId = Guid.NewGuid(),
                        AreaCode = line.Code,
                        AreaName = line.Name,
                        AreaType = line.Type!,
                        ParentAreaId = parent?.AreaId,
                        Level = line.Level!.Value,
                        HierarchyPath = parent is null ? $"/{line.Code}" : $"{parent.HierarchyPath}/{line.Code}",
                        Coordinates = line.Coordinates,
                        AreaM2 = line.AreaM2!.Value,
                        Capacity = line.Capacity!.Value,
                        TechnicalDescription = line.Description,
                        Status = ActiveStatus.Active,
                        RowVersion = 1,
                    };
                    created[line] = area;
                    audits.Add(new(actor.Id, ip, area.AreaId, "AREA_CREATED", null, nameof(ActiveStatus.Active),
                        $"Tạo mới khu vực {area.AreaCode} - {area.AreaName} (lượt nhập {code})"));
                }

                var rows = lines.Select(Result).ToList();
                var report = workbook.Report(content, ReportCells(lines));
                source = await Stage(content, fileName, ct);
                saved = await Stage(report, ReportName(fileName), ct);
                var import = new AreaImport
                {
                    ImportId = Guid.NewGuid(), ImportCode = code, FileName = fileName, FileKey = source.StorageKey, FileSize = content.LongLength,
                    ReportKey = saved.StorageKey, ReportSize = report.LongLength, ImportedBy = actor.Id, ImportedAt = now,
                    CreatedCount = valid.Count, ErrorCount = lines.Count - valid.Count,
                };
                await repository.SaveAsync(import, created.Values.ToList(), audits, ct);
                return new AreaImportResultDto(code, fileName, now, actor.Name, import.CreatedCount, import.ErrorCount, rows);
            }, ct);
            keep = true;
            return result;
        }
        finally
        {
            if (!keep)
            {
                if (source is not null) storage.Discard(source);
                if (saved is not null) storage.Discard(saved);
            }
        }
    }

    public async Task<(string Name, Stream Content)> ReportAsync(string importCode, CancellationToken ct)
    {
        var import = await repository.FindAsync(importCode, ct)
            ?? throw new BusinessException("NOT_FOUND", 404, new { message = $"Không tìm thấy lượt nhập {importCode}." });
        var name = ReportName(import.FileName);
        return (name, storage.Open(new(import.ImportId, name, import.ReportSize, Xlsx, import.ReportKey)));
    }

    /// <summary>One lookup per distinct address, at most <see cref="MaxAddressLookups"/>; rows left without coordinates get a note.</summary>
    private async Task Locate(IEnumerable<ImportLine> lines, CancellationToken ct)
    {
        var found = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Where(l => l.Address is not null && l.Coordinates is null))
        {
            if (!found.TryGetValue(line.Address!, out var coordinates))
            {
                if (found.Count >= MaxAddressLookups)
                {
                    line.Warning = $"Chưa tra tọa độ vì lượt nhập có quá {MaxAddressLookups} địa chỉ khác nhau";
                    continue;
                }
                found[line.Address!] = coordinates = await geocoder.CoordinatesAsync(line.Address!, ct);
            }
            line.Coordinates = coordinates;
            if (coordinates is null) line.Warning = NoCoordinates;
        }
    }

    private IReadOnlyList<AreaImportRow> Read(string fileName, byte[] content)
    {
        if (!fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw InvalidFile("Tập tin phải có định dạng .xlsx.");
        if (content.LongLength > MaxFileSize)
            throw InvalidFile("Tập tin vượt quá 5 MB.");
        if (content.Length == 0)
            throw InvalidFile("Tập tin rỗng.");
        return workbook.Read(content);
    }

    /// <summary>Validates every row and resolves its parent and level; rows come back in file order.</summary>
    public static List<ImportLine> Evaluate(IReadOnlyList<AreaImportRow> rows, IReadOnlyList<Area> existing)
    {
        var lines = rows.Select(Parse).ToList();
        var catalog = existing.ToDictionary(a => a.AreaCode, StringComparer.OrdinalIgnoreCase);

        var firstByCode = new Dictionary<string, ImportLine>(StringComparer.OrdinalIgnoreCase);
        var firstByName = new Dictionary<(string, string), ImportLine>();
        foreach (var line in lines)
        {
            if (line.Code.Length > 0)
            {
                if (catalog.ContainsKey(line.Code)) line.Errors.Add("Mã khu vực đã tồn tại trong danh mục");
                if (!firstByCode.TryAdd(line.Code, line))
                    line.Errors.Add($"Mã khu vực trùng với dòng {firstByCode[line.Code].Row}");
            }
            if (line.Name.Length == 0) continue;
            var parentKey = line.ParentCode?.ToUpperInvariant() ?? "";
            var parentId = line.ParentCode is null ? (Guid?)null : catalog.GetValueOrDefault(line.ParentCode)?.AreaId;
            if ((line.ParentCode is null || parentId is not null) &&
                existing.Any(a => a.ParentAreaId == parentId && string.Equals(a.AreaName, line.Name, StringComparison.OrdinalIgnoreCase)))
                line.Errors.Add("Tên khu vực đã tồn tại trong cùng khu vực cha");
            else if (firstByName.TryGetValue((parentKey, line.Name.ToLowerInvariant()), out var sameName))
                line.Errors.Add($"Tên khu vực trùng với dòng {sameName.Row} cùng khu vực cha");
            else firstByName[(parentKey, line.Name.ToLowerInvariant())] = line;
        }

        foreach (var line in lines) Resolve(line, catalog, firstByCode, []);
        return lines;
    }

    private static void Resolve(ImportLine line, Dictionary<string, Area> catalog, Dictionary<string, ImportLine> file, HashSet<ImportLine> path)
    {
        if (line.Resolved) return;
        path.Add(line);
        if (line.ParentCode is null) line.Level = 1;
        // A parent declared in the workbook stays the dependency even if its code was taken since preview.
        else if (file.TryGetValue(line.ParentCode, out var fileParent))
        {
            if (fileParent == line) line.Errors.Add("Khu vực cha không được là chính khu vực này");
            else if (path.Contains(fileParent)) line.Errors.Add("Phân cấp tạo vòng lặp");
            else
            {
                Resolve(fileParent, catalog, file, path);
                line.FileParent = fileParent;
                if (fileParent.Level is { } parentLevel) line.Level = parentLevel + 1;
                if (!fileParent.Valid) line.Errors.Add($"Khu vực cha ở dòng {fileParent.Row} không hợp lệ");
            }
        }
        else if (catalog.TryGetValue(line.ParentCode, out var parent))
        {
            line.Parent = parent;
            line.Level = parent.Level + 1;
            if (parent.Status != ActiveStatus.Active) line.Errors.Add($"Khu vực cha {parent.AreaCode} đang tạm ngưng");
        }
        else line.Errors.Add($"Khu vực cha {line.ParentCode} không tồn tại");

        if (line.Level > MaxLevel) line.Errors.Add("Vượt quá 3 cấp phân cấp");
        line.Resolved = true;
        path.Remove(line);
    }

    private static ImportLine Parse(AreaImportRow row)
    {
        var line = new ImportLine(row.Row, Text(row.Code)?.ToUpperInvariant() ?? "", Text(row.Name) ?? "", Text(row.Parent)?.ToUpperInvariant());
        if (line.Code.Length == 0) line.Errors.Add("Thiếu mã khu vực");
        else if (!Regex.IsMatch(line.Code, "^[A-Z0-9_-]+$")) line.Errors.Add("Mã khu vực chỉ gồm chữ hoa, chữ số và gạch nối");
        else if (line.Code.Length > 50) line.Errors.Add("Mã khu vực tối đa 50 ký tự");
        if (line.Name.Length == 0) line.Errors.Add("Thiếu tên khu vực");
        else if (line.Name.Length > 200) line.Errors.Add("Tên khu vực tối đa 200 ký tự");

        var type = Text(row.Type)?.ToUpperInvariant();
        if (type is null) line.Errors.Add("Thiếu mã loại mặt bằng");
        else if (!AreaValidator.TypeAliases.ContainsKey(type)) line.Errors.Add($"Mã loại mặt bằng {Text(row.Type)} không thuộc danh mục");
        else line.Type = type;

        line.Address = Text(row.Address);
        if (Text(row.Latitude) is not null || Text(row.Longitude) is not null)
        {
            if (Number(row.Latitude) is >= -90 and <= 90 and var latitude &&
                Number(row.Longitude) is >= -180 and <= 180 and var longitude)
                line.Coordinates = FormattableString.Invariant($"{latitude}, {longitude}");
            else
                line.Errors.Add("Vĩ độ và kinh độ phải được nhập cùng nhau, trong khoảng hợp lệ");
        }
        line.AreaM2 = Positive(row.AreaM2, "Thiếu diện tích", "Diện tích phải là số dương", line.Errors);
        line.Capacity = Positive(row.Capacity, "Thiếu sức chứa thiết kế", "Sức chứa thiết kế phải là số dương", line.Errors);
        line.Description = Text(row.Description);
        return line;
    }

    private static decimal? Positive(string? raw, string missing, string invalid, List<string> errors)
    {
        if (Text(raw) is null)
        {
            errors.Add(missing);
            return null;
        }
        if (Number(raw) is > 0 and var value) return value;
        errors.Add(invalid);
        return null;
    }

    private static decimal? Number(string? raw) =>
        decimal.TryParse(Text(raw), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static string? Text(string? raw) => string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();

    private static AreaImportRowResult Result(ImportLine line) =>
        new(line.Row, line.Code, line.Name, line.ParentCode, line.Level, line.Valid, Note(line));

    private static string? Note(ImportLine line) => line.Valid ? line.Warning : string.Join("; ", line.Errors);

    private static Dictionary<int, (string, string?)> ReportCells(IEnumerable<ImportLine> lines) =>
        lines.ToDictionary(l => l.Row, l => (l.Valid ? "Hợp lệ" : "Lỗi", Note(l)));

    private static string ReportName(string fileName) => $"{Path.GetFileNameWithoutExtension(fileName)}-ket-qua.xlsx";

    private async Task<StagedContractFile> Stage(byte[] content, string name, CancellationToken ct)
    {
        using var stream = new MemoryStream(content);
        return await storage.StageAsync(stream, name, content.LongLength, ct);
    }

    private static BusinessException InvalidFile(string problem) =>
        new("IMPORT_INVALID_FILE", 400, new { message = problem, problems = new[] { problem } });

    public sealed class ImportLine(int row, string code, string name, string? parentCode)
    {
        public int Row { get; } = row;
        public string Code { get; } = code;
        public string Name { get; } = name;
        public string? ParentCode { get; } = parentCode;
        public string? Type { get; set; }
        public string? Address { get; set; }
        public string? Coordinates { get; set; }
        public string? Warning { get; set; }
        public decimal? AreaM2 { get; set; }
        public decimal? Capacity { get; set; }
        public string? Description { get; set; }
        public int? Level { get; set; }
        public Area? Parent { get; set; }
        public ImportLine? FileParent { get; set; }
        public bool Resolved { get; set; }
        public List<string> Errors { get; } = [];
        public bool Valid => Errors.Count == 0;
    }
}
