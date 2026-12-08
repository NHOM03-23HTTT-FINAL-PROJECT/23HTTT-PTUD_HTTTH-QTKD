using System.Text;
using ClosedXML.Excel;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Reports;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ReportWriterTests
{
    private static readonly ReportDocument Document = new("Lịch sử biến động khu vực KV-01", ["Người xuất: Trần Văn Ánh"],
        ["Thời điểm", "Hành động"], [["2026-11-01 10:00:00", "Tạm ngưng"], ["2026-11-02 08:30:00", "Kích hoạt lại"]]);

    [Fact]
    public void Xlsx_holds_title_meta_header_and_rows()
    {
        using var book = new XLWorkbook(new MemoryStream(new ReportWriter().Write(Document, ReportFormat.Xlsx)));
        var sheet = book.Worksheet(1);

        Assert.Equal("Lịch sử biến động khu vực KV-01", sheet.Cell(1, 1).GetString());
        Assert.Equal("Người xuất: Trần Văn Ánh", sheet.Cell(2, 1).GetString());
        Assert.Equal("Hành động", sheet.Cell(4, 2).GetString());
        Assert.Equal("Kích hoạt lại", sheet.Cell(6, 2).GetString());
    }

    [Fact]
    public void Pdf_is_generated()
    {
        var pdf = new ReportWriter().Write(Document, ReportFormat.Pdf);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}
