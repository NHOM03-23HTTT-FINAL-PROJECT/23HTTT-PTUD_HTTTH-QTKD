using QTKD.Domain.Contracts;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Customers;
using static QTKD.Application.Features.Customers.CustomerValidator;

namespace QTKD.Application.Features.Customers;

public sealed partial class CustomerService
{
    public static readonly SuspensionReasonGroup[] SuspensionReasons =
    [
        new("CONG_NO", "Công nợ quá hạn"), new("VI_PHAM_HD", "Vi phạm điều khoản hợp đồng"),
        new("TRANH_CHAP", "Tranh chấp đang giải quyết"), new("VAN_HANH", "Vấn đề vận hành, an toàn"),
        new("DE_NGHI_KH", "Theo đề nghị của khách hàng"), new("KHAC", "Lý do khác")
    ];

    private static readonly Dictionary<string, string> DepartmentNames = new(StringComparer.OrdinalIgnoreCase)
        { ["KD"] = "Kinh doanh", ["KT"] = "Khai thác", ["KTOAN"] = "Kế toán", ["PC"] = "Pháp chế" };
    private static string DepartmentName(string department) => DepartmentNames.GetValueOrDefault(department, department);
    private static readonly Dictionary<string, string> DepartmentCodes =
        new() { ["Kinh doanh"] = "KD", ["Khai thác"] = "KT", ["Kế toán"] = "KTOAN", ["Pháp chế"] = "PC" };

    /// <summary>The department whose confirmation a suspension reason needs before reactivation; null when none does.</summary>
    public static string? ReasonDepartment(string? reasonGroup) => reasonGroup switch
    {
        "CONG_NO" => "Kế toán", "VAN_HANH" => "Khai thác", "TRANH_CHAP" or "VI_PHAM_HD" => "Pháp chế", _ => null
    };

    private static Dictionary<string, string> SuspensionMessages(CustomerRecord row, CustomerActor actor, string reasonGroup,
        string reason, SuspensionPlanItem[] plan, string note, string[] departments)
    {
        var group = SuspensionReasons.Single(g => g.Code == reasonGroup).Label;
        var header = $"Khách hàng {row.Code} – {row.Name} đã được tạm ngưng theo quyết định của {actor.Name}. Lý do: {group} – {reason.TrimEnd('.')}.";
        return departments.Select(DepartmentName).Append("Kinh doanh").Distinct().ToDictionary(d => d, d =>
        {
            var work = plan.Where(p => DepartmentName(p.Department) == d).Select(p => $"{p.Code}: {p.Option}").ToArray();
            var body = work.Length > 0
                ? $" Việc phòng {d} cần phối hợp: {string.Join("; ", work)}."
                : d == ReasonDepartment(reasonGroup) ? ""
                : $" Phòng {d} không có hồ sơ cần phối hợp; không phát sinh giao dịch dịch vụ mới với khách hàng này.";
            if (d == ReasonDepartment(reasonGroup))
                body += $" Phòng {d} xử lý nguyên nhân tạm ngưng ({group.ToLowerInvariant()}) và xác nhận để Kinh doanh xem xét kích hoạt lại.";
            var reply = d == "Kinh doanh" ? "" : " Phản hồi khi đã xử lý tại mục \"Yêu cầu phối hợp phòng ban\".";
            return header + body + (note.Length > 0 ? $" Ghi chú phối hợp: {note.TrimEnd('.')}." : "") + reply;
        });
    }

    private static string ReviewToken(CustomerRecord row, SuspensionSourceResult source) =>
        Hash(new { row.Id, row.Version, source.Complete, source.Fingerprint, source.Items, source.FailedKinds,
            source.MissingSources, source.NotificationDepartments });

    public async Task<SuspensionReview> GetSuspensionReview(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        await using var tx = await repository.Begin(ct, repeatableRead: true);
        var row = await Find(actor, code, ct);
        await RequireStatusPermission(actor, ct);
        if (row.Status != "Active") throw new BusinessException("ALREADY_IN_STATUS", 409);
        var source = await statusSource.Suspension(row.Id, actor.Id, false, ct);
        var result = new SuspensionReview(source.Items, source.FailedKinds, source.MissingSources,
            ReviewToken(row, source), source.NotificationDepartments, source.Complete ? null : await repository.Now(ct));
        await tx.Commit(ct);
        return result;
    }

