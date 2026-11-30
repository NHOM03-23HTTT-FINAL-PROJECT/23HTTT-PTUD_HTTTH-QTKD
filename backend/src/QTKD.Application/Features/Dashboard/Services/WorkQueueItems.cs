using QTKD.Application.Common.Interfaces;

namespace QTKD.Application.Features.Dashboard;

/// <summary>Phần dùng chung của trang làm việc Nhân viên và Trưởng phòng Kinh doanh.</summary>
internal static class WorkQueueItems
{
    private static readonly Dictionary<string, string> RecordLabels = new()
    {
        ["Contract"] = "Hợp đồng", ["Appendix"] = "Phụ lục", ["PriceList"] = "Bảng giá",
        ["CancelRequest"] = "Đề nghị hủy", ["WithdrawalRequest"] = "Yêu cầu rút",
        ["Area"] = "Khu vực", ["VolumePeriod"] = "Kỳ sản lượng",
    };

    public const int OverdueAcceptDays = 3;

    public static string LabelOf(string recordType) => RecordLabels[recordType];

    public static int Days(DateTime from, DateTime now) => Math.Max(0, (int)Math.Floor((now - from).TotalDays));

    public static List<WorkTaskItem> Order(IEnumerable<WorkTaskItem> tasks) =>
        tasks.OrderBy(t => t.Priority).ThenBy(t => t.DueInDays ?? int.MaxValue).ThenBy(t => t.Since).ToList();

    public static WorkWaitingItem ToWaiting(SalesWaitingRow r, DateTime now)
    {
        var (label, tone) = (r.Kind, r.Status, r.RecordType) switch
        {
            ("Customer", _, _) => ("Đã gửi khách hàng", "neutral"),
            ("CancelRequest", _, _) => ("Chờ quyết định", "info"),
            ("Revision", _, _) => ("Yêu cầu chỉnh sửa", "warning"),
            (_, "Submitted", "PriceList") => ("Chờ duyệt", "info"),
            (_, "Submitted", _) => ("Đã trình", "info"),
            _ => ("Đang rà soát", "accent"),
        };
        return new WorkWaitingItem(r.RecordType, LabelOf(r.RecordType), r.Code, r.Title, r.Customer, r.Kind, label, tone, r.Step, r.Person,
            r.Kind == "Review" && r.Step is not null && r.Person is null, r.Since, Days(r.Since, now), r.Kind == "Review" && r.Status == "Submitted");
    }
}
