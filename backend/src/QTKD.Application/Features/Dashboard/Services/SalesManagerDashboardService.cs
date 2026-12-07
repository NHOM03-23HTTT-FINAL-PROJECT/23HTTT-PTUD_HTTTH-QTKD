using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Dashboard;

public sealed class SalesManagerDashboardService(ISalesManagerDashboardRepository repository, IContractManagementRepository contracts, TimeProvider clock)
{
    private const int ExpiringLimit = 50;
    private const int SuspendedLimit = 5;

    // Thứ tự và phạm vi trạng thái hiển thị ở bảng "Hợp đồng của phòng theo trạng thái".
    private static readonly string[] Statuses = ["Draft", "Submitted", "UnderReview", "RevisionRequested", "Approved", "Active"];

    public async Task<SalesManagerDashboard> Get(Actor actor, CancellationToken ct)
    {
        if (!actor.IsSalesManager || actor.ManagedDepartmentId is not Guid department) throw new BusinessException("FORBIDDEN", 403);
        var today = ContractCalendar.Today(clock);
        var now = clock.GetUtcNow().UtcDateTime;

        var taskRows = (await repository.TasksAsync(actor.Id, ct)).ToList();
        var expiring = await contracts.ListAsync(actor, new ContractQuery { Status = "expiring", Size = ExpiringLimit }, ct);
        taskRows.AddRange(expiring.Items.Select(c => new SalesTaskRow("Contract", c.Code, c.Title, c.CustomerName, "Expiring", null, c.UpdatedAt, c.EffectiveTo)));
        var waitingRows = await repository.WaitingAsync(department, ct);
        var statusRows = await repository.StatusCountsAsync(department, ct);
        var suspendedRows = await repository.SuspendedAsync(department, SuspendedLimit, ct);

        var tasks = WorkQueueItems.Order(taskRows.Select(r => ToTask(r, today, now)));
        var waiting = waitingRows.OrderBy(r => r.Since).Select(r => WorkQueueItems.ToWaiting(r, now) with { CanWithdraw = false }).ToList();

        var counts = new SalesManagerCounts(
            PendingAccept: tasks.Count(t => t.Kind == "Accept"),
            Reviewing: tasks.Count(t => t.Kind == "Review"),
            PriceReview: tasks.Count(t => t.Kind == "PriceReview"),
            LaterStep: waitingRows.Count(r => r.Kind == "Review" && r.RecordType != "PriceList"),
            SuspendedCustomers: suspendedRows.Select(r => r.Total).FirstOrDefault(),
            Expiring: expiring.Total);
        var byStatus = Statuses.Select(s => new SalesStatusCount(ContractRules.ToClientStatus(s), statusRows.FirstOrDefault(r => r.Status == s)?.Count ?? 0)).ToList();

        return new SalesManagerDashboard(now, counts, tasks, waiting, byStatus,
            suspendedRows.Select(r => new SalesSuspendedCustomer(r.Code, r.Name, r.Reason, r.At)).ToList());
    }

    private static WorkTaskItem ToTask(SalesTaskRow r, DateOnly today, DateTime now)
    {
        var (label, tone, note, assignment, task, action) = r.Kind switch
        {
            "Accept" => ("Đã trình", "info", "Chờ tiếp nhận", "Tự động", "Tiếp nhận để rà soát", "accept"),
            "Review" => ("Đang rà soát", "accent", "Rà soát kinh doanh", "Tự động", "Duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do", "review"),
            "PriceReview" => ("Chờ duyệt", "info", "Bước Trưởng phòng KD", "Tự động", "Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến", "price-approve"),
            "Cancel" => ("Chờ quyết định", "warning", "Hồ sơ chưa ký", "Giao cho tôi", "Chấp thuận hoặc không chấp thuận kèm lý do", "cancel-review"),
            "CancelApproved" => ("Chờ quyết định", "warning", "Hồ sơ đã được BGĐ duyệt", "Giao cho tôi", "Chấp thuận hoặc không chấp thuận; nếu chấp thuận chuyển Ban Giám đốc", "cancel-review"),
            "Withdraw" => ("Chờ xác nhận", "warning", "Chưa rà soát", "Giao cho tôi", "Ghi nhận việc rút và hoàn trả hồ sơ về Nháp", "confirm-withdraw"),
            "Expiring" => ("Có hiệu lực", "success", "Của phòng · sắp hết hạn", null, "Theo dõi và nhắc nhân viên phụ trách đề xuất gia hạn", "view"),
            _ => throw new InvalidOperationException(r.Kind),
        };
        var due = r.DueDate is DateOnly d ? d.DayNumber - today.DayNumber : (int?)null;
        return new WorkTaskItem(r.RecordType, WorkQueueItems.LabelOf(r.RecordType), r.Code, r.Title, r.Customer, r.Kind, label, tone, note, task,
            action, null, r.Since, WorkQueueItems.Days(r.Since, now), due, r.Kind == "Expiring" ? 1 : 3, assignment);
    }
}
