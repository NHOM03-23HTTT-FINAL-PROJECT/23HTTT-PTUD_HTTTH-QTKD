using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractCoordinationRepository(QtkdDbContext db, IHttpContextAccessor? http = null) : IContractCoordinationRepository
{
    private const string Requested = "COORDINATION_REQUESTED";
    private const string Replied = "COORDINATION_REPLIED";

    public async Task<IReadOnlyList<ReviewCoordination>> ListAsync(Guid? contractId, CancellationToken ct)
    {
        // One entry per request (ordered by request id), preferring a reply, then the newest.
        // Keep recognizing the immutable legacy action name.
        var rows = await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == "ContractCoordination" && (contractId == null || a.EntityId == contractId))
            .Select(a => new { a.Action, a.ActedAt, a.ValueAfter }).ToListAsync(ct);
        return rows
            .Select(r => new { r.Action, r.ActedAt, Value = JsonSerializer.Deserialize<ReviewCoordination>(r.ValueAfter!)! })
            .GroupBy(r => r.Value.Id.ToString(), StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.OrderBy(r => r.Action is "coordination-reply" or Replied ? 0 : 1).ThenByDescending(r => r.ActedAt).First().Value)
            .ToArray();
    }

    public Task<T> InLockedContractAsync<T>(Guid contractId, Func<Task<T>> action, CancellationToken ct) =>
        ContractApprovalRepository.InLockedContractAsync(db, contractId, action, ct);

    public Task AssertReviewerAsync(ReviewActor actor, CancellationToken ct) =>
        ContractApprovalRepository.AssertActorAsync(db, actor, ct);

    public async Task AssertResponderAsync(Guid actorId, string department, CancellationToken ct)
    {
        var matches = await db.UserAccounts
            .Where(u => u.UserId == actorId && u.Status == UserStatus.Active && !u.MustChangePassword
                && db.Set<Department>().Any(d => d.DepartmentId == u.DepartmentId && d.Code == department))
            .Select(u => u.UserId).ForShare().ToListAsync(ct);
        if (matches.Count == 0) throw new ReviewFailure(403, "FORBIDDEN");
    }

    public Task<bool> DepartmentExistsAsync(string department, CancellationToken ct) =>
        db.Set<Department>().AnyAsync(d => d.Code == department, ct);

    public async Task AppendAsync(Guid actorId, ReviewCoordination value, bool isReply, CancellationToken ct)
    {
        db.Add(new AuditLog
        {
            EntityType = "ContractCoordination", EntityId = value.DocumentId, ActorId = actorId,
            Action = isReply ? Replied : Requested, ActedAt = value.RepliedAt ?? value.RequestedAt,
            ValueAfter = JsonSerializer.Serialize(value), IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync(ct);
    }
}
