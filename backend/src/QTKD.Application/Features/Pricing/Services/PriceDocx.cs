using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;

namespace QTKD.Application.Features.Pricing;

/// <summary>
/// Builds the price list as a Word document with the standard library only (a .docx is a zip of three XML parts).
/// Layout: company heading, parties, price table, terms, and a response block the customer can fill in and sign.
/// </summary>
public static class PriceDocx
{
    private const string Font = "Arial";
    internal const int PageWidth = 9638; // A4 minus 2 cm margins, in twentieths of a point
    internal static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    internal static string X(string? v) => System.Security.SecurityElement.Escape(v ?? "") ?? "";

    internal static string Run(string text, bool bold = false, int size = 21, string? color = null, bool italic = false) =>
        $"<w:r><w:rPr><w:rFonts w:ascii=\"{Font}\" w:hAnsi=\"{Font}\" w:cs=\"{Font}\"/>{(bold ? "<w:b/>" : "")}{(italic ? "<w:i/>" : "")}" +
        $"{(color == null ? "" : $"<w:color w:val=\"{color}\"/>")}<w:sz w:val=\"{size}\"/></w:rPr><w:t xml:space=\"preserve\">{X(text)}</w:t></w:r>";

    internal static string Para(string runs, string align = "left", int after = 80, int before = 0) =>
        $"<w:p><w:pPr><w:spacing w:before=\"{before}\" w:after=\"{after}\"/><w:jc w:val=\"{align}\"/></w:pPr>{runs}</w:p>";

    internal static string Text(string text, bool bold = false, int size = 21, string align = "left", string? color = null, int after = 80, int before = 0, bool italic = false) =>
        Para(Run(text, bold, size, color, italic), align, after, before);

    internal static string Cell(int width, string content, string? fill = null, int span = 1) =>
        $"<w:tc><w:tcPr><w:tcW w:w=\"{width}\" w:type=\"dxa\"/>{(span > 1 ? $"<w:gridSpan w:val=\"{span}\"/>" : "")}" +
        $"{(fill == null ? "" : $"<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"{fill}\"/>")}<w:vAlign w:val=\"center\"/></w:tcPr>{content}</w:tc>";

    internal static string Table(int[] widths, IEnumerable<string> rows, bool borders = true)
    {
        var line = borders ? "<w:{0} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"94A3B8\"/>" : "<w:{0} w:val=\"nil\"/>";
        var b = string.Concat(new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(n => string.Format(line, n)));
        return $"<w:tbl><w:tblPr><w:tblW w:w=\"{widths.Sum()}\" w:type=\"dxa\"/><w:tblBorders>{b}</w:tblBorders><w:tblLayout w:type=\"fixed\"/>" +
               "<w:tblCellMar><w:top w:w=\"60\" w:type=\"dxa\"/><w:left w:w=\"100\" w:type=\"dxa\"/><w:bottom w:w=\"60\" w:type=\"dxa\"/><w:right w:w=\"100\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr>" +
               $"<w:tblGrid>{string.Concat(widths.Select(w => $"<w:gridCol w:w=\"{w}\"/>"))}</w:tblGrid>{string.Concat(rows)}</w:tbl>";
    }

    internal static string Row(params string[] cells) => $"<w:tr><w:trPr><w:cantSplit/></w:trPr>{string.Concat(cells)}</w:tr>";

    public static byte[] Build(PriceListView p, string exportedAt, bool official = false)
    {
        var body = new StringBuilder();
        body.Append(Text("ABC LOGISTICS", bold: true, size: 30, color: "1D4ED8", after: 0));
        body.Append(Text("Công ty Cổ phần Logistics ABC · Phòng Kinh doanh", size: 18, color: "475569", after: 240));
        body.Append(Text("BẢNG GIÁ DỊCH VỤ LOGISTICS", bold: true, size: 36, align: "center", after: 60));
        body.Append(Text($"Số: {p.Code} · Phiên bản nội dung {p.Version} · Lập ngày {TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(p.CreatedAt, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")):dd/MM/yyyy}", size: 19, align: "center", color: "475569", after: 240));

        // Parties
        int[] info = [2300, 7338];
        string Info(string label, string value) => Row(Cell(info[0], Text(label, bold: true, after: 0), "F1F5F9"), Cell(info[1], Text(value, after: 0)));
        body.Append(Table(info, [
            Info("Khách hàng", $"{p.CustomerName} ({p.CustomerCode})"),
            Info("Hợp đồng", $"{p.ContractCode} · {p.ContractTitle}"),
            Info("Thời hạn hợp đồng", $"{p.ContractStart:dd/MM/yyyy} – {p.ContractEnd:dd/MM/yyyy}"),
            Info("Hiệu lực bảng giá", $"Từ {p.EffectiveFrom:dd/MM/yyyy} đến {p.EffectiveTo:dd/MM/yyyy}"),
            Info("Người lập", p.CreatedByName)]));

        // Lines
        body.Append(Text("I. BẢNG ĐƠN GIÁ", bold: true, size: 23, before: 280, after: 100));
        // Only price lists made before prices became per service still name areas.
        var byArea = p.Lines.Any(l => l.AreaName != null);
        int[] w = byArea ? [560, 2700, 1700, 1000, 1500, 700, 1478] : [560, 4400, 0, 1000, 1500, 700, 1478];
        string Head(int i, string t, string align = "left") => Cell(w[i], Text(t, bold: true, size: 19, align: align, color: "FFFFFF", after: 0), "1E3A8A");
        var rows = new List<string> { Row(Head(0, "STT", "center"), Head(1, "Loại dịch vụ"), byArea ? Head(2, "Khu vực") : "", Head(3, "ĐVT"), Head(4, "Đơn giá (₫)", "right"), Head(5, "VAT", "right"), Head(6, "Sau thuế (₫)", "right")) };
        for (var i = 0; i < p.Lines.Count; i++)
        {
            var l = p.Lines[i];
            var fill = i % 2 == 1 ? "F8FAFC" : null;
            string C(int c, string t, string align = "left") => Cell(w[c], Text(t, size: 19, align: align, after: 0), fill);
            rows.Add(Row(C(0, (i + 1).ToString(), "center"), C(1, l.ServiceName), byArea ? C(2, l.AreaName ?? "—") : "", C(3, l.Unit),
                C(4, l.UnitPrice.ToString("#,##0.##", Vi), "right"), C(5, $"{l.TaxRate:0.##}%", "right"),
                C(6, decimal.Round(l.UnitPrice * (1 + l.TaxRate / 100m), 2).ToString("#,##0.##", Vi), "right")));
        }
        body.Append(Table(w.Where(width => width > 0).ToArray(), rows));

        // Terms
        body.Append(Text("II. ĐIỀU KHOẢN ÁP DỤNG", bold: true, size: 23, before: 280, after: 100));
        foreach (var t in new[]
        {
            $"Bảng giá áp dụng cho dịch vụ theo hợp đồng {p.ContractCode}, trong thời gian hiệu lực nêu trên.",
            "Đơn giá chưa bao gồm thuế giá trị gia tăng; cột \"Sau thuế\" đã cộng thuế suất tương ứng.",
            "Đơn giá tính theo đơn vị tính ghi ở từng dòng; sản lượng thực tế được ghi nhận khi phát sinh dịch vụ.",
            official ? "Bảng giá đã được phê duyệt. Thời gian áp dụng ghi trên bảng giá." : "Bảng giá này là bản dự thảo và chỉ có giá trị áp dụng sau khi hai bên xác nhận và được phê duyệt.",
        })
            body.Append(Text("• " + t, size: 19, after: 40));

        if (!official)
        {
            // Customer response block
            body.Append(Text("III. XÁC NHẬN CỦA KHÁCH HÀNG", bold: true, size: 23, before: 280, after: 100));
            body.Append(Text("Quý khách vui lòng đánh dấu lựa chọn, ghi lý do (nếu không đồng ý), ký tên và gửi lại cho ABC Logistics.", size: 19, color: "475569", after: 100));
            int[] resp = [4819, 4819];
            body.Append(Table(resp, [
                Row(Cell(resp[0], Text("☐  ĐỒNG Ý với nội dung bảng giá", bold: true, after: 0)), Cell(resp[1], Text("☐  KHÔNG ĐỒNG Ý", bold: true, after: 0))),
                Row(Cell(PageWidth, Text("Lý do / đề nghị điều chỉnh:", bold: true, size: 19, after: 700), span: 2)),
                Row(Cell(resp[0], Text("Ngày phản hồi: ____ / ____ / ________", size: 19, after: 0, before: 60)),
                    Cell(resp[1], Text("Người đại diện (ký, ghi rõ họ tên, đóng dấu):", size: 19, after: 900, before: 60)))]));
        }

        body.Append(Text($"{p.Code} · v{p.Version} · xuất lúc {exportedAt}", size: 16, color: "94A3B8", align: "center", before: 240, after: 0));

        return Package(body.ToString());
    }

    /// <summary>Wraps body XML into a minimal .docx package (A4, 2 cm margins).</summary>
    internal static byte[] Package(string body)
    {
        var document = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" +
                       body +
                       "<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"708\" w:footer=\"708\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>";

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string content)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
            Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Add("word/document.xml", document);
        }
        return stream.ToArray();
    }
}
