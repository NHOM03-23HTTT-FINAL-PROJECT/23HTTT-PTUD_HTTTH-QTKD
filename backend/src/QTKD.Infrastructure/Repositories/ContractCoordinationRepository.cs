using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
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
        var rows = await (from audit in db.AuditLogs.AsNoTracking()
                          join contract in db.Contracts.AsNoTracking() on audit.EntityId equals contract.ContractId
                          where audit.EntityType == "ContractCoordination" && (contractId == null || audit.EntityId == contractId)
                          select new { audit.Action, audit.ActedAt, audit.ValueAfter, contract.ContractCode }).ToListAsync(ct);
        return rows
            .Select(r => new { r.Action, r.ActedAt, Value = JsonSerializer.Deserialize<ReviewCoordination>(r.ValueAfter!)! with { DocumentCode = r.ContractCode } })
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

    public async Task AppendAsync(Guid actorId, ReviewCoordination value, Guid? replyRecipientId, CancellationToken ct)
    {
        var isReply = replyRecipientId.HasValue;
        var action = isReply ? Replied : Requested;
        var createdAt = value.RepliedAt ?? value.RequestedAt;
        db.Add(new AuditLog
        {
            EntityType = "ContractCoordination", EntityId = value.DocumentId, ActorId = actorId,
            Action = action, ActedAt = createdAt,
            ValueAfter = JsonSerializer.Serialize(value), IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });

        Guid[] recipients = replyRecipientId is Guid requester ? [requester] : await db.UserAccounts
            .Where(u => u.UserId != actorId && u.Status == UserStatus.Active && !u.MustChangePassword
                && db.Set<Department>().Any(d => d.DepartmentId == u.DepartmentId && d.Code == value.Department))
            .Select(u => u.UserId).ToArrayAsync(ct);
        var content = isReply ? NotificationKinds.CoordinationReply(value.DocumentCode) : NotificationKinds.CoordinationRequest(value.DocumentCode);
        db.Notifications.AddRange(recipients.Select(recipient => new Notification
        {
            RecipientId = recipient, RecordType = RecordType.Contract, RecordId = value.DocumentId,
            Content = content, SendStatus = SendStatus.Pending, CreatedAt = createdAt,
            SourceEventKey = $"contract:coordination:{value.Id:D}:{action}"
        }));
        await db.SaveChangesAsync(ct);
    }
}
