using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

/// <summary>Cancelling unissued payment statements through a request the board decides.</summary>
public sealed class PaymentCancellationService(IPaymentCancellationRepository repository)
{
    public const int MaxReasonLength = 2000;
    private static readonly int[] Sizes = [10, 20, 50];
    private static readonly string[] Board = ["BoardMember", "BoardChair"];

    public static readonly PaymentStatus[] Cancellable =
    [
        PaymentStatus.Draft, PaymentStatus.Calculated, PaymentStatus.Reconciled, PaymentStatus.Submitted, PaymentStatus.Revision,
        PaymentStatus.Approved, PaymentStatus.Signing, PaymentStatus.Signed
    ];

    // Accountants work within their own statements; the Chief Accountant covers the whole department. Neither decides.
    private static bool IsAccountant(Actor actor) => actor.Role == "Accountant";
    private static bool IsAccounting(Actor actor) => IsAccountant(actor) || actor.Role == "AccountingManager";
    private static bool IsBoard(Actor actor) => Board.Contains(actor.Role);

    public async Task<PaymentStatementPage> Search(Actor actor, PaymentStatementQuery query, CancellationToken ct)
    {
        RequireReader(actor);
        var page = query.Page ?? 1;
        var size = query.Size ?? 20;
        if (page < 1 || !Sizes.Contains(size)) throw new BusinessException("INVALID_QUERY", 400);
        PaymentStatus? status = null;
        if (!string.IsNullOrEmpty(query.Status))
            status = Enum.GetNames<PaymentStatus>().Contains(query.Status, StringComparer.Ordinal)
                ? Enum.Parse<PaymentStatus>(query.Status) : throw new BusinessException("INVALID_QUERY", 400);
        var period = string.IsNullOrWhiteSpace(query.Period) ? null : query.Period.Trim();
        if (period is not null && !Regex.IsMatch(period, "^[0-9]{4}-(0[1-9]|1[0-2])$", RegexOptions.CultureInvariant))
            throw new BusinessException("INVALID_QUERY", 400);
        var selected = query.Statuses ?? [];
        if (selected.Length > 20 || selected.Any(value => !Enum.GetNames<PaymentStatus>().Contains(value)) ||
            query.Sort is not (null or "" or "contract" or "period" or "customer" or "total" or "date" or "status"))
            throw new BusinessException("INVALID_QUERY", 400);
        var (items, total) = await repository.SearchAsync(new(status, (query.Q ?? "").Trim().ToLowerInvariant(), period, page, size,
            selected.Length == 0 ? null : selected.Select(Enum.Parse<PaymentStatus>).ToArray(), query.Sort, query.Descending,
            IsAccountant(actor) ? actor.Id : null), ct);
        return new(items.Select(Item).ToArray(), total, page, size);
    }

    public async Task<PaymentStatementDetail> Get(Actor actor, Guid id, CancellationToken ct)
    {
        RequireReader(actor);
        var row = await Find(actor, id, ct);
        var requests = await repository.RequestsAsync(id, ct);
        var step = await repository.RunningStepAsync(id, ct);
        var signing = await repository.RunningSigningAsync(id, ct);
        var cancellable = Cancellable.Contains(row.Status);
        return new(Item(row),
            requests.Select(r => new CancellationRequestItem(r.Id, r.Reason, r.Status.ToString(), r.RequestedBy, r.RequestedAt,
                r.DecidedBy, r.Comment, r.DecidedAt)).ToArray(),
            step is null ? null : new(step.StepName, step.Assignee, step.Status.ToString()),
            signing is null ? null : new(signing.Status.ToString(), signing.SentAt, signing.CustomerSignerName, signing.CompanySignedAt),
            row.SentToCustomerAt,
            IsAccounting(actor) && cancellable && !row.PendingCancellation && !row.PendingRevision &&
                await repository.HasPermissionAsync(actor.Id, "payments.cancel", ct),
            IsBoard(actor) && cancellable && row.PendingCancellation && await repository.HasPermissionAsync(actor.Id, "payments.cancel-approve", ct));
    }

