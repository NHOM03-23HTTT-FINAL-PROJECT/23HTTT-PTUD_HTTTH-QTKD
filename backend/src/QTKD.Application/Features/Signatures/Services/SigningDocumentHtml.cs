using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace QTKD.Application.Features.Signatures;

/// <summary>Renders the pinned signing snapshot as a Vietnamese contract/appendix document.</summary>
public static class SigningDocumentHtml
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>Shared print-like styles for the signing page and the signed evidence file.</summary>
    public const string Styles = """
.doc{font-family:'Times New Roman',Times,serif;font-size:17px;line-height:1.6;color:#111827;background:#fff;padding:48px 56px;border:1px solid #e2e8f0;box-shadow:0 1px 3px rgba(15,23,42,.08)}
.doc p{margin:4px 0;color:inherit}.doc .nation{text-align:center;font-weight:700;margin:0}.doc .motto{text-align:center;font-weight:700;margin:0}
.doc .motto span{border-bottom:1px solid currentColor;padding-bottom:2px}.doc .doc-title{text-align:center;font-size:22px;font-weight:700;margin:28px 0 4px;text-transform:uppercase}
.doc .doc-sub{text-align:center;font-style:italic;margin:0}.doc .doc-no{text-align:center;margin:0 0 20px}.doc .intro{font-style:italic;margin:16px 0}
.doc h3{font-size:17px;margin:20px 0 6px;font-weight:700}.doc h4{font-size:16px;margin:12px 0 4px;font-weight:600}.doc .party{margin:12px 0}.doc .party-name{font-weight:700;text-transform:uppercase}
.doc table{width:100%;border-collapse:collapse;margin:8px 0;font-size:16px}.doc th,.doc td{border:1px solid #475569;padding:6px 8px;text-align:left;vertical-align:top}
.doc th{background:#f1f5f9;text-align:center}.doc td.c{text-align:center}.doc .terms{white-space:pre-wrap;overflow-wrap:anywhere;font-family:inherit;margin:4px 0}
.doc .muted{color:#64748b;font-style:italic}.doc .sign-grid{display:grid;grid-template-columns:1fr 1fr;gap:24px;margin-top:36px;text-align:center}
.doc .sign-grid .role{font-weight:700;text-transform:uppercase;margin:0}.doc .sign-grid .hint{font-style:italic;margin:0 0 8px}
.doc .sign-slot{min-height:110px;display:flex;align-items:center;justify-content:center}.doc .sign-slot img{max-width:100%;max-height:120px}
.doc .sign-grid .signer{font-weight:700;margin:0}
@media(max-width:600px){.doc{padding:20px 16px;font-size:16px}.doc .sign-grid{grid-template-columns:1fr}}
""";

    public static string RenderSnapshot(string snapshot) => Render(snapshot, null, null);

    /// <summary>Renders the document; optional signature HTML is placed in each party's signing block.</summary>
    public static string Render(string snapshot, string? companySignature, string? customerSignature)
    {
        using var json = JsonDocument.Parse(snapshot);
        var root = json.RootElement;
        var html = new StringBuilder();
        var document = Obj(root, "document");
        var appendix = Obj(root, "appendix");
        var isAppendix = appendix is not null;
        var exit = Text(root, "exit");
        var isExit = exit != "";
        var parties = Obj(root, "signingParties");
        var company = parties is { } p1 ? Obj(p1, "company") : null;
        var identity = company is { } c1 ? Obj(c1, "identity") : null;
        var signer = parties is { } p2 ? Obj(p2, "customer") : null;
        var customer = ParseCustomer(document);

        html.Append("<article class=\"doc\">");
        html.Append("<p class=\"nation\">CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM</p><p class=\"motto\"><span>Độc lập - Tự do - Hạnh phúc</span></p>");
        html.Append($"<p class=\"doc-title\">{(isExit ? exit == "CancellationAgreement" ? "Thỏa thuận hủy ngang hợp đồng" : "Biên bản chấm dứt hợp đồng"
            : isAppendix ? "Phụ lục hợp đồng" : "Hợp đồng dịch vụ")}</p>");
        var title = Text(document, "Title");
        if (title != "") html.Append($"<p class=\"doc-sub\">{E(title)}</p>");
        var code = Text(document, "ContractCode");
        html.Append("<p class=\"doc-no\">");
        if (code != "") html.Append($"Số: {E(code)}");
        var parentCode = Text(root, "parentCode");
        if ((isAppendix || isExit) && parentCode != "") html.Append($"<br>Kèm theo Hợp đồng số: {E(parentCode)}");
        html.Append("</p>");
        html.Append("<p class=\"intro\">Hôm nay, các bên gồm có:</p>");

        // Bên A: doanh nghiệp cung cấp dịch vụ.
        html.Append("<div class=\"party\"><p><strong>BÊN A (BÊN CUNG CẤP DỊCH VỤ):</strong> <span class=\"party-name\">")
            .Append(E(Or(Text(identity, "Name"), "—"))).Append("</span></p>");
        Line(html, "Mã số thuế", Text(identity, "TaxCode"));
        Line(html, "Địa chỉ", Text(identity, "Address"));
        Line(html, "Email", Text(identity, "Email"));
        Line(html, "Người đại diện", Text(company, "name"));
        Line(html, "Email nhận liên kết ký", Text(company, "email"));
        html.Append("</div>");

        // Bên B: khách hàng.
        html.Append("<div class=\"party\"><p><strong>BÊN B (KHÁCH HÀNG):</strong> <span class=\"party-name\">")
            .Append(E(Or(Text(customer, "name", "Name"), "—"))).Append("</span></p>");
        Line(html, "Mã số thuế", Text(customer, "taxCode", "TaxCode"));
        Line(html, "Địa chỉ", Text(customer, "address", "Address"));
        Line(html, "Điện thoại", Text(customer, "phone", "Phone"));
        var representative = Text(signer, "name");
        var representativeTitle = Text(signer, "title");
        Line(html, "Người đại diện", representative == "" ? "" : representative + (representativeTitle == "" ? "" : $" — Chức vụ: {representativeTitle}"));
        Line(html, "Email nhận liên kết ký", Text(signer, "email"));
        html.Append("</div>");

        html.Append(isExit ? "<p class=\"intro\">Hai bên thống nhất kết thúc hợp đồng nêu trên với các nội dung sau:</p>"
            : isAppendix
            ? "<p class=\"intro\">Hai bên thống nhất ký kết phụ lục này để điều chỉnh hợp đồng nêu trên với các nội dung sau:</p>"
            : "<p class=\"intro\">Hai bên thống nhất ký kết hợp đồng với các điều khoản sau:</p>");

        var article = 0;
        string Article(string name) => $"<h3>Điều {++article}. {E(name)}</h3>";
        if (isExit) RenderExit(html, Text(document, "Content"), Article);
        else if (isAppendix) RenderAppendix(html, root, appendix!.Value, Article);
        else RenderContract(html, root, document, Article);
        if (!isExit) RenderPriceLists(html, root, Article);

        if (root.TryGetProperty("attachments", out var attachments) && attachments.ValueKind == JsonValueKind.Array && attachments.GetArrayLength() > 0)
        {
            html.Append(Article("Tài liệu đính kèm"));
            html.Append("<p>Các tài liệu sau là bộ phận không tách rời của văn bản này:</p><ul>");
            foreach (var attachment in attachments.EnumerateArray())
                html.Append($"<li>{E(Text(attachment, "FileName"))}</li>");
            html.Append("</ul>");
        }
        html.Append(Article("Điều khoản thi hành"));
        html.Append(isExit
            ? "<p>Văn bản có hiệu lực kể từ thời điểm hai bên hoàn tất ký kết. Các nghĩa vụ nêu trên được thực hiện theo thời hạn đã thống nhất.</p>"
            : isAppendix
            ? "<p>Phụ lục này là bộ phận không tách rời của hợp đồng nêu trên. Các nội dung khác của hợp đồng không được điều chỉnh tại phụ lục này giữ nguyên hiệu lực.</p>"
            : "<p>Hợp đồng có hiệu lực kể từ thời điểm hai bên hoàn tất ký kết theo thời hạn nêu tại văn bản này.</p>");
        html.Append("<p class=\"muted\">Văn bản được ký mô phỏng trên bảng trắng; không phải chữ ký số có chứng thư.</p>");

        html.Append("<div class=\"sign-grid\">");
        SignBlock(html, "Đại diện Bên A", Text(company, "name"), companySignature);
        SignBlock(html, "Đại diện Bên B", representative, customerSignature);
        html.Append("</div></article>");
        return html.ToString();
    }

    private static void RenderExit(StringBuilder html, string content, Func<string, string> article)
    {
        var table = new List<string[]>();
        void Flush()
        {
            if (table.Count == 0) return;
            html.Append("<table><thead><tr>").Append(string.Concat(table[0].Select(cell => $"<th>{E(cell)}</th>"))).Append("</tr></thead><tbody>");
            foreach (var row in table.Skip(1)) html.Append("<tr>").Append(string.Concat(row.Select(cell => $"<td>{E(cell)}</td>"))).Append("</tr>");
            html.Append("</tbody></table>");
            table.Clear();
        }
        foreach (var line in content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith('|') && line.EndsWith('|') && line.Length > 1)
            {
                table.Add(line[1..^1].Split('|').Select(cell => cell.Trim()).ToArray());
                continue;
            }
            Flush();
            if (line.StartsWith("Điều ") && line.IndexOf(". ", StringComparison.Ordinal) is var dot and > 0)
                html.Append(article(line[(dot + 2)..]));
            else if (line.StartsWith("## ")) html.Append($"<h4>{E(line[3..])}</h4>");
            else html.Append($"<p>{E(line)}</p>");
        }
        Flush();
    }

    private static void RenderContract(StringBuilder html, JsonElement root, JsonElement? document, Func<string, string> article)
    {
        if (root.TryGetProperty("services", out var services) && services.ValueKind == JsonValueKind.Array && services.GetArrayLength() > 0)
        {
            html.Append(article("Phạm vi dịch vụ"));
            html.Append("<p>Bên A cung cấp cho Bên B các dịch vụ sau:</p><table><thead><tr><th>STT</th><th>Mã dịch vụ</th><th>Tên dịch vụ</th><th>Đơn vị tính</th><th>Khu vực</th></tr></thead><tbody>");
            var no = 0;
            foreach (var item in services.EnumerateArray())
                html.Append($"<tr><td class=\"c\">{++no}</td><td>{E(Text(item, "ServiceCode"))}</td><td>{E(Text(item, "ServiceName"))}</td><td class=\"c\">{E(Text(item, "Unit"))}</td><td>{E(Text(item, "AreaNameSnapshot", "AreaName"))}</td></tr>");
            html.Append("</tbody></table>");
        }
        html.Append(article("Thời hạn hợp đồng"));
        var end = root.TryGetProperty("resolvedApplicableUntil", out var resolved) && resolved.ValueKind != JsonValueKind.Null
            ? Text(root, "resolvedApplicableUntil") : Text(document, "EndDate");
        html.Append($"<p>Từ ngày <strong>{E(Date(Text(document, "StartDate")))}</strong> đến ngày <strong>{E(Date(end))}</strong>.</p>");
        html.Append(article("Giá trị hợp đồng và thanh toán"));
        Line(html, "Giá trị hợp đồng", Money(document));
        var payment = Text(document, "PaymentTerms");
        if (payment != "") html.Append($"<p>Điều khoản thanh toán:</p><div class=\"terms\">{E(payment)}</div>");
        var content = Text(document, "Content");
        if (content != "")
        {
            html.Append(article("Nội dung và điều khoản khác"));
            html.Append($"<div class=\"terms\">{E(content)}</div>");
        }
    }

    private static void RenderAppendix(StringBuilder html, JsonElement root, JsonElement appendix, Func<string, string> article)
    {
        var reason = Text(appendix, "Reason");
        if (reason != "")
        {
            html.Append(article("Lý do lập phụ lục"));
            html.Append($"<div class=\"terms\">{E(reason)}</div>");
        }
        html.Append(article("Nội dung điều chỉnh"));
        var rows = new List<(string Name, string Before, string After)>();
        var oldEnd = Text(appendix, "OriginalEndDate");
        var newEnd = Text(appendix, "NewContractEndDate");
        if (newEnd != "") rows.Add(("Thời hạn hợp đồng", oldEnd == "" ? "" : $"Đến ngày {Date(oldEnd)}", $"Đến ngày {Date(newEnd)}"));
        var termsBefore = Text(appendix, "TermsBefore");
        var termsAfter = Text(appendix, "TermsAfter");
        if (termsBefore != "" || termsAfter != "") rows.Add(("Điều khoản", termsBefore, termsAfter));
        var otherBefore = Text(appendix, "OtherBefore");
        var otherAfter = Text(appendix, "OtherAfter");
        if (otherBefore != "" || otherAfter != "") rows.Add((Or(Text(appendix, "OtherName"), "Nội dung khác"), otherBefore, otherAfter));
        if (rows.Count > 0)
        {
            html.Append("<table><thead><tr><th>Nội dung</th><th>Trước điều chỉnh</th><th>Sau điều chỉnh</th></tr></thead><tbody>");
            foreach (var row in rows)
                html.Append($"<tr><td>{E(row.Name)}</td><td class=\"terms\">{E(row.Before)}</td><td class=\"terms\">{E(row.After)}</td></tr>");
            html.Append("</tbody></table>");
        }
        if (root.TryGetProperty("adjustmentServices", out var changes) && changes.ValueKind == JsonValueKind.Array && changes.GetArrayLength() > 0)
        {
            html.Append("<p>Điều chỉnh dịch vụ và khu vực:</p><table><thead><tr><th>STT</th><th>Hình thức</th><th>Dịch vụ</th><th>Khu vực</th></tr></thead><tbody>");
            var no = 0;
            foreach (var item in changes.EnumerateArray())
                html.Append($"<tr><td class=\"c\">{++no}</td><td>{(Text(item, "Operation") == "remove" ? "Loại bỏ" : "Bổ sung")}</td><td>{E(Text(item, "ServiceName"))}</td><td>{E(Text(item, "AreaName", "AreaNameSnapshot"))}</td></tr>");
            html.Append("</tbody></table>");
        }
        if (rows.Count == 0 && changes.ValueKind != JsonValueKind.Array) html.Append("<p class=\"muted\">Không có nội dung điều chỉnh được ghi nhận.</p>");
        html.Append(article("Hiệu lực của phụ lục"));
        var until = root.TryGetProperty("resolvedApplicableUntil", out var resolved) && resolved.ValueKind != JsonValueKind.Null
            ? Text(root, "resolvedApplicableUntil") : Text(appendix, "ApplicableUntil");
        var from = Text(appendix, "EffectiveFrom");
        html.Append($"<p>Phụ lục có hiệu lực từ ngày <strong>{E(Or(Date(from), "—"))}</strong>")
            .Append(until == "" ? "." : $" đến ngày <strong>{E(Date(until))}</strong>.").Append("</p>");
    }

    private static void RenderPriceLists(StringBuilder html, JsonElement root, Func<string, string> article)
    {
        if (!root.TryGetProperty("priceLists", out var lists) || lists.ValueKind != JsonValueKind.Array || lists.GetArrayLength() == 0) return;
        html.Append(article("Bảng giá áp dụng"));
        foreach (var list in lists.EnumerateArray())
        {
            html.Append($"<h4>Bảng giá {E(Text(list, "Code"))} · phiên bản {E(Text(list, "VersionNo"))}</h4>");
            html.Append($"<p>Áp dụng từ ngày <strong>{E(Date(Text(list, "EffectiveFrom")))}</strong> đến ngày <strong>{E(Date(Text(list, "EffectiveTo")))}</strong>.</p>");
            var rows = list.TryGetProperty("Lines", out var lines) && lines.ValueKind == JsonValueKind.Array ? lines.EnumerateArray().ToArray() : [];
            // Only price lists made before prices became per service still name areas.
            var byArea = rows.Any(line => Text(line, "Area") != "");
            html.Append($"<table><thead><tr><th>STT</th><th>Dịch vụ</th>{(byArea ? "<th>Khu vực</th>" : "")}<th>Đơn vị tính</th><th>Đơn giá (đồng)</th><th>Thuế GTGT</th></tr></thead><tbody>");
            var no = 0;
            foreach (var line in rows)
                html.Append($"<tr><td class=\"c\">{++no}</td><td>{E(Text(line, "Service"))}</td>{(byArea ? $"<td>{E(Or(Text(line, "Area"), "Toàn hợp đồng"))}</td>" : "")}" +
                    $"<td class=\"c\">{E(Text(line, "Unit"))}</td><td class=\"c\">{E(Number(line, "UnitPrice", "N0"))}</td><td class=\"c\">{E(Number(line, "TaxRate", "0.##"))}%</td></tr>");
            html.Append("</tbody></table>");
        }
    }

    private static string Number(JsonElement element, string property, string format) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)
            ? number.ToString(format, Vi) : "";

    private static void SignBlock(StringBuilder html, string role, string name, string? signature) =>
        html.Append($"<div><p class=\"role\">{E(role)}</p><p class=\"hint\">(Ký và ghi rõ họ tên)</p><div class=\"sign-slot\">{signature ?? ""}</div><p class=\"signer\">{E(name)}</p></div>");

    private static void Line(StringBuilder html, string label, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) html.Append($"<p>{E(label)}: {E(value)}</p>");
    }

    private static JsonElement? ParseCustomer(JsonElement? document)
    {
        var raw = Text(document, "CustomerSnapshot");
        if (raw == "") return null;
        try { return JsonDocument.Parse(raw).RootElement.Clone(); }
        catch (JsonException) { return null; }
    }

    private static JsonElement? Obj(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    private static string Text(JsonElement? element, params string[] properties)
    {
        if (element is not { ValueKind: JsonValueKind.Object } e) return "";
        foreach (var property in properties)
            if (e.TryGetProperty(property, out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.Object or JsonValueKind.Array))
            {
                var text = value.ToString().Trim();
                if (text != "") return text;
            }
        return "";
    }

    private static string Money(JsonElement? document) =>
        document is { } d && d.TryGetProperty("ContractValue", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var amount)
            ? amount.ToString("N0", Vi) + " đồng" : "";

    private static string Date(string value) =>
        DateOnly.TryParse(value.Length >= 10 ? value[..10] : value, CultureInfo.InvariantCulture, out var date) ? date.ToString("dd/MM/yyyy") : value;

    private static string Or(string value, string fallback) => value == "" ? fallback : value;
    private static string E(string value) => WebUtility.HtmlEncode(value);
}
