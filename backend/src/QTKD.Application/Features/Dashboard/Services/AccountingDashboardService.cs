using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Dashboard;

public sealed class AccountingDashboardService(IAccountingDashboardRepository repository, TimeProvider clock)
{
    private const int RecentLimit = 5;

    public async Task<AccountingDashboard> Get(Actor actor, CancellationToken ct)
    {
        var chief = actor.Role == nameof(UserRole.AccountingManager);
        if (!chief && actor.Role != nameof(UserRole.Accountant)) throw new BusinessException("FORBIDDEN", 403);
        var now = clock.GetUtcNow().UtcDateTime;

        var periods = await repository.UnbilledPeriodsAsync(ct);
        var statements = await repository.StatementsAsync(ct);
        var changes = await repository.ChangeRequestsAsync(ct);

        var tasks = chief ? [] : periods.Select(p => PeriodTask(p, now)).ToList();
        var waiting = new List<WorkWaitingItem>();
        foreach (var s in statements) AddStatement(s, actor.Id, chief, now, tasks, waiting);
        foreach (var c in changes)
        {
            var code = Code(c.BillingPeriod, c.ContractCode);
            if (c.Status == "Approved" && (!chief || c.CreatedBy == actor.Id))
                tasks.Add(ToTask("PaymentChangeRequest", code, c.Customer, "Adjust", "Đã duyệt", "success", "Ban Giám đốc đã duyệt",
                    "Hủy hoặc giữ bảng gốc và lập bảng thanh toán điều chỉnh", "pay-adjust", 3, c.Since, now, c.Id) with { PaymentCode = c.PaymentCode });
            else if (c.Status != "Approved")
                waiting.Add(ToWaiting("PaymentChangeRequest", code, c.Customer, "Chờ duyệt", "info", "Ban Giám đốc", "Ban Giám đốc", c.Since, now, c.Id));
        }

        var ordered = WorkQueueItems.Order(tasks);
        var counts = new AccountingCounts(
            PriceWarnings: periods.Count(p => !p.HasPrice),
            ToCreate: periods.Count(p => p.HasPrice),
            NeedsFix: ordered.Count(t => t.Kind is "Revision" or "Rejected" or "SignFailed"),
            ToSign: ordered.Count(t => t.Kind == "ToSign"),
            ToIssue: ordered.Count(t => t.Kind == "ToIssue"),
            ToAssign: ordered.Count(t => t.Kind == "Assign"));

        var recent = statements.OrderByDescending(s => s.CreatedAt).Take(RecentLimit)
            .Select(s => new AccountingStatement(s.Id, s.ContractCode, s.Customer, s.BillingPeriod, s.Total, s.Status, s.SigningStatus)).ToList();

        return new AccountingDashboard(now, counts, ordered, waiting.OrderBy(w => w.Since).ToList(), recent, await Progress(statements, ct));
    }

    private static WorkTaskItem PeriodTask(AccountingPeriodRow p, DateTime now) => p.HasPrice
        ? ToTask("VolumePeriod", Code(p.BillingPeriod, p.ContractCode), p.Customer, "ToBill", "Đã khóa", "success",
            "Chưa lập bảng thanh toán", "Tiếp nhận sản lượng đã khóa và lập bảng thanh toán", "pay-create", 3, p.Since, now, p.PeriodId)
            with { ContractId = p.ContractId, BillingPeriod = p.BillingPeriod }
        : ToTask("VolumePeriod", Code(p.BillingPeriod, p.ContractCode), p.Customer, "PriceMissing", "Đã khóa", "success",
            "Chưa có bảng giá áp dụng cho kỳ", "Cảnh báo: báo Phòng Kinh doanh bổ sung bảng giá, chưa lập được bảng thanh toán", "view", 1, p.Since, now, p.PeriodId);

