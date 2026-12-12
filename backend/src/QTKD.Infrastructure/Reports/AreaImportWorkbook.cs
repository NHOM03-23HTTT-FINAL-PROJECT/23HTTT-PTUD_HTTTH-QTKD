using System.Globalization;
using ClosedXML.Excel;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Infrastructure.Reports;

public sealed class AreaImportWorkbook : IAreaImportWorkbook
{
    public const string Sheet = "Khu vực";
    public const int MaxRows = 500;
    private const string ResultHeader = "Kết quả", NoteHeader = "Ghi chú";

    public static readonly string[] Headers =
    [
        "Mã khu vực*", "Tên khu vực*", "Mã loại mặt bằng*", "Mã khu vực cha", "Vĩ độ", "Kinh độ", "Địa chỉ",
        "Diện tích (m²)*", "Sức chứa thiết kế*", "Mô tả kỹ thuật",
    ];

    private static readonly string[][] Guide =
    [
        ["Mã khu vực*", "Bắt buộc", "Chữ hoa, chữ số và gạch nối, tối đa 50 ký tự (ví dụ KV-HP-B1). Không trùng mã đã có hoặc dòng khác trong tập tin."],
        ["Tên khu vực*", "Bắt buộc", "Tối đa 200 ký tự. Không trùng tên khu vực khác cùng khu vực cha, kể cả dòng khác trong tập tin."],
        ["Mã loại mặt bằng*", "Bắt buộc", "Một mã ở trang Loại mặt bằng."],
        ["Mã khu vực cha", "Không", "Để trống với khu vực cấp 1. Là mã khu vực đang hoạt động trong danh mục hoặc mã của dòng khác trong tập tin. Cây tối đa 3 cấp."],
        ["Vĩ độ", "Không", "Từ -90 đến 90. Nhập cả vĩ độ và kinh độ hoặc để trống cả hai."],
        ["Kinh độ", "Không", "Từ -180 đến 180."],
        ["Địa chỉ", "Không", "Địa chỉ đầy đủ (số nhà, đường, phường/xã, tỉnh/thành). Khi nhập, hệ thống tìm tọa độ GPS từ địa chỉ; không tìm được thì khu vực vẫn được tạo và chọn vị trí trên bản đồ sau. Địa chỉ không lưu vào hồ sơ khu vực."],
        ["Diện tích (m²)*", "Bắt buộc", "Số dương."],
        ["Sức chứa thiết kế*", "Bắt buộc", "Số dương."],
        ["Mô tả kỹ thuật", "Không", "Văn bản tự do."],
    ];

