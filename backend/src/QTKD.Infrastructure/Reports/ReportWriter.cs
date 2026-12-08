using ClosedXML.Excel;
using QTKD.Application.Common.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace QTKD.Infrastructure.Reports;

public sealed class ReportWriter : IReportWriter
{
    static ReportWriter() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Write(ReportDocument document, ReportFormat format) =>
        format == ReportFormat.Pdf ? Pdf(document) : Xlsx(document);

    private static byte[] Xlsx(ReportDocument document)
    {
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Báo cáo");
        sheet.Cell(1, 1).Value = document.Title;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        var row = 2;
        foreach (var line in document.Meta) sheet.Cell(row++, 1).Value = line;
        row++;
        for (var c = 0; c < document.Headers.Count; c++)
        {
            var cell = sheet.Cell(row, c + 1);
            cell.Value = document.Headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF7");
        }
        foreach (var values in document.Rows)
        {
            row++;
            for (var c = 0; c < values.Count; c++) sheet.Cell(row, c + 1).Value = values[c];
        }
        sheet.Columns(1, document.Headers.Count).AdjustToContents(1, row, 10, 60);
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }

    private static byte[] Pdf(ReportDocument document) =>
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(t => t.FontSize(8));
            page.Header().Column(col =>
            {
                col.Item().Text(document.Title).FontSize(13).Bold();
                foreach (var line in document.Meta) col.Item().Text(line);
                col.Item().PaddingBottom(6);
            });
            page.Content().Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    foreach (var _ in document.Headers) cols.RelativeColumn();
                });
                table.Header(header =>
                {
                    foreach (var title in document.Headers)
                        header.Cell().Background("#E8EEF7").Border(0.5f).Padding(3).Text(title).Bold();
                });
                foreach (var values in document.Rows)
                foreach (var value in values)
                    table.Cell().Border(0.5f).Padding(3).Text(value);
            });
            page.Footer().AlignRight().Text(t =>
            {
                t.CurrentPageNumber();
                t.Span(" / ");
                t.TotalPages();
            });
        })).GeneratePdf();
}