    private static void AddStatement(AccountingStatementRow s, Guid me, bool chief, DateTime now, List<WorkTaskItem> tasks, List<WorkWaitingItem> waiting)
    {
        var code = Code(s.BillingPeriod, s.ContractCode);
        // Kế toán trưởng chỉ xử lý bảng do mình lập; việc duyệt và phân công thì theo vai trò.
        var own = !chief || s.CreatedBy == me;

        void Do(string kind, string label, string tone, string? note, string task, string action, DateTime since, int priority = 3, string? assignment = null)
        {
            if (own || kind is "Approve" or "Assign")
                tasks.Add(ToTask("PaymentStatement", code, s.Customer, kind, label, tone, note, task, action, priority, since, now, s.Id, assignment)
                    with { PaymentCode = s.PaymentCode });
        }

        void Wait(string label, string tone, string step, string? person, DateTime since) =>
            waiting.Add(ToWaiting("PaymentStatement", code, s.Customer, label, tone, step, person, since, now, s.Id));

        switch (s.Status)
        {
            case "Draft":
                Do("Calculate", "Nháp", "neutral", null, "Kiểm tra và xác nhận kết quả tính tiền để chuyển Khai thác xác nhận sản lượng", "pay-confirm", s.CreatedAt);
                break;
            case "Calculated" when s.VolumeConfirmedAt is null:
                Wait("Đã tính tiền", "info", "Khai thác xác nhận sản lượng", "Phòng Khai thác", s.CreatedAt);
                break;
            case "Calculated" when s.SentToCustomerAt is { } sent && s.CustomerResult is null:
                Wait("Đã tính tiền", "info", "Khách hàng xác nhận", "Khách hàng", sent);
                break;
            case "Calculated":
                Do("Reconcile", "Đã tính tiền", "info", "Khai thác đã xác nhận", "Đối soát đơn giá, gửi khách hàng và ghi nhận xác nhận", "pay-reconcile", s.VolumeConfirmedAt!.Value);
                break;
            case "Reconciled":
                Do("Submit", "Đã đối soát", "info", null, "Trình duyệt bảng thanh toán", "pay-submit", s.ReconciledAt ?? s.CreatedAt);
                break;
            case "Submitted" when s.StepAssigneeId == me:
                Do("Approve", "Trình duyệt", "info", "Bước duyệt đầu · Phòng Kế toán", "Duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến", "pay-approve", s.StepSince ?? s.CreatedAt, assignment: "Giao cho tôi");
                break;
            case "Submitted" when chief && s.StepName == PaymentApprovalRoute.AccountingReviewStepName && s.StepAssigneeId is null:
                Do("Assign", "Trình duyệt", "info", "Chưa có người duyệt", "Phân công người duyệt bước kế toán", "assign", s.StepSince ?? s.CreatedAt, assignment: "Chờ phân công");
                break;
            case "Submitted":
                Wait("Trình duyệt", "info", s.StepName ?? "Phê duyệt", s.StepPerson, s.StepSince ?? s.CreatedAt);
                break;
            case "Approved" or "Signing" when s.SigningStatus is "Failed" or "Declined":
                Do("SignFailed", "Ký thất bại", "danger", null, "Xem lý do, sửa và trình lại", "pay-edit", s.SigningResultAt ?? s.CreatedAt, 4);
                break;
            case "Approved":
                Do("ToSign", "Đã duyệt", "success", "Chờ gửi ký", "Thông báo khách hàng, kiểm tra người ký và gửi ký điện tử", "pay-sign", s.RoundEndedAt ?? s.CreatedAt);
                break;
            case "Signing":
                Wait("Đang ký", "info", "Ký điện tử", "Đại diện công ty · khách hàng", s.SigningSentAt ?? s.CreatedAt);
                break;
            case "Signed":
                Do("ToIssue", "Ký hoàn tất", "success", "Chờ phát hành", "Kiểm tra chữ ký của các bên và phát hành", "pay-issue", s.SigningResultAt ?? s.CreatedAt);
                break;
            case "Revision":
                Do("Revision", "Yêu cầu sửa", "warning", null, "Xem lý do, sửa, tính lại và trình lại", "pay-edit", s.RoundEndedAt ?? s.CreatedAt, 4);
                break;
            case "Rejected":
                Do("Rejected", "Bị từ chối", "danger", null, "Hủy hoặc lập bảng mới nếu vẫn cần thu phí", "pay-new", s.RoundEndedAt ?? s.CreatedAt, 4);
                break;
        }
    }

    private async Task<SalesProgress?> Progress(IReadOnlyList<AccountingStatementRow> statements, CancellationToken ct)
    {
        var current = statements.Where(s => s.Status is "Submitted" or "Approved" or "Signing" or "Signed").MaxBy(s => s.CreatedAt);
        if (current is null) return null;
        var steps = (await repository.ApprovalStepsAsync(current.Id, ct)).Select(r => new SalesProgressStep(r.Step, r.State switch
        {
            "Completed" => "done",
            "Reviewing" => "reviewing",
            "Pending" => "pending-accept",
            _ => "waiting",
        }, r.Person, r.At)).ToList();
        var signing = current.Status == "Signed" ? "done" : current.Status == "Signing" ? "reviewing" : "waiting";
        steps.Add(new SalesProgressStep("Ký điện tử", signing, null, null));
        return new SalesProgress(Code(current.BillingPeriod, current.ContractCode), current.Customer, steps);
    }

    // Bảng thanh toán chưa có mã riêng trong DB nên được định danh bằng kỳ và mã hợp đồng.
    private static string Code(string billingPeriod, string contractCode) => $"T{billingPeriod[5..]}/{billingPeriod[..4]} · {contractCode}";

    private static string LabelOf(string recordType) => recordType switch
    {
        "PaymentStatement" => "Bảng thanh toán",
        "PaymentChangeRequest" => "Yêu cầu chỉnh sửa BTT",
        _ => WorkQueueItems.LabelOf(recordType),
    };

    private static WorkTaskItem ToTask(string type, string code, string customer, string kind, string label, string tone, string? note, string task,
        string action, int priority, DateTime since, DateTime now, Guid id, string? assignment = null) =>
        new(type, LabelOf(type), code, code, customer, kind, label, tone, note, task, action, null, since, WorkQueueItems.Days(since, now), null,
            priority, assignment, id.ToString());

    private static WorkWaitingItem ToWaiting(string type, string code, string customer, string label, string tone, string step, string? person,
        DateTime since, DateTime now, Guid id) =>
        new(type, LabelOf(type), code, code, customer, "Review", label, tone, step, person, false, since, WorkQueueItems.Days(since, now), false, id.ToString());
}
