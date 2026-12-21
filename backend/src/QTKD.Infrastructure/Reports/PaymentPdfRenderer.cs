using System.Net;
using System.Text.RegularExpressions;
using QTKD.Application.Common;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace QTKD.Infrastructure.Reports;

/// <summary>Renders the payment document template, including archived HTML, into a portable PDF.</summary>
public sealed class PaymentPdfRenderer : IPaymentPdfRenderer
{
    static PaymentPdfRenderer() => QuestPDF.Settings.License = LicenseType.Community;

    private static MatchCollection Matches(string input, string pattern) =>
        Regex.Matches(input, pattern, RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(3));

    private static string Text(string html) => WebUtility.HtmlDecode(
        Regex.Replace(html, "<[^>]+>", "", RegexOptions.Singleline, TimeSpan.FromSeconds(3))).Trim();

    private static byte[] SignatureImage(string html)
    {
        var source = Matches(html, "\\bsrc\\s*=\\s*[\"'](data:image/(?:png|jpeg);base64,([^\"']+))[\"']")
            .Cast<Match>().FirstOrDefault();
        if (source is null) throw new BusinessException("INVALID_SIGNATURE_CANVAS", 422);
        return Convert.FromBase64String(source.Groups[2].Value);
    }

    private static readonly Regex SignerLabel = new(
        @"^(?<party>Đại diện (?:công ty|khách hàng))(?: · (?<title>.*?))?: (?<name>.*?) · (?<time>(?:Đã ký lúc|Ký lúc) .+)$",
        RegexOptions.Singleline, TimeSpan.FromSeconds(3));

    private static void SignatureCard(IContainer container, string label, byte[] image)
    {
        var parts = SignerLabel.Match(label);
        var company = label.StartsWith("Đại diện công ty", StringComparison.Ordinal);
        container.Column(card =>
        {
            card.Spacing(3);
            if (!parts.Success)
            {
                card.Item().Text(label);
                return;
            }
            card.Item().AlignCenter().Text(parts.Groups["party"].Value.ToUpperInvariant()).Bold();
            card.Item().AlignCenter().Text("(Ký và ghi rõ họ tên)").Italic();
            card.Item().Height(100).Layers(layers =>
            {
                layers.PrimaryLayer().AlignCenter().AlignMiddle().Image(image).FitArea();
                if (company)
                    layers.Layer().AlignCenter().AlignMiddle().TranslateX(-30).Width(90).Height(90).Image(CompanySeal.Png).FitArea();
            });
            card.Item().AlignCenter().Text(parts.Groups["time"].Value).FontSize(8).FontColor("#64748B");
            card.Item().AlignCenter().Text(parts.Groups["name"].Value).Bold();
            if (parts.Groups["title"].Success)
                card.Item().AlignCenter().Text(parts.Groups["title"].Value).Italic();
        });
    }

    public byte[] Render(string html)
    {
        // Only our static document elements are supported. Never execute HTML or fetch URLs.
        var body = Matches(html, @"<body\b[^>]*>(.*?)</body>").Cast<Match>().FirstOrDefault()?.Groups[1].Value
            ?? throw new BusinessException("SIGNED_FILE_FORMAT_UNSUPPORTED", 422);
        var blocks = Matches(body, @"<table\b[^>]*>.*?</table>|<(h1|h2|p)\b[^>]*>.*?</\1>|<img\b[^>]*>");
        if (blocks.Count == 0) throw new BusinessException("SIGNED_FILE_FORMAT_UNSUPPORTED", 422);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(28);
            page.DefaultTextStyle(style => style.FontSize(10));
            page.Content().Column(column =>
            {
                column.Spacing(8);
                for (var index = 0; index < blocks.Count; index++)
                {
                    var value = blocks[index].Value;
                    if (value.StartsWith("<p", StringComparison.OrdinalIgnoreCase) && index + 1 < blocks.Count &&
                        blocks[index + 1].Value.StartsWith("<img", StringComparison.OrdinalIgnoreCase))
                    {
                        // Keep each signer's identity and image together, with both parties side by side.
                        var signatures = new List<(string Label, byte[] Image)>();
                        do
                        {
                            signatures.Add((Text(blocks[index].Value), SignatureImage(blocks[index + 1].Value)));
                            index += 2;
                        } while (index + 1 < blocks.Count &&
                                 blocks[index].Value.StartsWith("<p", StringComparison.OrdinalIgnoreCase) &&
                                 blocks[index + 1].Value.StartsWith("<img", StringComparison.OrdinalIgnoreCase));
                        index--;
                        column.Item().PaddingTop(16).EnsureSpace(210).ShowEntire().Row(cards =>
                        {
                            cards.Spacing(24);
                            foreach (var signature in signatures)
                                SignatureCard(cards.RelativeItem(), signature.Label, signature.Image);
                        });
                    }
                    else if (value.StartsWith("<table", StringComparison.OrdinalIgnoreCase))
                    {
                        var rows = Matches(value, @"<tr\b[^>]*>(.*?)</tr>").Cast<Match>()
                            .Select(row => Matches(row.Groups[1].Value, @"<t[dh]\b[^>]*>(.*?)</t[dh]>")
                                .Cast<Match>().Select(cell => Text(cell.Groups[1].Value)).ToArray()).ToArray();
                        if (rows.Length == 0 || rows[0].Length == 0) continue;
                        var count = rows[0].Length;
                        if (rows.Any(row => row.Length != count)) throw new BusinessException("SIGNED_FILE_FORMAT_UNSUPPORTED", 422);
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                for (var i = 0; i < count; i++) columns.RelativeColumn(i == 0 ? 2.5f : 1);
                            });
                            table.Header(header =>
                            {
                                foreach (var cell in rows[0]) header.Cell().Background("#EAF0F8").Border(0.5f)
                                    .BorderColor("#CBD5E1").Padding(5).Text(cell).FontSize(9).Bold();
                            });
                            foreach (var row in rows.Skip(1))
                                foreach (var cell in row) table.Cell().Border(0.5f).BorderColor("#CBD5E1")
                                    .Padding(5).Text(cell).FontSize(9);
                        });
                    }
                    else if (value.StartsWith("<img", StringComparison.OrdinalIgnoreCase))
                    {
                        column.Item().Height(80).AlignLeft().Image(SignatureImage(value)).FitArea();
                    }
                    else
                    {
                        var text = Text(value);
                        if (text.Length == 0) continue;
                        if (value.StartsWith("<h2", StringComparison.OrdinalIgnoreCase))
                            column.Item().PaddingTop(10).Text(text).FontSize(13).Bold();
                        else if (value.StartsWith("<h1", StringComparison.OrdinalIgnoreCase)) column.Item().Text(text).FontSize(18).Bold();
                        else if (text.StartsWith("Mã phiên:", StringComparison.Ordinal)) column.Item().Text(text).FontSize(9).FontColor("#64748B");
                        else column.Item().Text(text);
                    }
                }
            });
            page.Footer().AlignRight().Text(text => { text.CurrentPageNumber(); text.Span(" / "); text.TotalPages(); });
        })).GeneratePdf();
    }
}
