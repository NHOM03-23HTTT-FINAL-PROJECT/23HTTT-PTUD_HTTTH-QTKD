using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

internal static class PaymentWorkflow
{
    private static readonly SigningStatus[] Active = [SigningStatus.Signing, SigningStatus.PendingSend];

    /// <summary>Ends the running approval round and cancels the open signing session of a statement.</summary>
    /// <returns>Assignees of the approval steps that were still open.</returns>
    public static async Task<List<Guid>> StopAsync(QtkdDbContext db, Guid id, ApprovalResult result, string endReason, string reason,
        DateTime now, CancellationToken ct)
    {
        var rounds = db.Set<ApprovalRound>().Where(r => r.StatementId == id && r.Result == ApprovalResult.Running);
        var assignees = await db.Set<ApprovalStep>().Where(s => rounds.Any(r => r.RoundId == s.RoundId) && s.Decision == null && s.AssigneeId != null)
            .Select(s => s.AssigneeId!.Value).Distinct().ToListAsync(ct);
        await db.Set<ApprovalStep>().Where(s => rounds.Any(r => r.RoundId == s.RoundId) && s.Decision == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.StepStatus, ApprovalStepStatus.Skipped), ct);
        await rounds.ExecuteUpdateAsync(s => s.SetProperty(x => x.Result, result).SetProperty(x => x.EndedAt, now)
            .SetProperty(x => x.EndReason, endReason), ct);
        // Payment statements have no signing provider integration yet, so the session and its unsent mail are closed locally.
        var sessions = db.Set<SigningSession>().Where(s => s.StatementId == id && Active.Contains(s.Status));
        await db.Set<MailOutbox>().Where(m => sessions.Any(s => s.SigningSessionId == m.SigningSessionId) && m.State != "Sent")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.State, "Cancelled"), ct);
        await sessions.ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, SigningStatus.Cancelled).SetProperty(x => x.Reason, reason)
            .SetProperty(x => x.ResultAt, now), ct);
        return assignees;
    }
}
