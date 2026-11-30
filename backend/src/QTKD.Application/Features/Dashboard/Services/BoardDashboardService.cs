using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Dashboard;

public sealed class BoardDashboardService(IBoardDashboardRepository repository, TimeProvider clock)
{
    private const int ResultLimit = 5;

    /// <summary>Mọi lượt quyết định của người dùng, cùng nguồn với các thẻ theo tháng.</summary>
    public async Task<IReadOnlyList<BoardResultHistoryItem>> History(Actor actor, CancellationToken ct)
    {
        EnsureBoard(actor);
        var rows = await repository.ResultsAsync(actor.Id, ct);
        return rows.OrderByDescending(r => r.At).Select(r =>
        {
            var (type, label) = Record(r.RecordType);
            return new BoardResultHistoryItem(type, label, Code(r.Code, r.BillingPeriod), r.Code, r.Title, r.Customer,
                type is "PriceList" or "PaymentStatement" ? r.Status : ContractRules.ToClientStatus(r.Status),
                r.Decision, r.Comment, r.At, r.RoundNo, StillOpen(r));
        }).ToList();
    }

    // Hồ sơ vẫn đang dừng ở chính quyết định này: chưa trình lại và chưa đổi trạng thái.
    private static bool StillOpen(BoardResultRow r) =>
        r.Decision != "Approve" && r.RoundNo == r.LatestRoundNo && r.Status is "RevisionRequested" or "Revision" or "Rejected";

