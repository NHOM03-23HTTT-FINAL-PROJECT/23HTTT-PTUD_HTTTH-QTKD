using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

/// <summary>UC-CUS-06 tab Hợp đồng: a customer's contracts, limited to the actor's contract scope.</summary>
public partial class ContractRepository
{
    private const string SigningStep = "Ký hợp đồng";

    public async Task<IReadOnlyList<CustomerContractRecord>> CustomerContractsAsync(Actor actor, string customerCode, CancellationToken ct)
    {
        var contracts = await (
            from k in Scoped(actor)
            join cu in db.Set<Customer>().AsNoTracking() on k.CustomerId equals cu.CustomerId
            where cu.CustomerCode == customerCode
            orderby k.StartDate descending, k.ContractCode descending
            select new { k.ContractId, k.ContractCode, k.Title, k.StartDate, k.EndDate, k.Status, k.ContractType })
            .ToListAsync(ct);
        if (contracts.Count == 0) return [];
        var ids = contracts.Select(c => c.ContractId).ToArray();

        var services = (await (
                from i in Items.Where(i => ids.Contains(i.ContractId))
                join s in Services on i.ServiceId equals s.ServiceId
                select new { i.ContractId, s.ServiceName }).ToListAsync(ct))
            .GroupBy(x => x.ContractId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ServiceName).Distinct().Order(StringComparer.Ordinal).ToArray());

        // Current step of a running round: its first step that is not finished yet (it may still wait for assignment).
        var steps = (await (
                from r in db.Set<ApprovalRound>().AsNoTracking()
                join s in db.Set<ApprovalStep>().AsNoTracking() on r.RoundId equals s.RoundId
                where r.ContractId != null && ids.Contains(r.ContractId.Value) && r.Result == ApprovalResult.Running
                    && s.StepStatus != ApprovalStepStatus.Completed && s.StepStatus != ApprovalStepStatus.Skipped
                select new { ContractId = r.ContractId!.Value, s.StepOrder, s.StepName }).ToListAsync(ct))
            .GroupBy(x => x.ContractId).ToDictionary(g => g.Key, g => g.MinBy(x => x.StepOrder)!.StepName);

        var signed = (await db.Set<SigningSession>().AsNoTracking()
                .Where(s => s.ContractId != null && ids.Contains(s.ContractId.Value) && s.Status == SigningStatus.Succeeded)
                .Select(s => new { ContractId = s.ContractId!.Value, At = s.ResultAt ?? s.CompanySignedAt ?? s.CustomerSignedAt })
                .ToListAsync(ct))
            .Where(s => s.At is not null)
            .GroupBy(s => s.ContractId).ToDictionary(g => g.Key, g => DateOnly.FromDateTime(g.Max(s => s.At!.Value)));

        var appendices = (await db.Contracts.AsNoTracking()
                .Where(a => a.DocumentType == ContractDocumentType.Appendix && a.ParentContractId != null
                    && ids.Contains(a.ParentContractId.Value) && a.Status != ContractStatus.Cancelled)
                .Select(a => new { Parent = a.ParentContractId!.Value, a.ContractCode, a.Title, a.StartDate })
                .ToListAsync(ct))
            .GroupBy(a => a.Parent)
            .ToDictionary(g => g.Key, g =>
            {
                var latest = g.OrderByDescending(a => a.StartDate).ThenByDescending(a => a.ContractCode, StringComparer.Ordinal).First();
                return g.Count() == 1 ? $"{latest.ContractCode} · {latest.Title}" : $"{g.Count()} phụ lục · mới nhất {latest.ContractCode}";
            });

        return contracts.Select(c =>
        {
            var state = c.Status switch
            {
                ContractStatus.Signed or ContractStatus.Active or ContractStatus.Expired => "signed",
                ContractStatus.Submitted or ContractStatus.UnderReview or ContractStatus.Approved => "pending",
                ContractStatus.Cancelled => "cancelled",
                _ => "draft",
            };
            var pendingStep = state != "pending" ? null
                : steps.GetValueOrDefault(c.ContractId) ?? (c.Status == ContractStatus.Approved ? SigningStep : null);
            var serviceNames = services.GetValueOrDefault(c.ContractId) ?? [];
            return new CustomerContractRecord(c.ContractCode, string.Join(", ", serviceNames), c.Title,
                c.StartDate, c.EndDate, state, pendingStep, signed.TryGetValue(c.ContractId, out var at) ? at : null,
                appendices.GetValueOrDefault(c.ContractId), null) { ContractType = c.ContractType, Services = serviceNames };
        }).ToList();
    }
}
