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
        var rows = await AppendixEffectivityQuery.Read(db).Where(row => row.Contract.ParentContractId == parentId).ToListAsync(ct);
        return rows.Select(ToEffect).ToList();
    }

    private static AppendixEffect ToEffect(AppendixEffectivityQuery.Row r) =>
        new(r.Contract.ContractId, r.Contract.ContractCode, r.Contract.Status.ToString(),
            r.Details.EffectiveFrom, r.Details.ApplicableUntil, r.Details.OriginalEndDate, r.Details.NewContractEndDate,
            (JsonSerializer.Deserialize<AppendixServiceChange[]>(r.Details.ServiceChanges, Json) ?? [])
                .Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, s.Operation)).ToArray(),
            r.Details.TermsBefore, r.Details.TermsAfter, r.Details.OtherName, r.Details.OtherBefore, r.Details.OtherAfter, r.Signed);

    public async Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct)
    {
        var parent = await Parent(parentId, ct);
        return await End(parentId, parent.EndDate, await Effects(parentId, ct), at, ct);
    }

    public async Task<IReadOnlyDictionary<(Guid ParentId, DateOnly At), DateOnly>> EffectiveEndsAsync(
        IReadOnlyCollection<(Guid ParentId, DateOnly At)> keys, CancellationToken ct)
    {
        var ids = keys.Select(k => k.ParentId).Distinct().ToList();
        var parents = await db.Contracts.AsNoTracking()
            .Where(c => ids.Contains(c.ContractId) && c.DocumentType == ContractDocumentType.Contract)
            .Select(c => new
            {
                c.ContractId, c.EndDate,
                Terminated = SignedTerminations().Where(exit => exit.ContractId == c.ContractId).Select(exit => (DateOnly?)exit.EffectiveOn).SingleOrDefault(),
            }).ToDictionaryAsync(c => c.ContractId, ct);
        if (parents.Count != ids.Count) throw new BusinessException("PARENT_NOT_FOUND", 404);
        var effects = (await AppendixEffectivityQuery.Read(db)
                .Where(row => row.Contract.ParentContractId != null && ids.Contains(row.Contract.ParentContractId.Value)).ToListAsync(ct))
            .ToLookup(row => row.Contract.ParentContractId!.Value, ToEffect);
        return keys.Distinct().ToDictionary(k => k, k =>
            Cut(ContractEffectivity.End(parents[k.ParentId].EndDate, effects[k.ParentId].ToList(), k.At), parents[k.ParentId].Terminated));
    }

    /// <summary>Effective end, cut short by a signed termination record.</summary>
    internal async Task<DateOnly> End(Guid parentId, DateOnly originalEnd, IReadOnlyList<AppendixEffect> effects, DateOnly at, CancellationToken ct) =>
        Cut(ContractEffectivity.End(originalEnd, effects, at), await TerminatedOn(parentId, ct));

    private static DateOnly Cut(DateOnly end, DateOnly? terminated) => terminated is DateOnly day && day < end ? day : end;

    internal Task<DateOnly?> TerminatedOn(Guid parentId, CancellationToken ct) =>
        SignedTerminations().Where(exit => exit.ContractId == parentId).Select(exit => (DateOnly?)exit.EffectiveOn).SingleOrDefaultAsync(ct);

    private IQueryable<ContractExitCase> SignedTerminations() =>
        from exit in db.Set<ContractExitCase>()
        join document in db.Contracts on exit.DocumentId equals (Guid?)document.ContractId
        where exit.Kind == "termination" && document.Status == ContractStatus.Signed
        select exit;

    public async Task<DateOnly> ResolveAppendixEndAsync(Guid parentId, string status, DateOnly from, DateOnly? until, CancellationToken ct)
    {
        if (until is DateOnly explicitEnd) return explicitEnd;
        var today = ContractCalendar.Today(clock);
        var at = from > today ? from : today;
        var parent = await Parent(parentId, ct);
        var effects = await Effects(parentId, ct);
        return status is "Draft" or "RevisionRequested" or "Submitted" or "UnderReview" or "Approved" or "Signing"
            ? ContractEffectivity.PlannedEnd(parent.EndDate, effects, at)
            : ContractEffectivity.End(parent.EndDate, effects, at);
    }

    public async Task<IReadOnlyList<DateOnly>> ResolveAppendixEndsAsync(
        IReadOnlyList<(Guid ParentId, string Status, DateOnly From, DateOnly? Until)> items, CancellationToken ct)
    {
        var ids = items.Where(i => i.Until is null).Select(i => i.ParentId).Distinct().ToList();
        if (ids.Count == 0) return items.Select(i => i.Until!.Value).ToList();
        var ends = await db.Contracts.AsNoTracking().Where(c => ids.Contains(c.ContractId) && c.DocumentType == ContractDocumentType.Contract)
            .ToDictionaryAsync(c => c.ContractId, c => c.EndDate, ct);
        if (ends.Count != ids.Count) throw new BusinessException("PARENT_NOT_FOUND", 404);
        var effects = (await AppendixEffectivityQuery.Read(db)
                .Where(row => row.Contract.ParentContractId != null && ids.Contains(row.Contract.ParentContractId.Value)).ToListAsync(ct))
            .ToLookup(row => row.Contract.ParentContractId!.Value, ToEffect);
        var today = ContractCalendar.Today(clock);
        return items.Select(i =>
        {
            if (i.Until is DateOnly explicitEnd) return explicitEnd;
            var at = i.From > today ? i.From : today;
            var parentEffects = effects[i.ParentId].ToList();
            return i.Status is "Draft" or "RevisionRequested" or "Submitted" or "UnderReview" or "Approved" or "Signing"
                ? ContractEffectivity.PlannedEnd(ends[i.ParentId], parentEffects, at)
                : ContractEffectivity.End(ends[i.ParentId], parentEffects, at);
        }).ToList();
    }

    public async Task RequireLiveParentAsync(Guid parentId, CancellationToken ct)
    {
        var parent = await Parent(parentId, ct);
        var today = ContractCalendar.Today(clock);
        if (parent.Status is ContractStatus.Cancelled or ContractStatus.Expired or ContractStatus.Terminated ||
            today > await End(parentId, parent.EndDate, await Effects(parentId, ct), today, ct))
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
        if (document.Status is ContractStatus.Cancelled or ContractStatus.Expired or ContractStatus.Terminated)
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
        var others = effects.Where(a => a.Id != documentId && a.IsSigned).ToArray();
        if (current.NewEnd.HasValue && current.ExtensionBaseEnd != ContractEffectivity.End(parent.EndDate, others, current.From))
            throw new BusinessException("EXTENSION_BASE_NOT_SIGNED", 409);
        ContractEffectivity.CheckExtension(parent.EndDate, others, current);
        // Only this candidate and extensions already signed may cover the window to be signed.
        // Previewing the candidate as signed lets its own extension contribute to its proposed dates.
        var proposed = others.Append(current with { HasSignature = true }).ToArray();
        if (!WindowCovered(parent, current, at => ContractEffectivity.End(parent.EndDate, proposed, at)))
            throw new BusinessException("APPENDIX_DATES_OUTSIDE_CONTRACT", 409);
        if (current.Services.Count > 0)
            ContractEffectivity.CheckServiceWindows(await OriginalServiceKeys(parent.ContractId, ct),
                others, current, ContractEffectivity.End(parent.EndDate, proposed, DateOnly.MaxValue));
    }

    public async Task<DateOnly> ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct)
    {
        var parent = await Parent(parentId, ct);
        await RequireLiveParentAsync(parentId, ct);
        var effects = await Effects(parentId, ct);
        var all = effects.Where(a => a.Id != excludingAppendixId).ToArray();
        var from = Parse(draft.EffectiveFrom);
        var until = string.IsNullOrEmpty(draft.ApplicableUntil) ? (DateOnly?)null : Parse(draft.ApplicableUntil);
        var extending = draft.AdjustmentTypes.Contains("extension");
        var candidate = new AppendixEffect(excludingAppendixId ?? Guid.NewGuid(), "new", "Draft", from, until,
            extending ? Parse(draft.ExtensionBaseEndDate!) : null,
            extending ? Parse(draft.NewContractEndDate!) : null,
            draft.ServiceChanges.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, s.Operation)).ToArray());
        ContractEffectivity.CheckExtension(parent.EndDate, all, candidate);
        var proposed = all.Append(candidate).ToArray();
        DateOnly PlannedEnd(DateOnly at) => ContractEffectivity.PlannedEnd(parent.EndDate, proposed, at);
        if (candidate.NewEnd is not null && candidate.ExtensionBaseEnd != ContractEffectivity.PlannedEnd(parent.EndDate, all, from))
            throw new BusinessException("EXTENSION_BASE_CHANGED", 409);
        if (!WindowCovered(parent, candidate, PlannedEnd))
            throw new BusinessException("APPENDIX_DATES_OUTSIDE_CONTRACT", 422);

        var old = effects.SingleOrDefault(a => a.Id == excludingAppendixId);
        if (old?.NewEnd is not null)
            CheckDateDependents(parent, effects, proposed, all, old);

        var removedKeys = old?.Services.Where(c => !candidate.Services.Any(n => n.Key == c.Key)).Select(c => c.Key).ToHashSet() ?? [];
        if (candidate.Services.Count > 0 || removedKeys.Count > 0)
        {
            var original = await OriginalServiceKeys(parentId, ct);
            await CheckCurrentServicePairs(parent, candidate, all, original, ct);
            var reservedEnd = PlannedEnd(DateOnly.MaxValue);
            ContractEffectivity.CheckServiceWindows(original, all, candidate, reservedEnd);
            foreach (var dependent in all.Where(a => a.Reserves && a.Services.Any(s => removedKeys.Contains(s.Key))))
                ContractEffectivity.CheckServiceWindows(original, proposed.Where(a => a.Id != dependent.Id).ToArray(), dependent, reservedEnd);
        }
        return until ?? PlannedEnd(from);
    }

    public async Task ValidateRemovalAsync(Guid appendixId, CancellationToken ct)
    {
        var document = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == appendixId, ct);
        var effects = await Effects(document.ParentContractId!.Value, ct);
        var current = effects.Single(a => a.Id == appendixId);
        var others = effects.Where(a => a.Id != appendixId).ToArray();
        var parent = await Parent(document.ParentContractId.Value, ct);
        if (current.NewEnd is not null)
            CheckDateDependents(parent, effects, others, others, current);

        if (current.Services.Count == 0) return;
        var original = await OriginalServiceKeys(parent.ContractId, ct);
        var reservedEnd = ContractEffectivity.PlannedEnd(parent.EndDate, others, DateOnly.MaxValue);
        foreach (var dependent in others.Where(a => a.Reserves && a.Services.Any(s => current.Services.Any(c => c.Key == s.Key))))
            ContractEffectivity.CheckServiceWindows(original, others.Where(a => a.Id != dependent.Id).ToArray(), dependent, reservedEnd);
    }

    private static bool WindowCovered(Contract parent, AppendixEffect appendix, Func<DateOnly, DateOnly> parentEnd) =>
        appendix.From >= parent.StartDate && appendix.From <= parentEnd(appendix.From) &&
        (appendix.Until is not DateOnly until || until >= appendix.From && until <= parentEnd(until));

    private static void CheckDateDependents(Contract parent, IReadOnlyList<AppendixEffect> before,
        IReadOnlyList<AppendixEffect> after, IEnumerable<AppendixEffect> others, AppendixEffect old)
    {
        var oldEnd = old.NewEnd!.Value;
        foreach (var dependent in others.Where(a => a.Reserves))
        {
            var chainBroken = dependent.ExtensionBaseEnd == oldEnd &&
                ContractEffectivity.PlannedEnd(parent.EndDate, after.Where(a => a.Id != dependent.Id), dependent.From) != oldEnd;
            var windowBroken = WindowCovered(parent, dependent, at => ContractEffectivity.PlannedEnd(parent.EndDate, before, at)) &&
                !WindowCovered(parent, dependent, at => ContractEffectivity.PlannedEnd(parent.EndDate, after, at));
            if (chainBroken || windowBroken)
                throw new BusinessException("APPENDIX_HAS_DEPENDENTS", 409, new { appendixCode = dependent.Code });
        }
    }

    private async Task CheckCurrentServicePairs(Contract parent, AppendixEffect candidate, IEnumerable<AppendixEffect> other,
        IReadOnlyList<string> original, CancellationToken ct)
    {
        if (candidate.Services.Count == 0) return;
        var signedEnd = ContractEffectivity.End(parent.EndDate, other, candidate.From);
        var applicable = candidate.From <= signedEnd && await HasSignatureAsync(parent.ContractId, parent.Status.ToString(), ct)
            ? ContractEffectivity.Applicable(other, candidate.From, signedEnd) : [];
        var current = ContractEffectivity.Services(original, applicable);
        foreach (var change in candidate.Services)
            if ((change.Operation == "add") == current.Contains(change.Key))
                throw new BusinessException("SERVICE_CHANGE_CONFLICT", 409,
                    new { change.ServiceCode, change.AreaCode, date = candidate.From });
    }

    internal async Task<bool> HasSignatureAsync(Guid id, string status, CancellationToken ct) =>
        status is "Signed" or "Active" || await db.Set<SigningSession>().AsNoTracking()
            .AnyAsync(s => s.ContractId == id && s.Status == SigningStatus.Succeeded, ct) ||
            await db.Set<AuditLog>().AsNoTracking().AnyAsync(a => a.EntityType == "Contract" && a.EntityId == id && a.Action == "CONTRACT_EXPIRED" &&
                (a.StatusBefore == "Signed" || a.StatusBefore == "Active"), ct);

    private async Task<IReadOnlyList<string>> OriginalServiceKeys(Guid parentId, CancellationToken ct)
    {
        var original = await (from i in db.Set<ContractItem>().AsNoTracking()
                              join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                              from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                              where i.ContractId == parentId
                              select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        return original.Select(s => new ServiceAdjustment(s.ServiceCode, s.AreaCode, "add").Key).ToArray();
    }

    private static DateOnly Parse(string date) => DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
