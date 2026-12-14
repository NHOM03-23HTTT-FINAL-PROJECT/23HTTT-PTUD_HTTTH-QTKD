using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Dashboard;

public sealed class LegalDashboardService(ILegalDashboardRepository repository, TimeProvider clock)
{
    private const int ConclusionLimit = 5;

    /// <summary>Mọi lượt kết luận của người dùng, cùng nguồn với các thẻ theo tháng.</summary>
    public async Task<IReadOnlyList<LegalConclusionHistoryItem>> History(Actor actor, CancellationToken ct)
    {
        EnsureLegal(actor);
        var rows = await repository.ConclusionsAsync(actor.Id, ct);
        return rows.OrderByDescending(r => r.At).Select(r => new LegalConclusionHistoryItem(r.Code,
            r.DocumentType == "Appendix" ? "appendix" : "contract", r.Title, r.Customer, r.Value, ContractRules.ToClientStatus(r.Status),
            r.Decision == "RequestRevision" ? "revision" : r.Decision.ToLowerInvariant(), r.Comment, r.At, r.RoundNo, r.StepOrder, r.StepCount,
            r.SubmittedAt, r.SubmittedByName, r.StartDate, r.EndDate, r.Areas?.Split('|') ?? [], StillOpen(r))).ToList();
    }

    // Hợp đồng vẫn đang dừng ở chính kết luận này: chưa trình lại và chưa đổi trạng thái.
    private static bool StillOpen(LegalConclusionRow r) =>
        r.Decision != "Approve" && r.RoundNo == r.LatestRoundNo && r.Status is "RevisionRequested" or "Rejected";

    private static void EnsureLegal(Actor actor)
    {
        if (actor.Role is not (nameof(UserRole.LegalManager) or nameof(UserRole.LegalStaff))) throw new BusinessException("FORBIDDEN", 403);
    }

    public async Task<LegalDashboard> Get(Actor actor, CancellationToken ct)
    {
        EnsureLegal(actor);
        var manager = actor.Role == nameof(UserRole.LegalManager);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = ContractCalendar.Today(clock);

        var assigned = await repository.AssignedAsync(actor.Id, ct);
        var waitingRows = await repository.WaitingAsync(actor.Id, manager, ct);
        var conclusions = await repository.ConclusionsAsync(actor.Id, ct);

        // Trưởng phòng phải xử lý hồ sơ chờ phân công và hồ sơ nhân viên chậm tiếp nhận.
        var followUps = manager ? waitingRows.Where(r => NeedsManager(r, now)).ToList() : [];
        var tasks = WorkQueueItems.Order(assigned.Select(r => ToTask(r, manager, now)).Concat(followUps.Select(r => ToFollowUp(r, now))));
        var waiting = waitingRows.Except(followUps).OrderBy(r => r.Since).Select(r => ToWaiting(r, now)).ToList();

        // Mốc tháng tính theo giờ Việt Nam.
        var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-7);
        var thisMonth = conclusions.Where(c => c.At >= monthStart).ToList();
        var counts = new LegalCounts(
            PendingAssign: tasks.Count(t => t.Kind == "Unassigned"),
            PendingAccept: assigned.Count(r => r.State == "Pending"),
            Reviewing: assigned.Count(r => r.State == "Reviewing"),
            ReviewedThisMonth: thisMonth.Count,
            ApprovedThisMonth: thisMonth.Count(c => c.Decision == "Approve"),
            NegativeThisMonth: thisMonth.Count(StillOpen));

        return new LegalDashboard(now, counts, tasks, waiting,
            assigned.OrderBy(r => r.Since)
                .Select(r => new LegalPendingDocument(r.ContractId, r.Code, r.Customer, r.DocumentType, r.Value, r.State == "Reviewing", r.Since)).ToList(),
            conclusions.OrderByDescending(c => c.At).Take(ConclusionLimit)
                .Select(c => new LegalConclusion(c.Code, c.Decision, c.Comment, c.At)).ToList());
    }

    private static (string Type, string Label) Record(string documentType) => documentType switch
    {
        "Appendix" => ("Appendix", "Phụ lục"),
        "PriceList" => ("PriceList", "Bảng giá"),
        "CancellationAgreement" => ("TerminationDocument", "Thỏa thuận hủy"),
        "TerminationRecord" => ("TerminationDocument", "Biên bản chấm dứt"),
        _ => ("Contract", "Hợp đồng"),
    };

    private static bool NeedsManager(LegalWaitingRow r, DateTime now) => r.Step == "Rà soát pháp lý"
        && (r.Person is null || (r.State == "Pending" && WorkQueueItems.Days(r.Since, now) >= WorkQueueItems.OverdueAcceptDays));

    private static WorkTaskItem ToFollowUp(LegalWaitingRow r, DateTime now)
    {
        var (type, label) = Record(r.DocumentType);
        var unassigned = r.Person is null;
        return new WorkTaskItem(type, label, r.Code, r.Code, r.Customer, unassigned ? "Unassigned" : "Overdue", "Rà soát pháp lý", "info",
            unassigned ? "Chờ phân công" : "Chờ tiếp nhận quá ngưỡng",
            unassigned ? "Chọn nhân viên Pháp chế đang hoạt động hoặc tự nhận" : "Nhắc nhân viên tiếp nhận hoặc xem tiến độ",
            unassigned ? "legal-assign" : "view", unassigned ? "legal-self-assign" : null,
            r.Since, WorkQueueItems.Days(r.Since, now), null, unassigned ? 2 : 3, unassigned ? "Chờ phân công" : r.Person, r.ContractId.ToString());
    }

    private static WorkTaskItem ToTask(LegalTaskRow r, bool manager, DateTime now)
    {
        var (type, label) = Record(r.DocumentType);
        var reviewing = r.State == "Reviewing";
        var task = !reviewing ? "Tiếp nhận hồ sơ để bắt đầu rà soát" : type switch
        {
            "Appendix" => "Đối chiếu hợp đồng gốc và các phụ lục liên quan, ghi kết luận",
            "TerminationDocument" => "Rà soát văn bản trước khi trình Ban Giám đốc",
            _ => "Ghi kết luận: đạt và chuyển Ban Giám đốc, yêu cầu chỉnh sửa hoặc từ chối",
        };
        return new WorkTaskItem(type, label, r.Code, r.Code, r.Customer, reviewing ? "Review" : "Accept", "Rà soát pháp lý", "info",
            reviewing ? "Đang rà soát" : "Chờ tiếp nhận", task, reviewing ? "legal-review" : "legal-accept", null,
            r.Since, WorkQueueItems.Days(r.Since, now), null, 3, manager ? "Tự nhận" : "Giao cho tôi", r.ContractId.ToString());
    }

    private static WorkWaitingItem ToWaiting(LegalWaitingRow r, DateTime now)
    {
        var (type, label) = Record(r.DocumentType);
        var status = r.Step != "Rà soát pháp lý" || r.Person is null ? r.Step : r.State == "Reviewing" ? "Đang rà soát" : "Chờ tiếp nhận";
        return new WorkWaitingItem(type, label, r.Code, r.Code, r.Customer, "Review", status, "info", r.Step, r.Person, r.Person is null,
            r.Since, WorkQueueItems.Days(r.Since, now), false, r.ContractId.ToString());
    }
}