    public async Task<StatusChangeResult> Suspend(Guid actorId, Guid sessionId, string code, string key,
        SuspendCustomerRequest request, CancellationToken ct)
    {
        Key(key); var customerCode = Code(code); var hash = Hash(new { customerCode, request });
        var reason = RequiredReason(request.Reason);
        var note = (request.CoordinationNote ?? "").Trim();
        if (!SuspensionReasons.Any(g => g.Code == request.ReasonGroup) || note.Length > 5000 || request.BaseVersion < 1
            || request.Plan is null || request.Plan.Length > 1000 || request.Plan.Any(p => p is null
                || string.IsNullOrWhiteSpace(p.Id) || p.Id.Length > 200 || string.IsNullOrWhiteSpace(p.Option) || p.Option.Length > 1000)
            || string.IsNullOrWhiteSpace(request.ReviewToken) || request.ReviewToken.Length > 128)
            throw new BusinessException("VALIDATION", 400);
        if (request.Evidence is { Length: > 0 }) throw new BusinessException("EVIDENCE_UNAVAILABLE", 400);

        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.view", ct);
        await repository.LockRequest(actorId, "suspend", key, ct);
        var row = await Find(actor, customerCode, ct, locked: true);
        await RequireStatusPermission(actor, ct);
        var replay = await Replay<StatusChangeResult>(actorId, "suspend", key, hash, row.Id, ct);
        if (replay is not null) { await tx.Commit(ct); return replay with { Replayed = true }; }
        if (row.Status != "Active") throw new BusinessException("ALREADY_IN_STATUS", 409);
        if (row.Version != request.BaseVersion) throw new BusinessException("CONFLICT", 409);

        // The authoritative provider protects the records until this transaction ends.
        // A complete, empty review is valid; unavailable sources are not empty reviews.
        var source = await statusSource.Suspension(row.Id, actor.Id, true, ct);
        if (!source.Complete || source.MissingSources.Length > 0 || source.FailedKinds.Length > 0)
            throw new BusinessException("REVIEW_INCOMPLETE", 503, new { sources = source.MissingSources });
        if (request.ReviewToken != ReviewToken(row, source)) throw new BusinessException("REVIEW_CHANGED", 409);
        if (request.Plan.Length != source.Items.Length || request.Plan.Select(p => p.Id).Distinct().Count() != request.Plan.Length)
            throw new BusinessException("PLAN_INCOMPLETE", 409);
        var plan = source.Items.Select(item =>
        {
            var choice = request.Plan.SingleOrDefault(p => p.Id == item.Id)?.Option;
            if (choice is null || !item.Options.Contains(choice)) throw new BusinessException("PLAN_INCOMPLETE", 409);
            return new SuspensionPlanItem(item.Id, item.Kind, item.Code, item.Department, item.PlanNote, choice);
        }).ToArray();
        if (plan.Length > 0 && note.Length == 0) throw new BusinessException("PLAN_INCOMPLETE", 409);

        await RequireStatusPermission(actor, ct);
        if (!await repository.SessionValid(actorId, sessionId, ct)) throw new BusinessException("SESSION_ENDED", 401);
        await repository.SetStatus(row.Id, "Suspended", ct);
        var followUp = plan.Length == 0 ? null : string.Join("\n", plan.Select(p => $"{p.Code}: {p.Option}"));
        var decision = await repository.AddDecision(row.Id, actor.Id, "suspend", reason, note.Length == 0 ? null : note,
            followUp, JsonSerializer.Serialize(new { request.ReasonGroup, plan, coordinationNote = note,
                reviewToken = request.ReviewToken, source.Fingerprint }, Json), ct);
        var updated = await Find(actor, row.Id, ct);
        await Audit(actor.Id, "CUSTOMER_SUSPENDED", row, updated, reason, ct,
            new { id = decision, plan, coordinationNote = note });
        var messages = SuspensionMessages(updated, actor, request.ReasonGroup!, reason, plan, note,
            source.NotificationDepartments.Append(ReasonDepartment(request.ReasonGroup!)).OfType<string>().ToArray());
        await repository.AddStatusNotifications(decision, messages, ct);
        var requestedAt = await repository.Now(ct);
        foreach (var (department, content) in messages.Where(m => m.Key != "Kinh doanh"))
            await repository.AddCoordination(actor.Id, new(Guid.NewGuid(), updated.Id, updated.Code, updated.Name, decision,
                DepartmentCodes[department], content, actor.Name, requestedAt), false, ct);
        var result = new StatusChangeResult(await View(updated, ct), false);
        await Receipt(actorId, "suspend", key, hash, row.Id, result, ct);
        await tx.Commit(ct);
        return result;
    }
}
