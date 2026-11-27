namespace QTKD.Domain.Contracts;

public sealed record ServiceAdjustment(string ServiceCode, string? AreaCode, string Operation)
{
    public string Key => ServiceCode + "\u001f" + (AreaCode ?? "");
}

public sealed record AppendixEffect(
    Guid Id, string Code, string Status, DateOnly From, DateOnly? Until,
    DateOnly? ExtensionBaseEnd, DateOnly? NewEnd, IReadOnlyList<ServiceAdjustment> Services,
    string? TermsBefore = null, string? TermsAfter = null,
    string? OtherName = null, string? OtherBefore = null, string? OtherAfter = null, bool? HasSignature = null)
{
    public bool IsSigned => HasSignature ?? (Status is "Signed" or "Active" or "Expired");
    public bool Reserves => Status is not ("Cancelled" or "Rejected" or "Expired");
}

/// <summary>Original content stays immutable. All dates are inclusive business dates.</summary>
public static class ContractEffectivity
{
    public static DateOnly End(DateOnly originalEnd, IEnumerable<AppendixEffect> appendices, DateOnly at) =>
        ExtensionEnd(originalEnd, appendices.Where(a => a.IsSigned), at);

    public static DateOnly PlannedEnd(DateOnly originalEnd, IEnumerable<AppendixEffect> appendices, DateOnly at) =>
        ExtensionEnd(originalEnd, appendices.Where(a => a.IsSigned || a.Reserves), at);

    private static DateOnly ExtensionEnd(DateOnly originalEnd, IEnumerable<AppendixEffect> appendices, DateOnly at)
    {
        var end = originalEnd;
        foreach (var a in appendices.Where(a => a.From <= at && a.NewEnd.HasValue)
                     .OrderBy(a => a.ExtensionBaseEnd).ThenBy(a => a.NewEnd))
        {
            // Each extension must link to the prior reachable end without a gap.
            if (a.ExtensionBaseEnd == end && a.NewEnd > end &&
                (a.Until is null || a.Until >= a.NewEnd)) end = a.NewEnd.Value;
        }
        return end;
    }

    public static IReadOnlyList<AppendixEffect> Applicable(IEnumerable<AppendixEffect> appendices,
        DateOnly at, DateOnly parentEnd) => appendices
        .Where(a => a.IsSigned && a.From <= at && at <= (a.Until ?? parentEnd) && at <= parentEnd)
        .OrderBy(a => a.From).ThenBy(a => a.Id).ToList();

    public static HashSet<string> Services(IEnumerable<string> original, IEnumerable<AppendixEffect> applicable)
    {
        var result = original.ToHashSet(StringComparer.Ordinal);
        foreach (var a in applicable.OrderBy(a => a.From).ThenBy(a => a.Id))
            foreach (var change in a.Services)
                if (change.Operation == "add") result.Add(change.Key);
                else result.Remove(change.Key);
        return result;
    }

    public static void CheckExtension(DateOnly originalEnd, IReadOnlyList<AppendixEffect> reserved,
        AppendixEffect candidate)
    {
        if (candidate.NewEnd is not DateOnly next) return;
        if (candidate.ExtensionBaseEnd is not DateOnly previous || next <= previous || candidate.From > previous ||
            (candidate.Until is DateOnly until && until < next))
            throw new BusinessException("INVALID_EXTENSION", 422);
        if (reserved.Any(a => a.Reserves && a.NewEnd is DateOnly otherEnd && a.ExtensionBaseEnd is DateOnly otherBase &&
                              previous < otherEnd && otherBase < next))
            throw new BusinessException("EXTENSION_OVERLAP", 409);
        var reachable = originalEnd;
        foreach (var a in reserved.Where(a => (a.Reserves || a.IsSigned) && a.NewEnd.HasValue).OrderBy(a => a.ExtensionBaseEnd))
            if (a.ExtensionBaseEnd == reachable) reachable = a.NewEnd!.Value;
        if (previous != reachable) throw new BusinessException("EXTENSION_BASE_CHANGED", 409);
    }

    /// <summary>Validate every interval, including draft reservations and restoration when a change expires.</summary>
    public static void CheckServiceWindows(IEnumerable<string> original, IReadOnlyList<AppendixEffect> reserved,
        AppendixEffect candidate, DateOnly parentEnd)
    {
        var all = reserved.Where(a => a.Reserves || a.IsSigned).Append(candidate).ToList();
        var last = all.Where(a => a.NewEnd.HasValue).Select(a => a.NewEnd!.Value).Append(parentEnd).Max();
        var boundaries = all.Select(a => a.From)
            .Concat(all.Where(a => (a.Until ?? last) < DateOnly.MaxValue).Select(a => (a.Until ?? last).AddDays(1)))
            .Where(d => d <= last).Distinct().Order().ToArray();
        var affected = candidate.Services.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        // Date-only changes on the same pair cannot be ordered within a day. Reject rather than
        // making the result depend on randomly generated document identifiers.
        if (reserved.Any(a => (a.Reserves || a.IsSigned) && a.From == candidate.From &&
            a.Services.Any(s => affected.Contains(s.Key))))
            throw new BusinessException("SERVICE_CHANGE_CONFLICT", 409, new { date = candidate.From });
        foreach (var date in boundaries)
        {
            var present = original.ToHashSet(StringComparer.Ordinal);
            var active = all.Where(a => a.From <= date && date <= (a.Until ?? last)).OrderBy(a => a.From).ThenBy(a => a.Id);
            foreach (var appendix in active)
                foreach (var change in appendix.Services.Where(s => affected.Contains(s.Key)))
                {
                    var had = present.Contains(change.Key);
                    if ((change.Operation == "add" && had) || (change.Operation == "remove" && !had))
                        throw new BusinessException("SERVICE_CHANGE_CONFLICT", 409,
                            new { serviceCode = change.ServiceCode, areaCode = change.AreaCode, date, appendixCode = appendix.Code });
                    if (change.Operation == "add") present.Add(change.Key); else present.Remove(change.Key);
                }
        }
    }
}
