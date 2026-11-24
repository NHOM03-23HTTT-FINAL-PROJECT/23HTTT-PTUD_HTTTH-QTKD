using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Dashboard;

public sealed class OperationsStaffDashboardService(IOperationsDashboardRepository repository, TimeProvider clock)
{
    private const int OutputRows = 5;

    public async Task<OperationsStaffDashboard> Get(Actor actor, CancellationToken ct)
    {
        if (!actor.IsOperationsStaff) throw new BusinessException("FORBIDDEN", 403);
        var now = clock.GetUtcNow().UtcDateTime;
        var currentPeriod = ContractCalendar.Today(clock).ToString("yyyy-MM");

        var taskRows = await repository.TasksAsync(actor.Id, now, currentPeriod, ct);
        var waitingRows = await repository.WaitingAsync(actor.Id, actor.DepartmentId, now, ct);
        var counts = await repository.CountsAsync(actor.Id, now, ct);
        var outputs = await repository.OutputsAsync(actor.Id, now, OutputRows, ct);

        var tasks = WorkQueueItems.Order(taskRows.Select(r => ToTask(r, now)));
        var waiting = waitingRows.OrderBy(r => r.Since).Select(r => new WorkWaitingItem("VolumePeriod", WorkQueueItems.LabelOf("VolumePeriod"), r.Code, r.Title,
            r.Subject, "Submitted", "Đã trình khóa", "info", "Khóa kỳ", r.Person, r.Person is null, r.Since, WorkQueueItems.Days(r.Since, now), false, r.Ref)).ToList();

        return new OperationsStaffDashboard(now,
            new OperationsStaffCounts(counts.Areas, counts.ActiveAreas, counts.OpenPeriods, tasks.Count(t => t.Kind == "AreaIncomplete")),
            tasks, waiting, outputs.Select(o => new OperationsOutputItem(o.AreaCode, o.AreaName, o.BillingPeriod, o.Status, o.Quantity, o.Unit)).ToList());
    }

    private static WorkTaskItem ToTask(OperationsTaskRow r, DateTime now)
    {
        var (label, tone, note, task, action, priority) = r.Kind switch
        {
            "AreaIncomplete" => ("Thiếu thông tin", "warning", "Thiếu diện tích, sức chứa", "Cập nhật thông tin khu vực", "area-update", 5),
            "AreaSuspended" => ("Tạm ngưng", "neutral", "Có hợp đồng đang hiệu lực tại khu vực", "Điều chỉnh kế hoạch vận hành", "view", 5),
            "VolumeReturned" => ("Cần hoàn thiện", "warning", "Trưởng phòng yêu cầu", "Hoàn thiện theo lý do và trình lại khóa kỳ", "volume-complete", 4),
            "VolumeException" => ("Mở", "info", "Có bản ghi ngoại lệ", "Xử lý ngoại lệ, bổ sung chứng từ, điều chỉnh trước khi khóa kỳ", "volume-handle", 5),
            "VolumeSummarize" => ("Mở", "info", "Đã đến cuối kỳ", "Tổng hợp và trình Trưởng phòng Khai thác khóa kỳ", "volume-summarize", 5),
            _ => throw new InvalidOperationException(r.Kind),
        };
        return new WorkTaskItem(r.RecordType, WorkQueueItems.LabelOf(r.RecordType), r.Code, r.Title, r.Subject, r.Kind, label, tone, note, task, action, null,
            r.Since, WorkQueueItems.Days(r.Since, now), null, priority, "Theo khu vực", r.Ref);
    }
}
