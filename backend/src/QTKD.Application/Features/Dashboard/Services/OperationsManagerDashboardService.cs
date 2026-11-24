using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Dashboard;

public sealed class OperationsManagerDashboardService(IOperationsDashboardRepository repository, TimeProvider clock)
{
    public async Task<OperationsManagerDashboard> Get(Actor actor, CancellationToken ct)
    {
        if (!actor.IsOperationsManager) throw new BusinessException("FORBIDDEN", 403);
        var today = ContractCalendar.Today(clock);
        var now = clock.GetUtcNow().UtcDateTime;

        var taskRows = await repository.DepartmentTasksAsync(actor.DepartmentId, now, ct);
        var returned = await repository.ReturnedPeriodsAsync(actor.DepartmentId, now, ct);
        var workload = await repository.WorkloadAsync(actor.DepartmentId, now, ct);

        var tasks = WorkQueueItems.Order(taskRows.Select(r => ToTask(r, today, now)));
        var waiting = returned.OrderBy(r => r.Since).Select(r => new WorkWaitingItem("VolumePeriod", WorkQueueItems.LabelOf("VolumePeriod"), r.Code, r.Title,
            r.Subject, "Returned", "Chờ hoàn thiện", "warning", "Nhân viên Khai thác", r.Person, r.Person is null, r.Since, WorkQueueItems.Days(r.Since, now), false, r.Ref)).ToList();

        return new OperationsManagerDashboard(now,
            new OperationsManagerCounts(tasks.Count(t => t.Kind == "AreaUnassigned"), tasks.Count(t => t.Kind == "VolumeLock"), tasks.Count(t => t.Kind.StartsWith("AreaSuspended"))),
            tasks, waiting, workload.Select(w => new OperationsWorkloadItem(w.Name, w.Areas, w.OpenPeriods)).ToList());
    }

    private static WorkTaskItem ToTask(OperationsTaskRow r, DateOnly today, DateTime now)
    {
        var due = r.DueDate is DateOnly d ? d.DayNumber - today.DayNumber : (int?)null;
        var (label, tone, note, assignment, task, action, priority) = r.Kind switch
        {
            "AreaUnassigned" => ("Hoạt động", "success", "Chưa có nhân sự phụ trách", "Chờ phân công", "Phân công nhân viên Khai thác vào khu vực", "assign", 2),
            "AreaAssignmentExpiring" => ("Hoạt động", "success", $"Phân công hết hiệu lực {r.DueDate:dd/MM}", r.Person, "Gia hạn phân công hoặc phân công nhân viên khác", "assign", 1),
            "VolumeLock" => ("Chờ khóa kỳ", "info", r.Person is null ? "Đã trình" : $"{r.Person} đã trình", "Giao cho tôi", "Xem xét và khóa kỳ hoặc yêu cầu hoàn thiện kèm lý do", "volume-lock", 3),
            "AreaSuspended" => ("Tạm ngưng", "neutral", "Chưa có phân khu con hoạt động", "Giao cho tôi", "Rà soát bảng giá, hợp đồng, kỳ sản lượng bị ảnh hưởng", "review-area", 5),
            "AreaSuspendedWithChildren" => ("Tạm ngưng", "neutral", "Còn phân khu con hoạt động", "Giao cho tôi", "Rà soát bảng giá, hợp đồng, kỳ sản lượng; chọn tạm ngưng đồng bộ hoặc chặn", "review-area", 5),
            _ => throw new InvalidOperationException(r.Kind),
        };
        return new WorkTaskItem(r.RecordType, WorkQueueItems.LabelOf(r.RecordType), r.Code, r.Title, r.Subject, r.Kind, label, tone, note, task, action, null,
            r.Since, WorkQueueItems.Days(r.Since, now), due, priority, assignment, r.Ref);
    }
}