    public byte[] Template(IReadOnlyList<AreaImportType> types)
    {
        using var book = new XLWorkbook();
        var areas = book.Worksheets.Add(Sheet);
        for (var c = 0; c < Headers.Length; c++)
        {
            var cell = areas.Cell(1, c + 1);
            cell.Value = Headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(Headers[c].EndsWith('*') ? "#FDE7D9" : "#E8EEF7");
        }
        areas.SheetView.FreezeRows(1);
        areas.Columns(1, Headers.Length).Width = 20;
        areas.Column(7).Width = 40;
        areas.Column(10).Width = 40;

        var guide = book.Worksheets.Add("Hướng dẫn");
        guide.Cell(1, 1).InsertData(new[] { new[] { "Cột", "Bắt buộc", "Định dạng và quy tắc" } }.Concat(Guide));
        guide.Row(1).Style.Font.Bold = true;
        var notes = new[]
        {
            "Mỗi dòng ở trang Khu vực là một khu vực mới, tối đa 500 dòng, tập tin không quá 5 MB.",
            "Khu vực cha nằm trong tập tin được tạo trước khu vực con, không phụ thuộc thứ tự dòng.",
            "Dòng lỗi không chặn các dòng hợp lệ; dòng con của một dòng lỗi cũng bị đánh dấu lỗi.",
        };
        for (var i = 0; i < notes.Length; i++) guide.Cell(Guide.Length + 3 + i, 1).Value = notes[i];
        guide.Column(1).Width = 22;
        guide.Column(2).Width = 12;
        guide.Column(3).Width = 100;

        var catalog = book.Worksheets.Add("Loại mặt bằng");
        catalog.Cell(1, 1).Value = "Mã loại mặt bằng";
        catalog.Cell(1, 2).Value = "Tên loại mặt bằng";
        catalog.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < types.Count; i++)
        {
            catalog.Cell(i + 2, 1).Value = types[i].Code;
            catalog.Cell(i + 2, 2).Value = types[i].Label;
        }
        catalog.Columns(1, 2).Width = 22;
        return Save(book);
    }

    public IReadOnlyList<AreaImportRow> Read(byte[] content)
    {
        using var book = Open(content);
        if (!book.TryGetWorksheet(Sheet, out var sheet))
            throw Invalid($"Thiếu trang \"{Sheet}\".");
        var columns = Columns(sheet);
        var missing = Headers.Where(h => !columns.ContainsKey(h)).ToList();
        // Continue to read the original template, which had neither coordinate column.
        if (missing.Count == 2 && missing.Contains("Vĩ độ") && missing.Contains("Kinh độ")) missing.Clear();
        if (missing.Count > 0)
            throw Invalid($"Thiếu tiêu đề cột {string.Join(", ", missing.Select(h => $"\"{h}\""))}.", missing);

        var rows = new List<AreaImportRow>();
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= last; r++)
        {
            var values = Headers.Select(h => columns.TryGetValue(h, out var col) ? Value(sheet.Cell(r, col)) : null).ToArray();
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            if (rows.Count == MaxRows)
                throw Invalid($"Tập tin có quá {MaxRows} dòng dữ liệu.");
            rows.Add(new(r, values[0], values[1], values[2], values[3], values[6], values[7], values[8], values[9],
                Latitude: values[4], Longitude: values[5]));
        }
        if (rows.Count == 0)
            throw Invalid("Trang Khu vực không có dòng dữ liệu.");
        return rows;
    }

    public byte[] Report(byte[] content, IReadOnlyDictionary<int, (string Result, string? Note)> results)
    {
        using var book = Open(content);
        var sheet = book.Worksheet(Sheet);
        var columns = Columns(sheet);
        var next = (sheet.LastColumnUsed()?.ColumnNumber() ?? Headers.Length) + 1;
        var result = columns.TryGetValue(ResultHeader, out var c1) ? c1 : next++;
        var note = columns.TryGetValue(NoteHeader, out var c2) ? c2 : next;
        sheet.Cell(1, result).Value = ResultHeader;
        sheet.Cell(1, note).Value = NoteHeader;
        sheet.Range(1, result, 1, note).Style.Font.Bold = true;
        foreach (var (row, value) in results)
        {
            sheet.Cell(row, result).Value = value.Result;
            sheet.Cell(row, note).Value = value.Note ?? "";
            sheet.Cell(row, result).Style.Font.FontColor = value.Note is null ? XLColor.FromHtml("#15803D") : XLColor.FromHtml("#B91C1C");
        }
        sheet.Column(result).Width = 12;
        sheet.Column(note).Width = 60;
        return Save(book);
    }

    private static Dictionary<string, int> Columns(IXLWorksheet sheet)
    {
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in sheet.Row(1).CellsUsed())
            columns.TryAdd(cell.GetString().Trim(), cell.Address.ColumnNumber);
        return columns;
    }

    private static string? Value(IXLCell cell)
    {
        var value = cell.Value;
        if (value.IsBlank) return null;
        if (value.IsNumber) return ((decimal)value.GetNumber()).ToString(CultureInfo.InvariantCulture);
        return cell.GetFormattedString();
    }

    private static XLWorkbook Open(byte[] content)
    {
        try { return new XLWorkbook(new MemoryStream(content)); }
        catch (Exception)
        {
            throw new BusinessException("IMPORT_UNREADABLE", 400, new { message = "Tập tin bị hỏng hoặc được bảo vệ bằng mật khẩu nên không đọc được." });
        }
    }

    private static byte[] Save(XLWorkbook book)
    {
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    private static BusinessException Invalid(string message, IReadOnlyList<string>? missing = null) =>
        new("IMPORT_INVALID_FILE", 400, new { message, problems = new[] { message }, missingHeaders = missing ?? [] });
}
