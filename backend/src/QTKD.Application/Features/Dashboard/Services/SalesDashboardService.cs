using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Dashboard;

public sealed class SalesDashboardService(ISalesDashboardRepository repository, TimeProvider clock)
{
    // Ngưỡng "sắp hết hạn" của công ty: hợp đồng và bảng giá còn tối đa số ngày này.
    private const int ExpiryHorizonDays = 30;

    public async Task<SalesDashboard> Get(Actor actor, CancellationToken ct)
    {
        if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403);
        var today = ContractCalendar.Today(clock);
        var now = clock.GetUtcNow().UtcDateTime;

        var taskRows = await repository.TasksAsync(actor.Id, today, today.AddDays(ExpiryHorizonDays), ct);
        var waitingRows = await repository.WaitingAsync(actor.Id, ct);
        var contractRows = await repository.LatestContractsAsync(actor.Id, 5, ct);
        var progressRows = await repository.LatestProgressAsync(actor.Id, ct);

        var tasks = WorkQueueItems.Order(taskRows.Select(r => ToTask(r, today, now)));
        var waiting = waitingRows.OrderBy(r => r.Since).Select(r => WorkQueueItems.ToWaiting(r, now)).ToList();

        var counts = new SalesDashboardCounts(
            Expiring: tasks.Count(t => t.Kind == "Expiring"),
            NeedsRevision: tasks.Count(t => t.Kind == "Revision" && t.RecordType != "PriceList"),
            PriceTasks: tasks.Count(t => t.RecordType == "PriceList"),
            InReview: waiting.Count(w => w.Kind == "Review" && w.RecordType != "PriceList"),
            Draft: tasks.Count(t => t.Kind == "Draft"));

        return new SalesDashboard(now, counts, tasks, waiting,
            contractRows.Select(c => new SalesContractItem(c.Code, c.Title, c.Customer, c.Value, ContractRules.ToClientStatus(c.Status), c.UpdatedAt)).ToList(),
            ToProgress(progressRows));
    }

    private static WorkTaskItem ToTask(SalesTaskRow r, DateOnly today, DateTime now)
    {
        var price = r.RecordType == "PriceList";
        var due = r.DueDate is DateOnly d ? d.DayNumber - today.DayNumber : (int?)null;
        var by = r.Reviewer is { Length: > 0 } ? $"Do {r.Reviewer}" : null;
        var (label, tone, note, task, primary, secondary) = r.Kind switch
        {
            "Draft" => ("Nháp", "neutral", "Chưa trình", "Hoàn thiện thông tin và trình duyệt", "submit", "edit"),
            "Revision" when price => ("Yêu cầu chỉnh sửa", "warning", by, "Xem yêu cầu, sửa và gửi lại khách hàng", "price-edit", "price-cancel"),
            "Revision" => ("Yêu cầu chỉnh sửa", "warning", by, "Xem yêu cầu, sửa và trình lại", "edit", "submit"),
            "Rejected" when price => ("Bị từ chối", "danger", by, "Xem lý do, sửa và gửi lại khách hàng hoặc hủy để đóng hồ sơ", "price-edit", "price-cancel"),
            "Rejected" => ("Bị từ chối", "danger", by, "Xem lý do, hủy hồ sơ hoặc lập hồ sơ mới", "view", null),
            "Sign" => ("Đã duyệt", "success", "Chờ ghi nhận ký kết", "Ghi nhận ký kết của doanh nghiệp và khách hàng", "sign", null),
            "Expiring" => ("Có hiệu lực", "success", "Sắp hết hạn", "Liên hệ khách hàng, lập phụ lục gia hạn hoặc ghi nhận không gia hạn", "extend", null),
            "PriceSend" => ("Dự thảo", "neutral", "Chưa gửi khách hàng", "Gửi khách hàng và ghi nhận phản hồi", "price-send", null),
            "PriceReady" => ("Dự thảo", "neutral", "Khách hàng đã đồng ý", "Trình duyệt bảng giá", "price-submit", null),
            "PriceOfficial" => ("Đã duyệt", "success", due <= 0 ? "Đã đến ngày áp dụng" : "Chưa gửi đủ", "Gửi chính thức cho khách hàng và Phòng Kế toán để bảng giá được áp dụng", "price-official", null),
            "PriceExpiring" => ("Đang áp dụng", "info", "Sắp hết hạn", "Ghi nhận phản hồi khách hàng, lập bảng giá kỳ tiếp theo hoặc ghi nhận không tiếp tục", "price-next", null),
            "PriceMissing" => ("Hết hiệu lực", "neutral", "Chưa có bảng giá kế tiếp", "Lập bảng giá mới để Phòng Kế toán tính phí", "price-create", null),
            _ => throw new InvalidOperationException(r.Kind),
        };
        var priority = r.Kind switch
        {
            "Expiring" or "PriceExpiring" => 1,
            "PriceOfficial" => due <= 0 ? 1 : 3,
            "Sign" => 3,
            "Revision" or "Rejected" => 4,
            _ => 5,
        };
        return new WorkTaskItem(r.RecordType, WorkQueueItems.LabelOf(r.RecordType), r.Code, r.Title, r.Customer, r.Kind, label, tone, note, task,
            primary, secondary, r.Since, WorkQueueItems.Days(r.Since, now), due, priority);
    }

    private static SalesProgress? ToProgress(IReadOnlyList<SalesProgressStepRow> rows)
    {
        if (rows.Count == 0) return null;
        var ordered = rows.OrderBy(r => r.Order).ToList();
        var current = ordered.FindIndex(r => r.State is not ("Completed" or "Skipped"));
        var steps = ordered.Select((r, i) => new SalesProgressStep(r.Step, r.State switch
        {
            "Completed" => "done",
            "Reviewing" => "reviewing",
            "Pending" when r.Person is null => "unassigned",
            "Pending" => "pending-accept",
            _ when i == current && r.Person is null => "unassigned",
            _ => "waiting",
        }, r.Person, r.At)).ToList();
        return new SalesProgress(rows[0].Code, rows[0].Customer, steps);
    }
}