    public async Task<PendingCancellationItem[]> Pending(Actor actor, string? status, CancellationToken ct)
    {
        if (!IsBoard(actor)) throw new BusinessException("FORBIDDEN", 403);
        if (!string.IsNullOrEmpty(status) && status != nameof(ChangeRequestStatus.Pending)) throw new BusinessException("INVALID_QUERY", 400);
        return (await repository.PendingAsync(ct))
            .Select(p => new PendingCancellationItem(p.RequestId, Item(p.Statement), p.Reason, p.RequestedBy, p.RequestedAt)).ToArray();
    }

    public async Task<CancellationRequestCreated> RequestCancellation(Actor actor, Guid id, CancelStatementRequest request, CancellationToken ct)
    {
        if (!IsAccounting(actor)) throw new BusinessException("FORBIDDEN", 403);
        var reason = Text(request.Reason, "reason", "Vui lòng nhập lý do hủy (tối đa 2000 ký tự).");
        var row = await Find(actor, id, ct);
        if (!Cancellable.Contains(row.Status)) throw new BusinessException("STATEMENT_NOT_CANCELLABLE");
        if (row.PendingCancellation) throw new BusinessException("CANCELLATION_PENDING");
        if (row.PendingRevision) throw new BusinessException("REVISION_PENDING");
        var created = await repository.RequestAsync(actor, id, Cancellable, Code(row), reason, ct, IsAccountant(actor) ? actor.Id : null)
            ?? throw new BusinessException("STATE_CHANGED");
        return new(created);
    }

    public async Task Decide(Actor actor, Guid id, Guid requestId, CancellationDecisionRequest request, CancellationToken ct)
    {
        if (!IsBoard(actor)) throw new BusinessException("FORBIDDEN", 403);
        var comment = Text(request.Comment, "comment", "Vui lòng nhập ý kiến (tối đa 2000 ký tự).");
        var row = await repository.FindAsync(id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (!(await repository.RequestsAsync(id, ct)).Any(r => r.Id == requestId && r.Status == ChangeRequestStatus.Pending))
            throw new BusinessException("STEP_DONE");
        if (!Cancellable.Contains(row.Status)) throw new BusinessException("STATEMENT_NOT_CANCELLABLE");
        if (!await repository.DecideAsync(actor, id, requestId, Cancellable, request.Approve, Code(row), comment, ct))
            throw new BusinessException("STEP_DONE");
    }

    /// <summary>Statements have no code of their own; the contract and billing period identify them to people.</summary>
    public static string Code(PaymentStatementRow row) => $"{row.ContractCode} kỳ {row.BillingPeriod}";

    /// <summary>A statement outside the accountant's scope reads as missing, so its existence is not revealed.</summary>
    private async Task<PaymentStatementRow> Find(Actor actor, Guid id, CancellationToken ct)
    {
        var row = await repository.FindAsync(id, ct);
        if (row is null || IsAccountant(actor) && !await repository.InScopeAsync(actor.Id, id, ct)) throw new BusinessException("NOT_FOUND", 404);
        return row;
    }

    private static void RequireReader(Actor actor)
    {
        if (!IsAccounting(actor) && !IsBoard(actor)) throw new BusinessException("FORBIDDEN", 403);
    }

    private static string Text(string? value, string field, string message)
    {
        var text = (value ?? "").Trim();
        return text.Length is > 0 and <= MaxReasonLength ? text : throw new BusinessException("VALIDATION", 400, new { field, message });
    }

    private static PaymentStatementItem Item(PaymentStatementRow r) =>
        new(r.Id, Code(r), r.ContractCode, r.CustomerName, r.BillingPeriod, r.TotalAmount, r.Status.ToString(), r.CreatedAt, r.IssuedAt, r.PendingCancellation);
}