    private static void EnsureBoard(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.BoardChair) or nameof(UserRole.BoardMember))) throw new BusinessException("FORBIDDEN", 403);
    }

    public async Task<BoardDashboard> Get(Actor actor, CancellationToken ct)
    {
        EnsureBoard(actor);
        var chair = actor.Role == nameof(UserRole.BoardChair);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = ContractCalendar.Today(clock);

        var assigned = await repository.AssignedAsync(actor.Id, ct);
        var waitingRows = await repository.WaitingAsync(actor.Id, chair, ct);
        var results = await repository.ResultsAsync(actor.Id, ct);

        // Tổng Giám đốc phải phân công hồ sơ đến bước Phê duyệt mà chưa có người.
        var unassigned = chair ? waitingRows.Where(r => r.Kind == "Step" && r.Person is null).OrderBy(r => r.Since).ToList() : [];
        var tasks = WorkQueueItems.Order(assigned.Select(r => ToTask(r, chair, now)).Concat(unassigned.Select(r => ToUnassigned(r, now))));
        var waiting = waitingRows.Except(unassigned).OrderBy(r => r.Since).Select(r => ToWaiting(r, chair, now)).ToList();
        var overview = chair ? await repository.OverviewAsync(ct) : [];
        var contracts = assigned.Where(r => r.Kind == "Approval" && IsContractDocument(r.RecordType)).OrderBy(r => r.Since).ToList();

        // Mốc tháng tính theo giờ Việt Nam.
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-7);
        var thisMonth = results.Where(r => r.At >= monthStart).ToList();
        var counts = new BoardCounts(
            PendingAssign: unassigned.Count,
            ToSign: tasks.Count(t => t.Kind == "Sign"),
            PendingAccept: tasks.Count(t => t.Kind == "Accept"),
            Reviewing: tasks.Count(t => t.Kind == "Approve"),
            ApprovedThisMonth: thisMonth.Count(r => r.Decision == "Approve"),
            NegativeThisMonth: thisMonth.Count(StillOpen));

        return new BoardDashboard(now, counts, tasks, waiting,
            contracts.Select(r => new BoardPendingContract(r.Id, r.Code, r.Customer, r.Value, r.LegalDecision, r.LegalNote, r.State == "Reviewing")).ToList(),
            results.OrderByDescending(r => r.At).Take(ResultLimit)
                .Select(r => new BoardResult(Code(r.Code, r.BillingPeriod), r.Customer, r.Decision, r.Comment, r.At)).ToList(),
            contracts.Count > 0 ? await Progress(contracts[0], ct) : null,
            unassigned.Select(r => new BoardUnassigned(r.Id, r.Code, r.Customer, Record(r.RecordType).Type, Record(r.RecordType).Label, r.Value, r.Since)).ToList(),
            overview.Select(r => new BoardOverview(r.Group, r.Key, r.Count)).ToList());
    }

    private static bool IsContractDocument(string recordType) => recordType is not ("PriceList" or "PaymentStatement");

    private static (string Type, string Label) Record(string recordType) => recordType switch
    {
        "Appendix" => ("Appendix", "Phụ lục"),
        "CancellationAgreement" => ("TerminationDocument", "Thỏa thuận hủy"),
        "TerminationRecord" => ("TerminationDocument", "Biên bản chấm dứt"),
        "PriceList" => ("PriceList", "Bảng giá"),
        "PaymentStatement" => ("PaymentStatement", "Bảng thanh toán"),
        "CancelRequest" => ("CancelRequest", "Đề nghị hủy"),
        _ => ("Contract", "Hợp đồng"),
    };

    // Bảng thanh toán chưa có mã riêng trong DB nên được định danh bằng kỳ và mã hợp đồng.
    private static string Code(string code, string? billingPeriod) =>
        billingPeriod is null ? code : $"T{billingPeriod[5..]}/{billingPeriod[..4]} · {code}";

    private static WorkTaskItem ToUnassigned(BoardWaitingRow r, DateTime now)
    {
        var (type, label) = Record(r.RecordType);
        var price = type == "PriceList";
        return new WorkTaskItem(type, label, r.Code, r.Code, r.Customer, "Unassigned", price ? "Chờ duyệt" : "Phê duyệt", "info",
            price ? "Bước Ban Giám đốc chưa có người được giao" : "Chờ phân công",
            price ? "Phân công người xử lý hoặc tự nhận" : "Chọn thành viên Ban Giám đốc đang hoạt động hoặc tự nhận",
            price ? "price-assign" : "board-assign", price ? null : "board-self-assign",
            r.Since, WorkQueueItems.Days(r.Since, now), null, 2, "Chờ phân công", r.Id.ToString());
    }

    private static WorkTaskItem ToTask(BoardTaskRow r, bool chair, DateTime now)
    {
        var (type, label) = Record(r.RecordType);
        var (kind, status, note, task, action) = (r.Kind, type) switch
        {
            ("Cancel", _) => ("Cancel", "Chờ quyết định", "Hồ sơ đã được Ban Giám đốc duyệt", "Chấp thuận hoặc không chấp thuận hủy", "cancel-review"),
            ("Signing", "PaymentStatement") => ("Sign", "Đang ký", "Chờ chữ ký đại diện công ty", "Ký trên dịch vụ ký điện tử", "pay-company-sign"),
            ("Signing", _) => ("Sign", "Đang ký", "Chờ chữ ký đại diện công ty", "Ký trên dịch vụ ký điện tử", "board-sign"),
            (_, "PriceList") => ("Approve", "Chờ duyệt", "Bước Ban Giám đốc", "Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm ý kiến", "price-approve"),
            (_, "PaymentStatement") => ("Approve", "Trình duyệt", "Bước cuối", "Phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do", "pay-approve"),
            _ when r.State == "Pending" => ("Accept", "Phê duyệt", "Chờ tiếp nhận", "Tiếp nhận hồ sơ", "board-accept"),
            _ => ("Approve", "Phê duyệt", "Đang phê duyệt", type switch
            {
                "Appendix" => "Xem phụ lục, hợp đồng gốc và kết quả rà soát rồi quyết định",
                "TerminationDocument" => "Quyết định sau khi có kết quả rà soát pháp lý",
                _ => "Xem kết luận pháp lý, phê duyệt, yêu cầu chỉnh sửa hoặc từ chối kèm lý do",
            }, "board-approve"),
        };
        var code = Code(r.Code, r.BillingPeriod);
        return new WorkTaskItem(type, label, code, code, r.Customer, kind, status, kind == "Cancel" ? "warning" : "info", note, task, action, null,
            r.Since, WorkQueueItems.Days(r.Since, now), null, 3, chair ? "Tự nhận" : "Giao cho tôi", r.Id.ToString());
    }

    private static WorkWaitingItem ToWaiting(BoardWaitingRow r, bool chair, DateTime now)
    {
        var (type, label) = Record(r.RecordType);
        var signing = r.Kind == "Signing";
        var days = WorkQueueItems.Days(r.Since, now);
        var step = signing ? "Ký kết"
            : chair && r.State == "Pending" && days >= WorkQueueItems.OverdueAcceptDays ? "Chờ tiếp nhận quá ngưỡng"
            : "Phê duyệt";
        var status = signing ? "Đã duyệt" : type == "PriceList" ? "Chờ duyệt" : "Phê duyệt";
        return new WorkWaitingItem(type, label, r.Code, r.Code, r.Customer, "Review", status, signing ? "success" : "info", step, r.Person,
            r.Person is null, r.Since, days, false, r.Id.ToString());
    }

    private async Task<SalesProgress> Progress(BoardTaskRow contract, CancellationToken ct)
    {
        var steps = (await repository.ApprovalStepsAsync(contract.Id, ct)).Select(r => new SalesProgressStep(r.Step, r.State switch
        {
            "Completed" => "done",
            "Reviewing" => "reviewing",
            "Pending" => "pending-accept",
            _ => "waiting",
        }, r.Person, r.At)).ToList();
        return new SalesProgress(contract.Code, contract.Customer, steps);
    }
}
