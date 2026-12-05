using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;

namespace QTKD.Infrastructure.Customers;

// A source is trusted server-side infrastructure, never request-supplied data.
// Suspension reviews the contracts and approvals stored here and protects their freshness
// through the transaction. Reactivation waits for the reply of the department asked to
// coordinate at suspension; without such a request the sales manager records the basis.
public sealed class PostgresCustomerStatusSource(ICustomerRepository repository, IConfiguration configuration) : ICustomerStatusSource
{
    public async Task<SuspensionSourceResult> Suspension(Guid customerId, Guid actorId, bool forConfirmation, CancellationToken ct)
    {
        var snapshot = await repository.SuspensionSnapshot(customerId, actorId, forConfirmation, ct);
        var items = new List<SuspensionImpact>();
        var failed = new HashSet<string>();
        var missing = new List<string>();
        foreach (var c in snapshot.Contracts.Where(c => c.Status is "Active" or "Approved" or "Signing" or "Signed"))
        {
            if (!c.Visible) { failed.Add("contract"); missing.Add("restricted_contracts"); continue; }
            var appendix = c.ParentCode is not null;
            items.Add(new("contract:" + c.Id, "contract", appendix ? "Phụ lục còn hiệu lực hoặc đã duyệt" : "Còn hiệu lực hoặc đã duyệt",
                c.Code, Label(c) + " · " + c.Title,
                appendix ? "Phụ lục giữ nguyên trạng thái sau tạm ngưng." : "Hợp đồng giữ nguyên trạng thái sau tạm ngưng.", c.Status, "info", "Pháp chế",
                ["Giữ nguyên; phối hợp xử lý theo điều khoản", "Chuyển Pháp chế rà soát"],
                appendix ? "Không tự hủy hoặc sửa phụ lục." : "Không tự hủy hoặc sửa hợp đồng."));
        }
        foreach (var r in snapshot.Approvals)
        {
            var c = snapshot.Contracts.Single(c => c.Id == r.ContractId);
            if (!c.Visible) { failed.Add("approval"); missing.Add("restricted_approvals"); continue; }
            items.Add(new("approval:" + r.Id, "approval", "Đang phê duyệt", c.Code, Label(c) + " · Lượt duyệt " + r.RoundNo,
                "Lượt duyệt hiện có giữ nguyên; Kinh doanh phối hợp người đang xử lý.", "Đang duyệt", "warning", "Kinh doanh",
                ["Tiếp tục xử lý hồ sơ hiện có", "Phối hợp người phụ trách rà soát"], "Không tự kết thúc lượt duyệt."));
        }
        if (snapshot.HasPaymentApprovals)
            items.Add(new("payment-approvals", "approval", "Đang phê duyệt", "Bảng thanh toán", "Bảng thanh toán đang chờ duyệt",
                "Bảng thanh toán đã lập tiếp tục được duyệt và thu theo hợp đồng.", "Đang duyệt", "warning", "Kế toán",
                ["Tiếp tục duyệt và thu theo hợp đồng", "Tạm giữ chờ Kinh doanh phối hợp"], "Không tự hủy bảng thanh toán."));
        var configured = configuration.GetSection("Customers:SuspensionNotifications:Departments").Get<string[]>();
        var departments = configured is { Length: > 0 } ? configured
            : items.Select(i => i.Department).Append("Kinh doanh").Distinct().ToArray();
        var knownDepartments = new[] { "Kinh doanh", "Khai thác", "Kế toán", "Pháp chế" };
        if (departments.Any(d => !knownDepartments.Contains(d)))
            throw new BusinessException("NOTIFICATION_CONFIGURATION_INVALID", 503);
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(snapshot)));
        return new(missing.Count == 0, items.ToArray(), failed.Order().ToArray(), missing.Distinct().Order().ToArray(),
            fingerprint, departments.Distinct().Order().ToArray());
    }

    private static string Label(CustomerRelatedContract c) =>
        c.ParentCode is null ? c.Code : $"{c.Code} (phụ lục của {c.ParentCode})";

    private static readonly Dictionary<string, string> DepartmentCodes = new() { ["Khai thác"] = "KT", ["Kế toán"] = "KTOAN", ["Pháp chế"] = "PC" };

    public async Task<ReactivationSourceResult> Reactivation(Guid customerId, Guid actorId, string? reasonGroup,
        StatusException? exception, CancellationToken ct)
    {
        var check = reasonGroup switch
        {
            "CONG_NO" => new ReactivationCheck("debt", "Công nợ", "unknown", "Ghi căn cứ Kế toán xác nhận đã xử lý công nợ (biên bản đối chiếu, chứng từ thu)"),
            "TRANH_CHAP" or "VI_PHAM_HD" => new ReactivationCheck("dispute", "Tranh chấp và điều khoản", "unknown", "Ghi căn cứ Pháp chế xác nhận tranh chấp hoặc vi phạm đã được giải quyết"),
            "VAN_HANH" => new ReactivationCheck("operation", "Vận hành", "unknown", "Ghi căn cứ Khai thác xác nhận vấn đề vận hành, an toàn đã được khắc phục"),
            _ => new ReactivationCheck("operation", "Căn cứ tiếp tục hợp tác", "unknown", "Ghi căn cứ cho phép tiếp tục hợp tác theo lý do tạm ngưng")
        };
        // The department asked to coordinate at suspension decides the check; without such a request the manager records the basis.
        var related = CustomerService.ReasonDepartment(reasonGroup);
        string? basis = null;
        if (related is not null)
        {
            var all = await repository.Coordinations(customerId, null, ct);
            var latest = all.FirstOrDefault()?.DecisionId;
            var request = all.FirstOrDefault(c => c.DecisionId == latest && c.Department == DepartmentCodes[related]);
            if (request?.Reply is { } reply)
            {
                check = check with { Status = "met", Detail = $"Phòng {related} đã phản hồi: {reply} ({request.RepliedBy})" };
                basis = $"Phòng {related} xác nhận: {reply}";
            }
            else if (request is not null)
                check = check with { Status = "unmet", Detail = $"Chờ phòng {related} phản hồi yêu cầu phối hợp đã gửi khi tạm ngưng" };
        }
        var configured = configuration.GetSection("Customers:ReactivationNotifications:Departments").Get<string[]>();
        var departments = configured is { Length: > 0 } ? configured : new[] { "Kinh doanh", related ?? "Kinh doanh" };
        if (departments.Any(d => !new[] { "Kinh doanh", "Khai thác", "Kế toán", "Pháp chế" }.Contains(d)))
            throw new BusinessException("NOTIFICATION_CONFIGURATION_INVALID", 503);
        return new ReactivationSourceResult(true, true, [], [check], basis, departments.Distinct().Order().ToArray());
    }
}
