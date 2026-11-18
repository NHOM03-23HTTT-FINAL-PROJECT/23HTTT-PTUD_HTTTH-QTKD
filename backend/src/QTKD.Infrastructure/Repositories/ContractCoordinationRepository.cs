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
        // One entry per request, preferring a reply. Keep recognizing the immutable legacy action name.
        var payloads = await db.Database.SqlQuery<string>($"""
            SELECT DISTINCT ON (value_after->>'Id') value_after::text AS "Value" FROM qtkd.audit_log
            WHERE entity_type='ContractCoordination' AND ({contractId}::uuid IS NULL OR entity_id={contractId}::uuid)
            ORDER BY value_after->>'Id', CASE WHEN action IN ('coordination-reply',{Replied}) THEN 0 ELSE 1 END, acted_at DESC
            """).ToListAsync(ct);
        return payloads.Select(value => JsonSerializer.Deserialize<ReviewCoordination>(value)!).ToArray();
    }

    public Task<T> InLockedContractAsync<T>(Guid contractId, Func<Task<T>> action, CancellationToken ct) =>
        ContractApprovalRepository.InLockedContractAsync(db, contractId, action, ct);

    public Task AssertReviewerAsync(ReviewActor actor, CancellationToken ct) =>
        ContractApprovalRepository.AssertActorAsync(db, actor, ct);

    public async Task AssertResponderAsync(Guid actorId, string department, CancellationToken ct)
    {
        var matches = await db.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM qtkd.user_account u JOIN qtkd.department d USING(department_id)
            WHERE u.user_id={actorId} AND d.code={department} AND u.status='Active' AND NOT u.must_change_password
            FOR SHARE OF u
            """).ToListAsync(ct);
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
