using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Pricing;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Submission checks and writes: pending cancellation, inactive areas, sales reviewer, first approval round, notice and audit.</summary>
public partial class ContractRepository
{
    public Task<bool> HasPriceListAsync(Guid contractId, CancellationToken ct) => LivePriceLists(contractId).AnyAsync(ct);

    public async Task<IReadOnlyList<string>> UnconfirmedPriceListsAsync(Guid contractId, CancellationToken ct)
    {
        var lists = await LivePriceLists(contractId).OrderBy(p => p.PriceListCode)
            .Select(p => new { p.PriceListId, p.PriceListCode, p.Version }).ToListAsync(ct);
        var activity = await new PriceListRepository(db, clock ?? TimeProvider.System).ActivityAsync(lists.Select(p => p.PriceListId).ToList(), ct);
        return lists.Where(p => PriceConfirmation.Compute(p.Version,
                activity.Sends.Where(s => s.PriceListId == p.PriceListId),
                activity.Responses.Where(r => r.PriceListId == p.PriceListId)) != ConfirmationState.Agreed)
            .Select(p => p.PriceListCode).ToList();
    }

    private IQueryable<PriceList> LivePriceLists(Guid contractId) =>
        ContractPriceBundle.Of(db, contractId).AsNoTracking().Where(price =>
            price.Status != PriceListStatus.Cancelled && price.Status != PriceListStatus.Rejected &&
            price.Status != PriceListStatus.Expired && price.Status != PriceListStatus.Superseded);

    public Task<bool> HasPendingCancellationAsync(Guid contractId, CancellationToken ct) =>
        CancellationRequests.AnyAsync(r => r.ContractId == contractId && (r.Status == "pending-sales" || r.Status == "pending-board"), ct);

    public async Task<IReadOnlyList<string>> InactiveAreaItemsAsync(Guid contractId, CancellationToken ct)
    {
        var items = await (
            from ci in Items.Where(ci => ci.ContractId == contractId)
            from s in Services.Where(s => s.ServiceId == ci.ServiceId)
            from a in Areas.Where(a => a.AreaId == ci.AreaId)
            orderby ci.ItemId
            select new { Label = s.ServiceName + " · " + a.AreaCode, a.AreaId })
            .ToListAsync(ct);

        // Load each item's area and all of its ancestors, one level per query.
        var areas = new Dictionary<Guid, (Guid? Parent, AreaStatus Status)>();
        var next = items.Select(i => i.AreaId).Distinct().ToList();
        while (next.Count > 0)
        {
            var level = await Areas.Where(a => next.Contains(a.AreaId))
                .Select(a => new { a.AreaId, a.ParentAreaId, a.Status })
                .ToListAsync(ct);
            foreach (var a in level)
            {
                areas[a.AreaId] = (a.ParentAreaId, a.Status);
            }

            next = level.Where(a => a.ParentAreaId is Guid p && !areas.ContainsKey(p))
                .Select(a => a.ParentAreaId!.Value).Distinct().ToList();
        }

        // An area is unusable when it or any ancestor is no longer Active.
        bool Unusable(Guid areaId)
        {
            var seen = new HashSet<Guid>();
            for (Guid? current = areaId; current is Guid id && seen.Add(id) && areas.TryGetValue(id, out var area); current = area.Parent)
            {
                if (area.Status != AreaStatus.Active)
                {
                    return true;
                }
            }

            return false;
        }

        return items.Where(i => Unusable(i.AreaId)).Select(i => i.Label).ToList();
    }

    public Task<SalesReviewer?> FindSalesReviewerAsync(Guid contractId, CancellationToken ct) =>
        (from c in db.Contracts.AsNoTracking().Where(c => c.ContractId == contractId)
         from o in Users.Where(o => o.UserId == c.OwnerId)
         from d in db.Set<Department>().AsNoTracking().Where(d => d.DepartmentId == (c.OwningDepartmentId ?? o.DepartmentId))
         from m in Users.Where(m => m.UserId == d.ManagerId)
         from p in db.Set<RolePermission>().AsNoTracking().Where(p => p.Role == m.Role && p.PermissionCode == "approvals.approve")
         where m.Role == UserRole.SalesManager && m.Status == UserStatus.Active && !m.MustChangePassword && m.UserId != c.OwnerId
         select new SalesReviewer(m.UserId, m.FullName))
        .FirstOrDefaultAsync(ct);

