using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractApprovals;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>A price list version reviewed by the shared approval engine, next to contracts.</summary>
internal static class PriceReviewDocuments
{
    public static async Task<Dictionary<Guid, AssignmentDocument>> LoadAsync(QtkdDbContext db, Guid[] ids, CancellationToken ct, bool requireWorkflow)
    {
        var sources = await (from list in db.Set<PriceList>().AsNoTracking()
                             join contract in db.Contracts.AsNoTracking() on list.ContractId equals contract.ContractId
                             join customer in db.Set<Customer>().AsNoTracking() on contract.CustomerId equals customer.CustomerId
                             join owner in db.UserAccounts.AsNoTracking() on list.OwnerId equals owner.UserId
                             join department in db.Set<Department>().AsNoTracking() on owner.DepartmentId equals department.DepartmentId
                             join round in db.Set<ApprovalRound>().AsNoTracking() on list.PriceListId equals round.PriceListId
                             join user in db.UserAccounts.AsNoTracking() on round.SubmittedBy equals user.UserId into submitters
                             from submitter in submitters.DefaultIfEmpty()
                             where ids.Contains(list.PriceListId)
                                 && round.RoundNo == db.Set<ApprovalRound>().Where(r => r.PriceListId == list.PriceListId).Max(r => r.RoundNo)
                             select new { List = list, Round = round, contract.Title, customer.CustomerName, owner.FullName, department.Code,
                                 SubmittedByName = submitter == null ? null : submitter.FullName }).ToListAsync(ct);
        var result = new Dictionary<Guid, AssignmentDocument>();
        if (sources.Count == 0) return result;

        var roundIds = sources.Select(s => s.Round.RoundId).ToArray();
        var listIds = sources.Select(s => s.List.PriceListId).ToArray();
        var tasks = (await (from task in db.Set<ApprovalStep>().AsNoTracking()
                            join user in db.UserAccounts.AsNoTracking() on task.AssigneeId equals user.UserId into assignees
                            from assignee in assignees.DefaultIfEmpty()
                            where roundIds.Contains(task.RoundId)
                            orderby task.StepOrder
                            select new ContractApprovalRepository.StepRow(task, assignee == null ? null : assignee.FullName)).ToListAsync(ct))
            .ToLookup(t => t.Task.RoundId);
        var notificationPending = (await db.Notifications.AsNoTracking()
                .Where(n => n.RecordType == RecordType.PriceList && listIds.Contains(n.RecordId)
                    && (n.SendStatus == SendStatus.Pending || n.SendStatus == SendStatus.Failed))
                .Select(n => n.RecordId).Distinct().ToListAsync(ct)).ToHashSet();

        foreach (var source in sources)
        {
            var list = source.List;
            var round = source.Round;
            using var snapshot = JsonDocument.Parse(round.RecordSnapshot);
            var configured = ContractApprovalRepository.StagesOf(snapshot.RootElement);
            // Rounds opened before price lists joined the shared flow have no legal stage and stay with the old screens.
            if (configured is null || !configured.Contains("LegalStaff"))
            {
                if (requireWorkflow) throw new ReviewFailure(409, "WORKFLOW_SNAPSHOT_MISSING");
                continue;
            }
            var steps = ContractApprovalRepository.StepsOf(tasks[round.RoundId], round, configured);
            var pending = string.Join(" ", new[]
            {
                round.Result == ApprovalResult.Running && steps.Any(s => s.State == "unassigned")
                    ? "Bước hiện tại đang chờ trưởng bộ phận phân công." : null,
                notificationPending.Contains(list.PriceListId) ? "Thông báo đang chờ gửi." : null
            }.Where(part => part is not null));
            result[list.PriceListId] = new(new ReviewDocument(list.PriceListId, $"Bảng giá {list.PriceListCode} · {source.Title}", source.CustomerName,
                source.FullName, source.Code, 0, Status(list.Status), list.Version, round.RoundId, round.RoundNo, round.RecordVersion,
                ContractApprovalRepository.Result(round.Result), round.SubmittedAt, steps, "", "", [], pending.Length == 0 ? null : pending,
                "", list.EffectiveFrom, list.EffectiveTo, null, list.PriceListCode, source.SubmittedByName, list.UpdatedAt, "price", null,
                ContractApprovalRepository.PriceListsOf(snapshot.RootElement)), list.OwnerId);
        }
        return result;
    }

    /// <summary>Takes the locks of a price list in the order the price approval flow uses; false when no such list exists.</summary>
    public static async Task<bool> LockAsync(QtkdDbContext db, Guid id, CancellationToken ct)
    {
        var contractId = await db.Set<PriceList>().Where(p => p.PriceListId == id).Select(p => (Guid?)p.ContractId).SingleOrDefaultAsync(ct);
        if (contractId is null) return false;
        await db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, true, ct);
        await db.Database.AdvisoryLockAsync("price-draft:" + contractId, ct);
        await db.Database.AdvisoryLockAsync("price-applied:" + contractId, ct);
        await db.Contracts.Where(c => c.ContractId == contractId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        await db.Database.AdvisoryLockAsync("price-list:" + id, ct);
        return (await db.Set<PriceList>().Where(p => p.PriceListId == id).Select(p => p.PriceListId).ForUpdate().ToListAsync(ct)).Count != 0;
    }

    /// <summary>The list follows its round: under review while it runs, then the round's outcome.</summary>
    public static async Task FollowAsync(QtkdDbContext db, ReviewDocument next, DateTime now, CancellationToken ct)
    {
        var target = next.Status switch
        {
            "approved" => PriceListStatus.Approved, "revision-requested" => PriceListStatus.RevisionRequested,
            "rejected" => PriceListStatus.Rejected, _ => PriceListStatus.UnderReview
        };
        var approving = target == PriceListStatus.Approved;
        if (await db.Set<PriceList>().Where(p => p.PriceListId == next.Id && p.Version == next.Version)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, target)
                .SetProperty(p => p.ApprovedAt, p => approving ? now : p.ApprovedAt), ct) != 1)
            throw new ReviewFailure(409, "VERSION_MISMATCH");
    }

    private static string Status(PriceListStatus value) => value switch
    {
        PriceListStatus.Submitted => "submitted", PriceListStatus.UnderReview => "under-review",
        PriceListStatus.RevisionRequested => "revision-requested", PriceListStatus.Rejected => "rejected",
        PriceListStatus.Cancelled => "cancelled", PriceListStatus.Draft => "draft", _ => "approved"
    };
}
