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
                        column.Item().EnsureSpace(140).ShowEntire().Column(group =>
                        {
                            group.Spacing(8);
                            group.Item().Row(labels =>
                            {
                                labels.Spacing(20);
                                foreach (var signature in signatures) labels.RelativeItem().Text(signature.Label);
                            });
                            group.Item().Row(images =>
                            {
                                images.Spacing(20);
                                foreach (var signature in signatures)
                                {
                                    if (!signature.Label.StartsWith("Đại diện công ty", StringComparison.Ordinal))
                                    {
                                        images.RelativeItem().Height(80).AlignLeft().Image(signature.Image).FitArea();
                                        continue;
                                    }
                                    images.RelativeItem().Height(120).Layers(layers =>
                                    {
                                        layers.PrimaryLayer().AlignMiddle().AlignLeft().Height(80).Image(signature.Image).FitArea();
                                        layers.Layer().AlignLeft().PaddingLeft(50).Width(120).Height(120).Image(CompanySeal.Png).FitArea();
                                    });
                                }
                            });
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
                        var item = column.Item().Text(text);
                        if (value.StartsWith("<h1", StringComparison.OrdinalIgnoreCase)) item.FontSize(18).Bold();
                        else if (value.StartsWith("<h2", StringComparison.OrdinalIgnoreCase)) item.FontSize(13).Bold();
                    }
                }
            });
            page.Footer().AlignRight().Text(text => { text.CurrentPageNumber(); text.Span(" / "); text.TotalPages(); });
        })).GeneratePdf();
    }
}