    public async Task<bool> TryMarkSubmittedAsync(Guid contractId, string status, int version, CancellationToken ct)
    {
        var from = Enum.Parse<ContractStatus>(status);
        return await db.Contracts
            .Where(c => c.ContractId == contractId && c.Status == from && c.Version == version)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, ContractStatus.Submitted), ct) == 1;
    }

    public async Task<int> StartRoundAsync(Guid contractId, Guid submittedBy, Guid reviewerId, CancellationToken ct)
    {
        var contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == contractId, ct);
        if (contract.DocumentType == ContractDocumentType.Contract && await ContractPriceBundle.ValueAsync(db, contractId, ct) is decimal priced)
        {
            contract.ContractValue = priced;
            await db.Contracts.Where(c => c.ContractId == contractId).ExecuteUpdateAsync(s => s.SetProperty(c => c.ContractValue, priced), ct);
        }
        var items = await Items.Where(i => i.ContractId == contractId).OrderBy(i => i.ItemId).ToListAsync(ct);
        var no = (await Rounds.Where(r => r.ContractId == contractId).MaxAsync(r => (int?)r.RoundNo, ct) ?? 0) + 1;

        // The snapshot pins the submitted content; the approval module reads workflow.stages from it.
        var snapshot = new JsonObject
        {
            ["contractId"] = contract.ContractId.ToString(),
            ["code"] = contract.ContractCode,
            ["title"] = contract.Title,
            ["customer"] = JsonNode.Parse(contract.CustomerSnapshot),
            ["contractValue"] = contract.ContractValue,
            ["version"] = contract.Version,
            ["documentType"] = contract.DocumentType.ToString(),
            ["parentContractId"] = contract.ParentContractId?.ToString(),
            ["content"] = contract.Content,
            ["paymentTerms"] = contract.PaymentTerms,
            ["startDate"] = contract.StartDate.ToString("yyyy-MM-dd"),
            ["endDate"] = contract.EndDate.ToString("yyyy-MM-dd"),
            ["items"] = new JsonArray(items.Select(i => (JsonNode)new JsonObject
            {
                ["item_id"] = i.ItemId.ToString(),
                ["contract_id"] = i.ContractId.ToString(),
                ["service_id"] = i.ServiceId.ToString(),
                ["area_id"] = i.AreaId?.ToString(),
                ["area_name_snapshot"] = i.AreaNameSnapshot
            }).ToArray()),
            ["workflow"] = new JsonObject
            {
                ["version"] = 1,
                ["stages"] = new JsonArray(BoardApprovalPolicy.ReviewStages(contract.ContractValue).Select(s => (JsonNode)s).ToArray())
            }
        };
        if (contract.DocumentType is ContractDocumentType.Contract or ContractDocumentType.Appendix)
            snapshot["priceLists"] = await ContractPriceBundle.SubmitAsync(db, contractId, ct);

        var roundId = Guid.NewGuid();
        db.Add(new ApprovalRound
        {
            RoundId = roundId,
            RecordType = DocumentRecordType.Contract,
            ContractId = contractId,
            RecordVersion = contract.Version,
            RoundNo = no,
            SubmittedBy = submittedBy,
            RecordSnapshot = snapshot.ToJsonString()
        });

        // Legal waits for assignment; each Board stage gets its approver when the step before it is approved.
        db.AddRange(
            new ApprovalStep { RoundId = roundId, StepName = "Rà soát kinh doanh", StepOrder = 1, AssigneeId = reviewerId, AssignedAt = DateTime.UtcNow, StepStatus = ApprovalStepStatus.Pending },
            new ApprovalStep { RoundId = roundId, StepName = "Rà soát pháp lý", StepOrder = 2, StepStatus = ApprovalStepStatus.NotStarted });
        db.AddRange(BoardApprovalPolicy.ResolveStages(contract.ContractValue).Select((_, i) => new ApprovalStep
            { RoundId = roundId, StepName = "Phê duyệt", StepOrder = 3 + i, StepStatus = ApprovalStepStatus.NotStarted }));
        await db.SaveChangesAsync(ct);
        return no;
    }

    public async Task NotifyAsync(Guid recipientId, Guid contractId, string content, CancellationToken ct)
    {
        db.Notifications.Add(new Notification { RecipientId = recipientId, RecordType = RecordType.Contract, RecordId = contractId, Content = content });
        await db.SaveChangesAsync(ct);
    }

    public async Task AuditAsync(Guid contractId, string action, Guid actorId, string? beforeStatus, string afterStatus,
        JsonObject? before, JsonObject after, string? note, CancellationToken ct)
    {
        db.Add(new AuditLog
        {
            EntityType = "Contract",
            EntityId = contractId,
            Action = action,
            ActorId = actorId,
            StatusBefore = beforeStatus,
            StatusAfter = afterStatus,
            ValueBefore = before?.ToJsonString(),
            ValueAfter = after.ToJsonString(),
            Note = note,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync(ct);
    }
}
