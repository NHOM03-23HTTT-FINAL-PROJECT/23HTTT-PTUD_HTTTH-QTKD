using QTKD.Domain.Enums;
using System.Text.RegularExpressions;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Payments;

public static partial class PaymentValidator
{
    private static readonly string[] Tabs = ["all", "processing", "approval", "issued"];

    public static void Check(PaymentCheckRequest request)
    {
        if (request.ContractId == Guid.Empty)
            throw new BusinessException("VALIDATION", 400, new { field = "contractId", message = "Vui lòng chọn hợp đồng." });
        Period(request.BillingPeriod);
    }

    public static void Create(PaymentCreateRequest request)
    {
        Check(new PaymentCheckRequest(request.ContractId, request.BillingPeriod));
        if (string.IsNullOrWhiteSpace(request.SourceToken))
            throw new BusinessException("VALIDATION", 400, new { field = "sourceToken", message = "Vui lòng kiểm tra dữ liệu trước khi lập bảng nháp." });
    }

    public static PaymentListQuery List(PaymentListQuery query)
    {
        if (query.Page < 1 || query.PageSize is < 1 or > 100) throw new BusinessException("VALIDATION", 400);
        if (!string.IsNullOrEmpty(query.Tab) && !Tabs.Contains(query.Tab)) throw new BusinessException("VALIDATION", 400);
        if (query.Statuses is { } statuses && (statuses.Length > 32 || statuses.Any(status => !Enum.GetNames<PaymentStatus>().Contains(status))) ||
            query.Sort is not (null or "" or "code" or "customer" or "contract" or "period" or "total" or "volume" or "status" or "updated"))
            throw new BusinessException("VALIDATION", 400);
        if (!string.IsNullOrEmpty(query.Period)) Period(query.Period);
        return query with { Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim() };
    }

    private static void Period(string? period)
    {
        if (period is null || !PeriodPattern().IsMatch(period))
            throw new BusinessException("VALIDATION", 400, new { field = "billingPeriod", message = "Vui lòng chọn kỳ tính phí." });
    }

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex PeriodPattern();
}
