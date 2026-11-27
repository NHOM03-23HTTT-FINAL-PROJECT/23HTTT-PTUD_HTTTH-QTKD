using QTKD.Domain.Contracts;
using System.Text.Json;
using QTKD.Domain.Customers;
using QTKD.Application.Common.Interfaces;
using static QTKD.Application.Features.Customers.CustomerValidator;

namespace QTKD.Application.Features.Customers;

public sealed partial class CustomerService
{
    private sealed record StoredReview(string? ReasonGroup, SuspensionPlanItem[]? Plan, string? CoordinationNote);
    private static string RequiredReason(string? value)
    {
        var reason = (value ?? "").Trim();
        return reason.Length is > 0 and <= 5000 ? reason : throw new BusinessException("VALIDATION", 400);
    }
    private static void RequireReady(ReactivationSourceResult review)
    {
        if (!review.Complete || review.Checks is null || review.MissingSources is { Length: > 0 })
            throw new BusinessException("REVIEW_INCOMPLETE", 503, new { sources = review.MissingSources });
        if (!review.Allowed || review.Checks.Any(c => c.Status == "unmet"))
            throw new BusinessException("CONDITIONS_NOT_MET", 409);
    }
    /// <summary>The manager's own basis stands in for checks no source has verified.</summary>
    private static string ReactivationBasis(ReactivationSourceResult review, string? requested)
    {
        var basis = (requested ?? "").Trim();
        if (basis.Length > 5000) throw new BusinessException("VALIDATION", 400);
        if (basis.Length > 0) return basis;
        return string.IsNullOrWhiteSpace(review.VerifiedBasis) ? throw new BusinessException("VALIDATION", 400) : review.VerifiedBasis;
    }
    private async Task<(CustomerDecision Decision, StoredReview? Review)> Previous(CustomerRecord row, CancellationToken ct)
    {
        var previous = (await repository.Decisions(row.Id, ct)).LastOrDefault();
        if (previous?.Type != "Suspend") throw new BusinessException("REVIEW_INCOMPLETE", 503);
        return (previous, previous.Metadata is null ? null : JsonSerializer.Deserialize<StoredReview>(previous.Metadata, Json));
    }
    public async Task<ReactivationContext> GetReactivationContext(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        await using var tx = await repository.Begin(ct);
        var row = await Find(actor, code, ct);
        await RequireStatusPermission(actor, ct);
        if (row.Status != "Suspended") throw new BusinessException("ALREADY_IN_STATUS", 409);
        var (previous, metadata) = await Previous(row, ct);
        var review = await statusSource.Reactivation(row.Id, actorId, metadata?.ReasonGroup, null, ct);
        if (review.Checks is null) throw new BusinessException("REVIEW_INCOMPLETE", 503, new { sources = review.MissingSources });
        var suspension = new SuspensionContext(metadata?.ReasonGroup ?? "", previous.Reason, [], previous.By, "",
            previous.At, metadata?.Plan ?? [], metadata?.CoordinationNote ?? "", []);
        var allowed = review.Complete && review.Allowed && review.MissingSources is not { Length: > 0 }
            && review.Checks.All(c => c.Status != "unmet");
        await tx.Commit(ct);
        return new(suspension, review.Checks, review.VerifiedBasis, allowed, review.MissingSources);
    }
    public async Task<StatusChangeResult> Reactivate(Guid actorId, Guid sessionId, string code, string key, ReactivateCustomerRequest request, CancellationToken ct)
    {
        Key(key); var customerCode = Code(code); var hash = Hash(new { customerCode, request });
        var reason = RequiredReason(request.Reason);
        if (request.Evidence is { Length: > 0 }) throw new BusinessException("EVIDENCE_UNAVAILABLE", 400);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.view", ct);
        await repository.LockRequest(actorId, "reactivate", key, ct);
        var row = await Find(actor, customerCode, ct, locked: true);
        await RequireStatusPermission(actor, ct);
        var replay = await Replay<StatusChangeResult>(actorId, "reactivate", key, hash, row.Id, ct);
        if (replay is not null) { await tx.Commit(ct); return replay with { Replayed = true }; }
        if (row.Status != "Suspended") throw new BusinessException("ALREADY_IN_STATUS", 409);
        if (row.Version != request.BaseVersion) throw new BusinessException("CONFLICT", 409);
        var (_, metadata) = await Previous(row, ct);
        var review = await statusSource.Reactivation(row.Id, actorId, metadata?.ReasonGroup, request.Exception, ct);
        RequireReady(review);
        var basis = ReactivationBasis(review, request.Basis);
        var checks = review.Checks!.Select(c => c.Status == "unknown" ? c with { Status = "met", Detail = basis } : c).ToArray();
        // Source checks may be slow; current role permissions must be checked again.
        await RequireStatusPermission(actor, ct);
        if (!await repository.SessionValid(actorId, sessionId, ct)) throw new BusinessException("SESSION_ENDED", 401);
        await repository.SetStatus(row.Id, "Active", ct);
        var decision = await repository.AddDecision(row.Id, actor.Id, "reactivate", reason, basis, null,
            JsonSerializer.Serialize(new { metadata?.ReasonGroup, checks }, Json), ct);
        var updated = await Find(actor, row.Id, ct);
        await Audit(actor.Id, "CUSTOMER_REACTIVATED", row, updated, reason, ct,
            new { id = decision, basis });
        var message = $"Khách hàng {updated.Code} – {updated.Name} đã được kích hoạt lại theo quyết định của {actor.Name}. " +
            $"Lý do: {reason.TrimEnd('.')}. Căn cứ: {basis.TrimEnd('.')}. Giao dịch mới vẫn phải đáp ứng điều kiện của từng phân hệ.";
        await repository.AddStatusNotifications(decision, (review.NotificationDepartments ?? []).Select(DepartmentName)
            .Append("Kinh doanh").Distinct().ToDictionary(d => d, _ => message), ct);
        var result = new StatusChangeResult(await View(updated, ct), false);
        await Receipt(actorId, "reactivate", key, hash, row.Id, result, ct);
        await tx.Commit(ct); return result;
    }
}
