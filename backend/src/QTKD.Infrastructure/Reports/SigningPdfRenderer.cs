using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using QTKD.Application.Common;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace QTKD.Infrastructure.Reports;

/// <summary>Renders the signed contract/appendix document produced by SigningDocumentHtml into an A4 PDF.</summary>
public sealed class SigningPdfRenderer : ISigningPdfRenderer
{
    static SigningPdfRenderer() => QuestPDF.Settings.License = LicenseType.Community;

    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);
    private static readonly HashSet<string> VoidTags = ["br", "img", "meta", "hr", "input"];
    private static readonly HashSet<string> BlockTags = ["article", "div", "p", "h1", "h2", "h3", "h4", "ul", "table"];

    private sealed class Node(string tag, string cssClass = "", Dictionary<string, string>? attributes = null, string? text = null)
    {
        public string Tag { get; } = tag;
        public string Class { get; } = cssClass;
        public Dictionary<string, string> Attributes { get; } = attributes ?? [];
        public string? Text { get; } = text;
        public List<Node> Children { get; } = [];
        public bool Has(string name) => (" " + Class + " ").Contains(" " + name + " ", StringComparison.Ordinal);
    }

    private readonly record struct Style(bool Bold = false, bool Italic = false, float? Size = null, bool Upper = false, string? Color = null);

    private readonly record struct Run(string Text, Style Style);

    private enum Align { Left, Center }

    public byte[] Render(string html)
    {
        var root = Parse(html);
        var blocks = root.Children.SelectMany(Flatten).Where(IsBlock).ToList();
        if (blocks.Count == 0) throw new BusinessException("SIGNED_FILE_FORMAT_UNSUPPORTED", 422);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(45);
            page.DefaultTextStyle(style => style.FontSize(11).LineHeight(1.35f));
            page.Content().Column(column =>
            {
                column.Spacing(8);
                foreach (var node in blocks)
                    column.Item().Element(container => Block(container, node));
            });
            page.Footer().AlignCenter().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(9).FontColor("#64748B"));
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }

    private static IEnumerable<Node> Flatten(Node node) => node.Tag == "html" ? node.Children.SelectMany(Flatten) : [node];

    private static bool IsBlock(Node node) => BlockTags.Contains(node.Tag);

    private static Node Parse(string html)
    {
        html = Regex.Replace(html, @"<(style|title|script)\b.*?</\1>|<!--.*?-->|<!doctype[^>]*>", "",
            RegexOptions.Singleline | RegexOptions.IgnoreCase, RegexTimeout);
        var root = new Node("root");
        var stack = new Stack<Node>();
        stack.Push(root);
        foreach (Match match in Regex.Matches(html, @"<(/?)([a-zA-Z][a-zA-Z0-9]*)((?:[^>""']|""[^""]*""|'[^']*')*)>|[^<]+",
                     RegexOptions.None, RegexTimeout))
        {
            if (!match.Groups[2].Success)
            {
                stack.Peek().Children.Add(new Node("#text", text: WebUtility.HtmlDecode(match.Value)));
                continue;
            }
            var tag = match.Groups[2].Value.ToLowerInvariant();
            if (match.Groups[1].Value == "/")
            {
                if (stack.Count > 1 && stack.Any(open => open.Tag == tag))
                    while (stack.Pop().Tag != tag) { }
                continue;
            }
            var attributes = Regex.Matches(match.Groups[3].Value, @"([a-zA-Z][\w-]*)\s*=\s*""([^""]*)""", RegexOptions.None, RegexTimeout)
                .ToDictionary(attribute => attribute.Groups[1].Value.ToLowerInvariant(), attribute => WebUtility.HtmlDecode(attribute.Groups[2].Value),
                    StringComparer.Ordinal);
            var node = new Node(tag, attributes.GetValueOrDefault("class", ""), attributes);
            stack.Peek().Children.Add(node);
            if (!VoidTags.Contains(tag)) stack.Push(node);
        }
        return root;
    }

    private static IEnumerable<Node> Descendants(Node node, string tag) =>
        node.Children.SelectMany(child => (child.Tag == tag ? [child] : Enumerable.Empty<Node>()).Concat(Descendants(child, tag)));

    private static string Plain(Node node) =>
        node.Tag == "#text" ? node.Text! : node.Tag == "br" ? "\n" : string.Concat(node.Children.Select(Plain));

    private void Block(IContainer container, Node node)
    {
        switch (node.Tag)
        {
            case "table":
                Table(container, node);
                break;
            case "ul":
                container.Column(column =>
                {
                    column.Spacing(2);
                    foreach (var item in node.Children.Where(child => child.Tag == "li"))
                        column.Item().Row(row =>
                        {
                            row.ConstantItem(14).Text("•");
                            row.RelativeItem().Element(cell => Paragraph(cell, item));
                        });
                });
                break;
            case "div" when node.Has("sign-grid"):
                container.EnsureSpace(170).ShowEntire().Row(row =>
                {
                    row.Spacing(24);
                    foreach (var party in node.Children.Where(child => child.Tag == "div"))
                        row.RelativeItem().Element(cell => SignParty(cell, party));
                });
                break;
            case "article" or "div" when node.Children.Any(IsBlock) && !node.Has("terms"):
                container.PaddingTop(node.Has("party") ? 4 : 0).Column(column =>
                {
                    column.Spacing(node.Tag == "article" ? 6 : 3);
                    foreach (var child in node.Children.Where(IsBlock)) column.Item().Element(cell => Block(cell, child));
                });
                break;
            default:
                Paragraph(container, node);
                break;
        }
    }

    private static (Style Style, Align Align, float Top, bool Preformatted) Look(Node node) => node switch
    {
        _ when node.Has("nation") || node.Has("motto") => (new(Bold: true), Align.Center, 0, false),
        _ when node.Has("doc-title") => (new(Bold: true, Size: 15, Upper: true), Align.Center, 12, false),
        _ when node.Has("doc-sub") => (new(Italic: true), Align.Center, 0, false),
        _ when node.Has("doc-no") => (default, Align.Center, 0, false),
        _ when node.Has("intro") => (new(Italic: true), Align.Left, 6, false),
        _ when node.Has("muted") || node.Has("evidence") => (new(Italic: true, Size: 9, Color: "#64748B"), Align.Left, 0, false),
        _ when node.Has("role") => (new(Bold: true, Upper: true), Align.Center, 0, false),
        _ when node.Has("hint") => (new(Italic: true), Align.Center, 0, false),
        _ when node.Has("signer") => (new(Bold: true), Align.Center, 0, false),
        _ when node.Has("terms") => (default, Align.Left, 0, true),
        _ when node.Tag == "h1" => (new(Bold: true, Size: 16), Align.Left, 4, false),
        _ when node.Tag == "h2" => (new(Bold: true, Size: 13), Align.Left, 6, false),
        _ when node.Tag == "h3" => (new(Bold: true, Size: 12), Align.Left, 8, false),
        _ when node.Tag == "h4" => (new(Bold: true, Size: 11), Align.Left, 4, false),
        _ => (default, Align.Left, 0, false),
    };

    private void Paragraph(IContainer container, Node node, bool? centered = null)
    {
        var (style, align, top, preformatted) = Look(node);
        var runs = Runs(node, style, preformatted);
        if (runs.Count == 0) return;
        container.PaddingTop(top).Text(text =>
        {
            if (centered ?? align == Align.Center) text.AlignCenter();
            foreach (var run in runs)
            {
                var span = text.Span(run.Style.Upper ? run.Text.ToUpperInvariant() : run.Text);
                if (run.Style.Bold) span.Bold();
                if (run.Style.Italic) span.Italic();
                if (run.Style.Size is { } size) span.FontSize(size);
                if (run.Style.Color is { } color) span.FontColor(color);
            }
        });
    }

    private static List<Run> Runs(Node node, Style style, bool preformatted)
    {
        var runs = new List<Run>();
        Collect(node, style, preformatted, runs);
        if (!preformatted)
        {
            // HTML whitespace rules: collapse runs of spaces and drop the space around line breaks and block edges.
            for (var i = 0; i < runs.Count; i++)
                runs[i] = runs[i] with { Text = Regex.Replace(runs[i].Text, @"[ \t\r\n]+", " ", RegexOptions.None, RegexTimeout) };
            if (runs.Count > 0) runs[0] = runs[0] with { Text = runs[0].Text.TrimStart() };
            if (runs.Count > 0) runs[^1] = runs[^1] with { Text = runs[^1].Text.TrimEnd() };
        }
        return runs.Where(run => run.Text.Length > 0).ToList();
    }

    private static void Collect(Node node, Style style, bool preformatted, List<Run> runs)
    {
        foreach (var child in node.Children)
        {
            if (child.Tag == "#text") runs.Add(new Run(child.Text!, style));
            else if (child.Tag == "br") runs.Add(new Run("\n", style));
            else if (IsBlock(child) && child.Tag != "ul") { runs.Add(new Run("\n", style)); Collect(child, style, preformatted, runs); }
            else
            {
                var inner = child.Tag switch
                {
                    "strong" or "b" => style with { Bold = true },
                    "em" or "i" => style with { Italic = true },
                    "small" => style with { Size = 9, Color = "#64748B" },
                    _ when child.Has("party-name") => style with { Bold = true, Upper = true },
                    _ => style,
                };
                Collect(child, inner, preformatted, runs);
            }
        }
    }

    private void SignParty(IContainer container, Node party) => container.Column(column =>
    {
        column.Spacing(3);
        foreach (var child in party.Children.Where(IsBlock))
            column.Item().Element(cell =>
            {
                if (child.Has("sign-slot")) SignSlot(cell, child);
                else Paragraph(cell, child);
            });
    });

    private static void SignSlot(IContainer container, Node slot)
    {
        var images = Descendants(slot, "img").ToList();
        var hasSeal = images.Any(image => image.Attributes.GetValueOrDefault("alt", "").StartsWith("Dấu", StringComparison.Ordinal));
        var signature = images.FirstOrDefault(image => !image.Attributes.GetValueOrDefault("alt", "").StartsWith("Dấu", StringComparison.Ordinal));
        var stamp = string.Concat(Descendants(slot, "small").Select(Plain)).Trim();
        container.Column(column =>
        {
            column.Item().Height(100).Layers(layers =>
            {
                layers.PrimaryLayer().AlignCenter().AlignMiddle().Element(cell =>
                {
                    if (signature is not null) cell.Image(Decode(signature)).FitArea();
                });
                if (hasSeal)
                    layers.Layer().AlignCenter().AlignMiddle().TranslateX(-30).Width(90).Height(90).Image(CompanySeal.Png).FitArea();
            });
            if (stamp != "") column.Item().AlignCenter().Text(Stamp(stamp)).FontSize(8).FontColor("#64748B");
        });
    }

    private static string Stamp(string value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)
            ? at.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) + " (UTC)" : value;

    private static byte[] Decode(Node image)
    {
        var match = Regex.Match(image.Attributes.GetValueOrDefault("src", ""), @"^data:image/(?:png|jpeg);base64,([A-Za-z0-9+/=]+)$",
            RegexOptions.None, RegexTimeout);
        if (!match.Success) throw new BusinessException("INVALID_SIGNATURE_CANVAS", 422);
        return Convert.FromBase64String(match.Groups[1].Value);
    }

    private void Table(IContainer container, Node table)
    {
        var rows = Descendants(table, "tr")
            .Select(row => row.Children.Where(cell => cell.Tag is "th" or "td").ToList()).Where(row => row.Count > 0).ToList();
        if (rows.Count == 0) return;
        var columns = rows.Max(row => row.Count);
        var headed = rows[0].All(cell => cell.Tag == "th");
        static IContainer Box(IContainer cell, bool head) =>
            cell.Border(0.5f).BorderColor("#94A3B8").Background(head ? "#F1F5F9" : "#FFFFFF").Padding(4);
        container.Table(grid =>
        {
            grid.ColumnsDefinition(definition =>
            {
                for (var i = 0; i < columns; i++)
                {
                    if (headed && Plain(rows[0][i]).Trim() == "STT") definition.ConstantColumn(30);
                    else definition.RelativeColumn();
                }
            });
            void Cells(List<Node> cells, bool head, Func<IContainer> next)
            {
                for (var i = 0; i < columns; i++)
                {
                    var cell = i < cells.Count ? cells[i] : null;
                    var box = Box(next(), head);
                    if (cell is null) box.Text("");
                    else Paragraph(box.DefaultTextStyle(style => head ? style.FontSize(10).Bold() : style.FontSize(10)), cell, head || cell.Has("c"));
                }
            }
            if (headed) grid.Header(header => Cells(rows[0], true, header.Cell));
            foreach (var row in rows.Skip(headed ? 1 : 0)) Cells(row, false, grid.Cell);
        });
    }
}
