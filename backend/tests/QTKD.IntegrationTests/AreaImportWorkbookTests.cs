using ClosedXML.Excel;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas.Import;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Reports;
using Xunit;

namespace QTKD.IntegrationTests;

// The area import spreadsheet read and written with ClosedXML: template, structure errors, rows, result report.
public sealed class AreaImportWorkbookTests
{
    private readonly AreaImportWorkbook workbook = new();

    private byte[] Filled(Action<IXLWorksheet> fill)
    {
        using var book = new XLWorkbook(new MemoryStream(workbook.Template(AreaImportService.Types)));
        fill(book.Worksheet(AreaImportWorkbook.Sheet));
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    [Fact]
    public void Template_has_the_three_sheets_and_every_area_type()
    {
        using var book = new XLWorkbook(new MemoryStream(workbook.Template(AreaImportService.Types)));

        Assert.Equal(["Khu vực", "Hướng dẫn", "Loại mặt bằng"], book.Worksheets.Select(s => s.Name));
        Assert.Equal(AreaImportWorkbook.Headers, book.Worksheet("Khu vực").Row(1).CellsUsed().Select(c => c.GetString()));
        Assert.Contains("CAU_BEN", book.Worksheet("Loại mặt bằng").Column(1).CellsUsed().Select(c => c.GetString()));
    }

    [Fact]
    public void Rows_are_read_as_text_and_blank_rows_skipped()
    {
        var content = Filled(s =>
        {
            s.Cell(2, 1).Value = "KV-HP";
            s.Cell(2, 2).Value = "Cảng Hải Phòng";
            s.Cell(2, 3).Value = "CANG";
            s.Cell(2, 5).Value = 20.84;
            s.Cell(2, 6).Value = 106.77;
            s.Cell(2, 7).Value = "Đình Vũ, Hải Phòng";
            s.Cell(2, 8).Value = 125000.5;
            s.Cell(4, 1).Value = "KV-HP-B1";
            s.Cell(4, 4).Value = "KV-HP";
        });

        var rows = workbook.Read(content);

        Assert.Equal([2, 4], rows.Select(r => r.Row));
        Assert.Equal(("KV-HP", "Cảng Hải Phòng", "CANG", "Đình Vũ, Hải Phòng", "125000.5"), (rows[0].Code, rows[0].Name, rows[0].Type, rows[0].Address, rows[0].AreaM2));
        Assert.Equal(("20.84", "106.77"), (rows[0].Latitude, rows[0].Longitude));
        Assert.Equal("KV-HP", rows[1].Parent);
    }

    [Fact]
    public void Legacy_template_without_coordinate_headers_still_loads()
    {
        var row = Assert.Single(workbook.Read(Filled(sheet =>
        {
            sheet.Columns(5, 6).Delete();
            sheet.Cell(2, 1).Value = "KV-HP";
        })));

        Assert.Equal("KV-HP", row.Code);
        Assert.Null(row.Latitude);
        Assert.Null(row.Longitude);
    }

    [Fact]
    public void Missing_headers_too_many_rows_or_no_rows_are_rejected()
    {
        var missing = Assert.Throws<BusinessException>(() => workbook.Read(Filled(s => s.Cell(1, 3).Value = "Loại")));
        Assert.Equal("IMPORT_INVALID_FILE", missing.Code);
        Assert.Contains("\"Mã loại mặt bằng*\"", Message(missing));

        var tooMany = Assert.Throws<BusinessException>(() => workbook.Read(Filled(s =>
        {
            for (var r = 2; r <= 502; r++) s.Cell(r, 1).Value = $"KV-{r}";
        })));
        Assert.Contains("500", Message(tooMany));

        Assert.Contains("không có dòng dữ liệu", Message(Assert.Throws<BusinessException>(() => workbook.Read(Filled(_ => { })))));
    }

    [Fact]
    public void A_file_that_is_not_a_workbook_cannot_be_read()
    {
        var error = Assert.Throws<BusinessException>(() => workbook.Read([1, 2, 3, 4]));
        Assert.Equal("IMPORT_UNREADABLE", error.Code);
    }

    [Fact]
    public void Report_adds_result_and_note_columns_to_the_original_file()
    {
        var content = Filled(s => s.Cell(2, 1).Value = "KV-HP");
        var report = workbook.Report(content, new Dictionary<int, (string, string?)> { [2] = ("Lỗi", "Thiếu tên khu vực") });

        using var book = new XLWorkbook(new MemoryStream(report));
        var sheet = book.Worksheet("Khu vực");
        Assert.Equal(("Kết quả", "Ghi chú"), (sheet.Cell(1, 11).GetString(), sheet.Cell(1, 12).GetString()));
        Assert.Equal(("KV-HP", "Lỗi", "Thiếu tên khu vực"), (sheet.Cell(2, 1).GetString(), sheet.Cell(2, 11).GetString(), sheet.Cell(2, 12).GetString()));
        Assert.Single(workbook.Read(report));
    }

    private static string Message(BusinessException error) =>
        System.Text.Json.JsonSerializer.Serialize(error.Details, new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
