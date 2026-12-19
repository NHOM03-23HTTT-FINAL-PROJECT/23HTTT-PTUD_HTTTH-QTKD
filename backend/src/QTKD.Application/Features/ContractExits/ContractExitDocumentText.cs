using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.ContractExits;

/// <summary>Composes the document text pinned for board approval and signing from every confirmed department result.</summary>
public static class ContractExitDocumentText
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>Each clause/obligation the legal review recorded; an older single-entry result counts as one.</summary>
    public static IEnumerable<JsonObject> LegalItems(JsonObject? result) =>
        result?["items"] is JsonArray items ? items.OfType<JsonObject>() : result is null ? [] : [result];

    public static string Title(ContractExitCase request, ContractExitParent parent) =>
        (request.Kind == "cancellation" ? "Thỏa thuận hủy ngang hợp đồng " : "Biên bản chấm dứt hợp đồng ") + parent.Code;

    /// <summary>
    /// Plain text with light markup the signing page renders: "Điều N." articles, "## " sections and "| a | b |" tables (first row is the header).
    /// </summary>
    public static string Compose(ContractExitCase request, ContractExitParent parent, JsonNode? reference = null)
    {
        var cancellation = request.Kind == "cancellation";
        var text = new StringBuilder();
        var article = 0;
        void Heading(string name) => text.Append(text.Length == 0 ? "" : "\n").Append($"Điều {++article}. {name}\n");
        void Section(string name) => text.Append($"## {name}\n");
        void Line(string label, string? value) { if (!string.IsNullOrWhiteSpace(value)) text.Append($"- {label}: {value}\n"); }
        void Table(string[] header, IEnumerable<string?[]> rows)
        {
            var body = rows.ToList();
            if (body.Count == 0) { text.Append("- Không có.\n"); return; }
            foreach (var row in body.Prepend(header))
                text.Append("| ").Append(string.Join(" | ", row.Select(cell => (cell ?? "—").Replace('|', '/').Replace('\n', ' ')))).Append(" |\n");
        }

        var contract = reference?["contract"];
        Heading("Hợp đồng và đề nghị");
        Section("Hợp đồng gốc");
        Line("Hợp đồng", $"{parent.Code} — {parent.Title}");
        Line("Khách hàng", parent.CustomerName);
        Line("Thời hạn hợp đồng", $"{Date(parent.StartDate)} đến {Date(parent.EndDate)}");
        Line("Giá trị hợp đồng", Money(contract?["contractValue"]));
        Line("Điều khoản thanh toán", S(contract, "paymentTerms"));
        if (reference is not null)
        {
            Section("Phụ lục đã ký");
            Table(["Mã", "Tên phụ lục", "Trạng thái", "Áp dụng từ", "Đến"], Items(reference, "appendices").Select(item => new[]
                { S(item, "code"), S(item, "title"), Status(S(item, "status")), Date(S(item, "effectiveFrom")), Date(S(item, "applicableUntil")) }));
        }
        Section("Nội dung đề nghị");
        Line("Bên đề nghị", Party(request.RequestingParty));
        Line("Ngày đề nghị", Date(request.RequestedOn));
        Line(cancellation ? "Ngày hủy ngang có hiệu lực" : "Ngày chấm dứt", Date(request.EffectiveOn));
        Line("Lý do", request.Reason);
        Line("Phạm vi", cancellation ? "Hủy toàn bộ hợp đồng đã ký, chưa có hiệu lực." : "Chấm dứt toàn bộ hợp đồng; không phải ngừng riêng một dịch vụ/khu vực.");

        Heading("Điều khoản và nghĩa vụ (Pháp chế)");
        var legalItems = LegalItems(Result(request, "legal") as JsonObject).ToArray();
        for (var index = 0; index < legalItems.Length; index++)
        {
            var legal = legalItems[index];
            Section($"Điều khoản/nghĩa vụ {index + 1}");
            Line("Điều khoản áp dụng", S(legal, "clause"));
            Line("Bên vi phạm", Party(S(legal, "violatingParty")));
            Line("Bên chịu nghĩa vụ", Party(S(legal, "responsibleParty")));
            var obligations = legal["obligation"] is JsonArray array ? array.Select(n => n?.ToString()) : [S(legal, "obligation")];
            Line("Loại nghĩa vụ", string.Join(", ", obligations.Where(o => !string.IsNullOrEmpty(o)).Select(o => Charge(o!))));
            Line("Căn cứ tính", S(legal, "calculationBasis"));
            if (legal["preparationItemIds"] is JsonArray preparationIds)
                Line("Hạng mục cam kết/chuẩn bị được rà soát", string.Join(", ", preparationIds.Select(id => id?.ToString())));
            Line("Căn cứ miễn trừ", S(legal, "exemption"));
            Line("Hạn thanh toán", Date(S(legal, "paymentDeadline")));
        }
        Line("Nhận xét và kết luận", Note(request, "legal"));

        var operations = Result(request, "operations");
        Heading(cancellation ? "Chi phí đã phát sinh (Khai thác)" : "Chấm dứt toàn bộ hợp đồng và sản lượng (Khai thác)");
        if (cancellation)
        {
            if (operations?["noCosts"]?.GetValue<bool>() == true) text.Append("- Không phát sinh chi phí vận hành.\n");
            else Table(["Nội dung chi phí", "Ngày phát sinh", "Số tiền"], Items(operations, "costs").Select(cost => new[]
                { S(cost, "description"), Date(S(cost, "date")), Money(cost?["amount"]) }));
        }
        else
        {
            Section("Chốt sản lượng đến ngày chấm dứt toàn bộ hợp đồng");
            Line("Ngày chấm dứt", Date(request.EffectiveOn));
            Line("Phương án sản lượng", S(operations, "volumeDisposition") switch
            {
                "none" => "Không phát sinh dịch vụ/sản lượng", "settled" => "Đã chốt toàn bộ sản lượng thực tế",
                "supplemental" => "Quyết toán bổ sung", var other => other
            });
            Line("Căn cứ và phạm vi xác nhận", S(operations, "settlementBasis"));
            Line("Hạn quyết toán bổ sung", Date(S(operations, "supplementalDeadline")));
            Line("Bên phụ trách quyết toán bổ sung", Party(S(operations, "supplementalResponsible")));
        }
        Section("Cam kết chưa thực hiện và nguồn lực đã chuẩn bị");
        Line("Trạng thái rà soát", operations?["preparationReviewed"]?.ToString() == "true" ? "Đã rà soát" : "Chưa ghi nhận rà soát");
        Table(["Tham chiếu", "Loại", "Nội dung", "Ngày dự kiến", "Sản lượng cam kết", "Đơn vị", "Giá trị tham chiếu", "Có thể thu hồi/tái sử dụng"],
            Items(operations, "preparationItems").Select(item => new[] {
                S(item, "id"), S(item, "category") == "committed-volume" ? "Cam kết chưa thực hiện" : "Chi phí chuẩn bị",
                S(item, "description"), Date(S(item, "scheduledOn")), Number(item?["quantity"]), S(item, "unit"),
                Money(item?["grossAmount"]), Money(item?["recoverableAmount"]) }));
        Line("Nguyên tắc", "Các hạng mục trên không phải sản lượng thực tế và không tự cộng vào tiền phải thu; chỉ tính theo kết quả Pháp chế và đối soát Kế toán.");
        if (reference?["priceLists"] is JsonArray priceLists)
            foreach (var price in priceLists)
            {
                Section($"Bảng giá {S(price, "code")} v{S(price, "versionNo")} ({Status(S(price, "status"))}, {Date(S(price, "effectiveFrom"))} – {Date(S(price, "effectiveTo"))})");
                // Only price lists made before prices became per service still name areas.
                var byArea = Items(price, "lines").Any(line => line?["area"] is not null);
                string[] Columns(string service, string area, params string[] rest) => byArea ? [service, area, .. rest] : [service, .. rest];
                Table(Columns("Dịch vụ", "Khu vực", "Đơn vị", "Đơn giá", "Thuế"), Items(price, "lines").Select(line =>
                    Columns(S(line, "service"), S(line, "area"), S(line, "unit"), Money(line?["unitPrice"]), $"{S(line, "taxRate")}%")));
            }
        var periods = reference?["volumePeriods"] as JsonArray;
        if (periods is not null)
        {
            Section("Sản lượng theo kỳ");
            Table(["Kỳ", "Trạng thái", "Dịch vụ", "Khu vực", "Sản lượng", "Đơn vị"], periods.SelectMany(period =>
                Items(period, "lines").Select(line => new[]
                    { S(period, "billingPeriod"), Status(S(period, "status")), S(line, "service"), S(line, "area"), Number(line?["quantity"]), S(line, "unit") })));
        }
        Line("Nhận xét và kết luận", Note(request, "operations"));

        var accounting = Result(request, "accounting");
        Heading("Nghĩa vụ tài chính (Kế toán)");
        var statements = reference?["statements"] as JsonArray;
        if (statements is not null || Items(accounting, "statementResolutions").Any())
        {
            Section("Bảng thanh toán");
            var resolutions = Items(accounting, "statementResolutions").ToList();
            var amounts = Items(accounting, "selectedStatements").ToList();
            Table(["Kỳ", "Trạng thái", "Trước thuế", "Thuế", "Tổng cộng", "Cách xử lý", "Còn phải thu", "Căn cứ"],
                (statements ?? []).Select(statement =>
                {
                    var id = S(statement, "id");
                    var resolution = resolutions.FirstOrDefault(r => S(r, "statementId") == id);
                    var chosen = amounts.FirstOrDefault(r => S(r, "statementId") == id);
                    return new[] { S(statement, "billingPeriod") + (statement?["revision"]?.GetValue<bool>() == true ? " (điều chỉnh)" : ""),
                        Status(S(statement, "status")), Money(statement?["subtotal"]), Money(statement?["taxAmount"]), Money(statement?["totalAmount"]),
                        Disposition(S(resolution, "disposition")), Money(chosen?["amount"]), S(resolution, "basis") };
                }));
        }
        var periodResolutions = Items(accounting, "periodResolutions").ToList();
        if (periodResolutions.Count > 0)
        {
            Section("Phân loại kỳ sản lượng");
            Table(["Kỳ", "Cách xử lý", "Căn cứ", "Hạn quyết toán bổ sung", "Bên phụ trách"], periodResolutions.Select(item => new[]
            {
                periods?.FirstOrDefault(p => S(p, "id") == S(item, "volumePeriodId")) is { } period ? S(period, "billingPeriod") : S(item, "billingPeriod"),
                Disposition(S(item, "disposition")), S(item, "basis"), Date(S(item, "deadline")), Party(S(item, "responsible"))
            }));
        }
        Section("Phí, phạt, bồi thường và khoản khác");
        if (accounting?["noCharges"]?.GetValue<bool>() == true) Line("Không phát sinh phí, phạt", S(accounting, "noChargesBasis"));
        else Table(["Loại", "Chiều", "Số tiền", "Hạn thanh toán", "Căn cứ", "Mục Pháp chế"], Items(accounting, "charges").Select(charge => new[]
            { Charge(S(charge, "kind") ?? ""), Side(S(charge, "side")), Money(charge?["amount"]), Date(S(charge, "dueOn")), S(charge, "basis"),
                charge?["legalItemIndex"] is JsonValue index && index.TryGetValue<int>(out var legalIndex) ? (legalIndex + 1).ToString(Vi) : null }));
        if (accounting?["outstandingDebt"] is JsonValue debt && debt.TryGetValue<decimal>(out var amount) && amount > 0)
        {
            Section("Công nợ khác");
            Line("Công nợ khác", $"{Money(debt)}, {Side(S(accounting, "debtSide"))} — {S(accounting, "additionalDebtBasis")}");
        }
        Section("Tổng hợp");
        Line("Tổng phải thu khách hàng", Money(accounting?["totalReceivable"]));
        Line("Tổng phải trả khách hàng", Money(accounting?["totalPayable"]));
        Line("Nhận xét và kết luận", Note(request, "accounting"));

        var rounds = (JsonNode.Parse(request.Negotiations) as JsonArray ?? []).Where(r => S(r, "status") == "closed").ToList();
        if (rounds.Count > 0)
        {
            Heading("Kết quả bổ sung và đàm phán");
            Table(["Nội dung", "Kết quả", "Nội dung đã thống nhất/bổ sung", "Ý kiến khách hàng"], rounds.Select(round => new[]
            {
                S(round, "topic") ?? string.Join(", ", Items(round, "items").Select(i => i?.ToString())),
                S(round, "outcome") switch { "agreed" => "Đã thống nhất", "supplemented" => "Đã bổ sung", _ => "Chưa thống nhất" },
                S(round, "agreement"), S(round, "customerPosition")
            }));
        }
        return text.ToString().TrimEnd();
    }

    public static decimal Receivable(ContractExitCase request) =>
        Result(request, "accounting")?["totalReceivable"] is JsonValue value && value.TryGetValue<decimal>(out var amount) ? amount : 0;

    private static JsonNode? Result(ContractExitCase request, string stage) =>
        request.Tasks.SingleOrDefault(t => t.Stage == stage)?.Result is string result ? JsonNode.Parse(result) : null;
    private static IEnumerable<JsonNode?> Items(JsonNode? node, string key) => node?[key] as JsonArray ?? [];
    private static string? S(JsonNode? node, string key) =>
        node?[key] is JsonValue value && value.ToString() is { Length: > 0 } text ? text : null;
    private static string? Note(ContractExitCase request, string stage) => request.Tasks.SingleOrDefault(t => t.Stage == stage)?.Note;
    private static string? Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<decimal>(out var amount) ? amount.ToString("#,0.###", Vi) : null;
    private static string? Status(string? code) => code switch
    {
        "Signed" => "Đã ký", "Active" => "Đang hiệu lực", "Expired" => "Hết hạn", "Approved" => "Đã duyệt", "Effective" => "Đang áp dụng",
        "Confirmed" => "Đã xác nhận", "Locked" => "Đã khóa", "Signing" => "Đang ký", "Issued" => "Đã phát hành", _ => code
    };
    private static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", Vi);
    private static string? Date(string? iso) => DateOnly.TryParse(iso, CultureInfo.InvariantCulture, out var date) ? Date(date) : iso;
    private static string? Money(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<decimal>(out var amount) ? amount.ToString("#,0", Vi) + " đ" : null;
    private static string? Party(string? code) => code switch
    {
        "customer" => "Khách hàng", "company" => "Doanh nghiệp", "both" => "Cả hai bên", "none" => "Không bên nào", _ => code
    };
    private static string? Side(string? code) => code switch { "receivable" => "phải thu khách hàng", "payable" => "phải trả khách hàng", _ => code };
    private static string? Disposition(string? code) => code switch
    {
        "completed" => "Đã hoàn tất", "payable" => "Còn phải thu", "supplemental" => "Chờ quyết toán bổ sung", "excluded" => "Không áp dụng", _ => code
    };
    private static string Charge(string code) => code switch
    {
        "cancellation-fee" => "Phí hủy ngang", "termination-fee" => "Phí chấm dứt trước hạn", "penalty" => "Phạt vi phạm",
        "compensation" => "Bồi thường thiệt hại", "exemption" => "Miễn trừ trách nhiệm", "none" => "Không phát sinh nghĩa vụ",
        "minimum-commitment" => "Nghĩa vụ theo sản lượng cam kết", "preparation-cost" => "Chi phí chuẩn bị được chấp nhận",
        "deposit" => "Hoàn/đối trừ tiền đặt cọc, trả trước", "refund" => "Hoàn lại tiền cho khách hàng", "other" => "Khoản khác", _ => code
    };
}
