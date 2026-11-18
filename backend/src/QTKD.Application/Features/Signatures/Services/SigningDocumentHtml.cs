using System.Net;
using System.Text.Json;

namespace QTKD.Application.Features.Signatures;

public static class SigningDocumentHtml
{
    public static string RenderSnapshot(string snapshot)
    {
        static string E(string value) => WebUtility.HtmlEncode(value);
        using var json = JsonDocument.Parse(snapshot);
        var root = json.RootElement;
        var html = new System.Text.StringBuilder();
        void Field(JsonElement element, string property, string label)
        {
            if (element.TryGetProperty(property, out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) && !string.IsNullOrWhiteSpace(value.ToString()))
                html.Append($"<p><strong>{E(label)}:</strong> {E(value.ToString())}</p>");
        }
        if (root.TryGetProperty("document", out var document))
        {
            Field(root, "parentCode", "Hợp đồng gốc");
            Field(document, "StartDate", "Từ ngày");
            if (root.TryGetProperty("resolvedApplicableUntil", out var resolvedEnd) && resolvedEnd.ValueKind != JsonValueKind.Null)
                Field(root, "resolvedApplicableUntil", "Đến ngày");
            else Field(document, "EndDate", "Đến ngày");
            Field(document, "ContractValue", "Giá trị"); Field(document, "PaymentTerms", "Điều khoản thanh toán");
            if (!root.TryGetProperty("appendix", out var appendixContent) || appendixContent.ValueKind != JsonValueKind.Object)
                if (document.TryGetProperty("Content", out var content)) html.Append($"<h2>Nội dung</h2><pre>{E(content.ToString())}</pre>");
        }
        if (root.TryGetProperty("appendix", out var appendix) && appendix.ValueKind == JsonValueKind.Object)
        {
            Field(appendix, "Reason", "Lý do lập phụ lục"); Field(appendix, "EffectiveFrom", "Ngày hiệu lực");
            Field(appendix, "ApplicableUntil", "Áp dụng đến ngày"); Field(appendix, "NewContractEndDate", "Thời hạn hợp đồng mới");
            Field(appendix, "TermsBefore", "Điều khoản trước điều chỉnh"); Field(appendix, "TermsAfter", "Điều khoản sau điều chỉnh");
            Field(appendix, "OtherName", "Nội dung điều chỉnh khác"); Field(appendix, "OtherBefore", "Trước điều chỉnh"); Field(appendix, "OtherAfter", "Sau điều chỉnh");
        }
        if (root.TryGetProperty("signingParties", out var parties))
        {
            if (parties.TryGetProperty("customer", out var customer))
            {
                html.Append("<h2>Đại diện khách hàng</h2>");
                Field(customer, "name", "Họ tên"); Field(customer, "title", "Chức vụ"); Field(customer, "email", "Email nhận liên kết ký");
            }
            if (parties.TryGetProperty("company", out var company))
            {
                html.Append("<h2>Đại diện doanh nghiệp</h2>");
                Field(company, "name", "Họ tên"); Field(company, "email", "Email nhận liên kết ký");
                if (company.TryGetProperty("identity", out var identity))
                {
                    Field(identity, "Name", "Doanh nghiệp"); Field(identity, "TaxCode", "Mã số thuế");
                    Field(identity, "Address", "Địa chỉ"); Field(identity, "Email", "Email doanh nghiệp");
                }
            }
        }
        foreach (var property in new[] { "services", "adjustmentServices" })
        {
            if (property == "services" && root.TryGetProperty("appendix", out var appendixDocument) && appendixDocument.ValueKind == JsonValueKind.Object) continue;
            if (!root.TryGetProperty(property, out var items) || items.ValueKind != JsonValueKind.Array || items.GetArrayLength() == 0) continue;
            html.Append("<h2>Dịch vụ và khu vực</h2><ul>");
            foreach (var item in items.EnumerateArray())
            {
                html.Append("<li>");
                if (item.TryGetProperty("Operation", out var operation)) html.Append(operation.GetString() == "remove" ? "Loại bỏ: " : "Bổ sung: ");
                if (item.TryGetProperty("ServiceName", out var name)) html.Append(E(name.ToString()));
                if (item.TryGetProperty("AreaNameSnapshot", out var area) || item.TryGetProperty("AreaName", out area)) html.Append(" · " + E(area.ToString()));
                html.Append("</li>");
            }
            html.Append("</ul>");
        }
        if (root.TryGetProperty("attachments", out var attachments) && attachments.GetArrayLength() > 0)
        {
            html.Append("<h2>Tài liệu đính kèm được ghi nhận</h2><ul>");
            foreach (var attachment in attachments.EnumerateArray())
                html.Append($"<li>{E(attachment.GetProperty("FileName").ToString())}</li>");
            html.Append("</ul>");
        }
        return html.ToString();
    }
}
