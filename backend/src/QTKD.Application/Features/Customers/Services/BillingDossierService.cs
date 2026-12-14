using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Customers;

/// <summary>Billing of performed work for suspended customers, without reactivating them.</summary>
public sealed class BillingDossierService(IBillingDossierRepository repository)
{
    public const string MatchesPlan = "matches-plan";
    public const string NeedsClarification = "needs-clarification";
    public const int MaxNoteLength = 2000;
    private static readonly PaymentStatus[] Void = [PaymentStatus.Rejected, PaymentStatus.Cancelled];

    public async Task<BillingDossierCustomer[]> Customers(Actor actor, CancellationToken ct)
    {
        RequireAccountant(actor);
        return (await repository.SuspendedAsync(ct)).Select(c => new BillingDossierCustomer(c.Code, c.Name, c.SuspendedAt, c.Reason)).ToArray();
    }

    public async Task<BillingDossier> Get(Actor actor, string code, CancellationToken ct)
    {
        RequireAccountant(actor);
        var customer = await Suspended(code, ct);
        var lines = Unbilled(await repository.LinesAsync(customer.Id, customer.SuspensionNo, ct));
        var suspendedAt = customer.SuspendedAt!.Value;
        var statements = await repository.StatementsAsync(actor, customer.Id, ct);
        return new(customer.Id, customer.Code, customer.Name, suspendedAt, customer.Reason, customer.FollowUpPlan, Plan(customer.ReviewMetadata),
            lines.Where(l => !After(l, suspendedAt)).Select(l => Line(l, false)).ToArray(),
            lines.Where(l => After(l, suspendedAt)).Select(l => Line(l, true)).ToArray(),
            statements.Select(s => new BillingStatement(s.Id, s.ContractCode, s.BillingPeriod, s.TotalAmount, s.Status.ToString(), s.CreatedAt,
                FollowUp(s.Status))).ToArray());
    }

    public async Task Mark(Actor actor, string code, Guid lineId, BillingLineMarkRequest request, CancellationToken ct)
    {
        RequireAccountant(actor);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (request.Mark is not (MatchesPlan or NeedsClarification))
            throw new BusinessException("VALIDATION", 400, new { field = "mark", message = "Chọn kết quả đối chiếu với phương án." });
        if (request.Mark == NeedsClarification && note is null || note?.Length > MaxNoteLength)
            throw new BusinessException("VALIDATION", 400, new { field = "note", message = "Nhập nội dung cần làm rõ (tối đa 2000 ký tự)." });
        var customer = await Suspended(code, ct);
        var line = Unbilled(await repository.LinesAsync(customer.Id, customer.SuspensionNo, ct)).SingleOrDefault(l => l.Id == lineId)
            ?? throw new BusinessException("LINE_NOT_FOUND", 404);
        if (!After(line, customer.SuspendedAt!.Value)) throw new BusinessException("LINE_BEFORE_SUSPENSION");
        await repository.MarkAsync(actor, customer.Id, customer.SuspensionNo, lineId, request.Mark, note, ct);
    }

    /// <summary>Lines already on a statement that is still in force are billed; a rejected or cancelled statement frees them.</summary>
    public static DossierLine[] Unbilled(DossierLine[] lines) =>
        lines.Where(l => l.StatementStatuses.All(Void.Contains)).ToArray();

    /// <summary>Work is placed by when it was performed; a line without that date counts from when it was recorded.</summary>
    public static bool After(DossierLine line, DateTime suspendedAt) => (line.PerformedAt ?? line.RecordedAt ?? DateTime.MaxValue) >= suspendedAt;

    public static string? FollowUp(PaymentStatus status) => status switch
    {
        PaymentStatus.Draft or PaymentStatus.Calculated or PaymentStatus.Reconciled or PaymentStatus.Revision => "complete",
        PaymentStatus.Submitted => "approval",
        PaymentStatus.Approved or PaymentStatus.Signing or PaymentStatus.Signed or PaymentStatus.Issued => "revision",
        PaymentStatus.Rejected => "replacement",
        _ => null,
    };

    private async Task<DossierCustomer> Suspended(string code, CancellationToken ct)
    {
        var customer = await repository.CustomerAsync((code ?? "").Trim(), ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (customer.Status != "Suspended" || customer.SuspendedAt is null)
            throw new BusinessException("CUSTOMER_NOT_SUSPENDED");
        return customer;
    }

    private static void RequireAccountant(Actor actor)
    {
        if (actor.Role is not ("Accountant" or "AccountingManager")) throw new BusinessException("FORBIDDEN", 403);
    }

    private static BillingPlanItem[] Plan(string? metadata)
    {
        if (string.IsNullOrEmpty(metadata)) return [];
        using var document = JsonDocument.Parse(metadata);
        if (!document.RootElement.TryGetProperty("plan", out var plan) || plan.ValueKind != JsonValueKind.Array) return [];
        static string Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";
        return plan.EnumerateArray().Select(i => new BillingPlanItem(Text(i, "code"), Text(i, "kind"), Text(i, "department"), Text(i, "option"))).ToArray();
    }

    private static BillingLine Line(DossierLine l, bool markable) =>
        new(l.Id, l.RecordCode, l.ContractId, l.ContractCode, l.BillingPeriod, l.PeriodStatus == VolumeStatus.Locked, l.ServiceName, l.Unit,
            l.Quantity, l.PerformedAt, l.AreaName, l.Files.Select(f => new BillingEvidence(f.Id, f.Name, f.Size, f.UploadedAt)).ToArray(),
            markable ? l.Mark : null, markable ? l.MarkNote : null, markable ? l.MarkedAt : null);
}
