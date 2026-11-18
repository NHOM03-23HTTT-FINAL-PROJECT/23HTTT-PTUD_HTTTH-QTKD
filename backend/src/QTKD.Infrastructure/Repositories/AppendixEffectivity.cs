using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Repositories;

public sealed class AppendixEffectivity(QtkdDbContext db, TimeProvider clock) : IAppendixEffectivity
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal async Task<List<AppendixEffect>> Effects(Guid parentId, CancellationToken ct)
    {
        var rows = await (from c in db.Contracts.AsNoTracking()
                          join d in db.Set<AppendixDetails>().AsNoTracking() on c.ContractId equals d.ContractId
                          where c.ParentContractId == parentId && c.DocumentType == ContractDocumentType.Appendix
                          select new { c, d, Signed = c.Status == ContractStatus.Signed || c.Status == ContractStatus.Active ||
                              db.Set<SigningSession>().Any(s => s.ContractId == c.ContractId && s.Status == SigningStatus.Succeeded) ||
                              db.Set<AuditLog>().Any(a => a.EntityId == c.ContractId && a.Action == "CONTRACT_EXPIRED" &&
                                  (a.StatusBefore == "Signed" || a.StatusBefore == "Active")) }).ToListAsync(ct);
        return rows.Select(r => new AppendixEffect(r.c.ContractId, r.c.ContractCode, r.c.Status.ToString(),
            r.d.EffectiveFrom, r.d.ApplicableUntil, r.d.OriginalEndDate, r.d.NewContractEndDate,
            (JsonSerializer.Deserialize<AppendixServiceChange[]>(r.d.ServiceChanges, Json) ?? [])
                .Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, s.Operation)).ToArray(),
            r.d.TermsBefore, r.d.TermsAfter, r.d.OtherName, r.d.OtherBefore, r.d.OtherAfter, r.Signed)).ToList();
    }

    public async Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct)
    {
        var parent = await Parent(parentId, ct);
        return ContractEffectivity.End(parent.EndDate, await Effects(parentId, ct), at);
    }

    public async Task RequireLiveParentAsync(Guid parentId, CancellationToken ct)
    {
        var parent = await Parent(parentId, ct);
        if (parent.Status is ContractStatus.Cancelled or ContractStatus.Expired ||
            ContractCalendar.Today(clock) > await EffectiveEndAsync(parentId, ContractCalendar.Today(clock), ct))
            throw new BusinessException("CONTRACT_LIFECYCLE_ENDED", 409);
    }

    private async Task<Contract> Parent(Guid id, CancellationToken ct) =>
        await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.ContractId == id && c.DocumentType == ContractDocumentType.Contract, ct)
            ?? throw new BusinessException("PARENT_NOT_FOUND", 404);

    public async Task RequireLiveDocumentAsync(Guid documentId, CancellationToken ct)
    {
        var document = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.ContractId == documentId, ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        await RequireLiveParentAsync(document.ParentContractId ?? documentId, ct);
        if (document.Status is ContractStatus.Cancelled or ContractStatus.Expired)
            throw new BusinessException("CONTRACT_LIFECYCLE_ENDED", 409);
        if (document.DocumentType == ContractDocumentType.Appendix)
        {
            var detail = await db.Set<AppendixDetails>().AsNoTracking().SingleOrDefaultAsync(d => d.ContractId == documentId, ct)
                ?? throw new BusinessException("APPENDIX_DETAILS_UNAVAILABLE", 409);
            var today = ContractCalendar.Today(clock);
            var end = detail.ApplicableUntil ?? await EffectiveEndAsync(document.ParentContractId!.Value, today, ct);
            if (today > end) throw new BusinessException("APPENDIX_LIFECYCLE_ENDED", 409);
        }
    }

    public async Task ValidateSigningAsync(Guid documentId, CancellationToken ct)
    {
        await RequireLiveDocumentAsync(documentId, ct);
        var document = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == documentId, ct);
        if (document.DocumentType != ContractDocumentType.Appendix) return;
        var parent = await Parent(document.ParentContractId!.Value, ct);
        var effects = await Effects(parent.ContractId, ct);
        var current = effects.SingleOrDefault(a => a.Id == documentId)
            ?? throw new BusinessException("APPENDIX_DETAILS_UNAVAILABLE", 409);
        var others = effects.Where(a => a.Id != documentId && a.IsSigned).ToList();
        if (current.NewEnd.HasValue && current.ExtensionBaseEnd != ContractEffectivity.End(parent.EndDate, others, current.From))
            throw new BusinessException("EXTENSION_BASE_NOT_SIGNED", 409);
        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                              from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == parent.ContractId
                              select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        ContractEffectivity.CheckServiceWindows(original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key),
            others, current with { Status = "Draft" }, ContractEffectivity.End(parent.EndDate, others, current.From));
    }

    public async Task ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct)
    {
        await RequireLiveParentAsync(parentId, ct);
        var parent = await Parent(parentId, ct);
        var all = (await Effects(parentId, ct)).Where(a => a.Id != excludingAppendixId).ToList();
        var from = Parse(draft.EffectiveFrom);
        var until = string.IsNullOrEmpty(draft.ApplicableUntil) ? (DateOnly?)null : Parse(draft.ApplicableUntil);
        var extending = draft.AdjustmentTypes.Contains("extension");
        var candidate = new AppendixEffect(excludingAppendixId ?? Guid.NewGuid(), "new", "Draft", from, until,
            extending ? Parse(draft.ExtensionBaseEndDate!) : null,
            extending ? Parse(draft.NewContractEndDate!) : null,
            draft.ServiceChanges.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, s.Operation)).ToArray());
        ContractEffectivity.CheckExtension(parent.EndDate, all, candidate);
        var reservedEnd = all.Where(a => a.Reserves && a.NewEnd.HasValue).Select(a => a.NewEnd!.Value)
            .Append(parent.EndDate).Append(candidate.NewEnd ?? parent.EndDate).Max();
        if (from < parent.StartDate || from > reservedEnd || until > reservedEnd)
            throw new BusinessException("APPENDIX_DATES_OUTSIDE_CONTRACT", 422);

        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                              from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == parentId
                              select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        // Changing an earlier reservation must not invalidate later service changes either.
        var old = excludingAppendixId is Guid id ? (await Effects(parentId, ct)).SingleOrDefault(a => a.Id == id) : null;
        if (old?.NewEnd is DateOnly oldEnd && oldEnd != candidate.NewEnd && all.Any(a => a.Reserves && a.ExtensionBaseEnd == oldEnd))
            throw new BusinessException("APPENDIX_HAS_DEPENDENTS", 409);
        var probe = candidate with { Services = candidate.Services };
        ContractEffectivity.CheckServiceWindows(original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key), all, probe, reservedEnd);
        if (old is not null)
        {
            // Also validate keys removed from the edited appendix against dependent reservations.
            var removedKeys = old.Services.Where(c => !candidate.Services.Any(n => n.Key == c.Key)).ToArray();
            foreach (var key in removedKeys)
            {
                var dependents = all.Where(a => a.Services.Any(s => s.Key == key.Key)).ToList();
                foreach (var dependent in dependents)
                    ContractEffectivity.CheckServiceWindows(original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key),
                        all.Where(a => a.Id != dependent.Id).Append(candidate).ToList(), dependent, reservedEnd);
            }
        }
    }

    public async Task ValidateRemovalAsync(Guid appendixId, CancellationToken ct)
    {
        var document = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == appendixId, ct);
        var effects = await Effects(document.ParentContractId!.Value, ct);
        var current = effects.Single(a => a.Id == appendixId);
        var others = effects.Where(a => a.Id != appendixId).ToList();
        if (current.NewEnd is DateOnly end && others.Any(a => a.Reserves && a.ExtensionBaseEnd == end))
            throw new BusinessException("APPENDIX_HAS_DEPENDENTS", 409);
        // Reuse the update checks, but remove all of this draft's effects before evaluating dependent reservations.
        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                              from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == document.ParentContractId
                              select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        var parent = await Parent(document.ParentContractId.Value, ct);
        foreach (var dependent in others.Where(a => a.Reserves && a.Services.Any(s => current.Services.Any(c => c.Key == s.Key))))
            ContractEffectivity.CheckServiceWindows(original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key),
                others.Where(a => a.Id != dependent.Id).ToList(), dependent, parent.EndDate);
    }

    private static DateOnly Parse(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
