using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

public sealed record PriceLookupFilter(string? Customer, string? Contract, Guid? ServiceId, Guid? AreaId, string? ServiceGroup,
    PriceListStatus? Status, DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 25);
public sealed record PriceLookupPage(IReadOnlyList<PriceLookupSummary> Items, int Total, int Page, int PageSize);
public sealed record PriceLookupSummary(Guid Id, string Code, string Customer, string Contract, int Version, PriceListStatus Status,
    DateOnly EffectiveFrom, DateOnly EffectiveTo, DateOnly? AppliedFrom, DateOnly? AppliedTo, Guid? ParentId,
    IReadOnlyList<PriceLookupLine> Lines);
public sealed record PriceLookupLine(Guid ServiceId, string Service, Guid? AreaId, string? Area, string Unit, decimal UnitPrice,
    decimal TaxRate, DateOnly? AppliedFrom, DateOnly? AppliedTo);
public sealed record PriceScope(Guid ContractId, string Contract, Guid ServiceId, string Service, Guid? AreaId, string? Area);
public sealed record ApplicablePrice(PriceScope Scope, string Code, int Version, decimal UnitPrice, decimal TaxRate, string Unit,
    DateOnly From, DateOnly To);
public sealed record PriceCoverageData(IReadOnlyList<PriceScope> Scopes, IReadOnlyList<ApplicablePrice> Prices);
public sealed record PriceCoverage(PriceScope Scope, DateOnly From, DateOnly To, string Status, IReadOnlyList<ApplicablePrice> Prices);
public sealed record PriceVersionHistory(PriceLookupSummary Selected, IReadOnlyList<PriceLookupSummary> Versions,
    IReadOnlyList<PriceHistoryEvent> Activity, IReadOnlyList<PricePaymentReference> Payments);
public sealed record PriceHistoryEvent(DateTime At, string Action, string? Actor, string? Before, string? After, string? Note);
public sealed record PricePaymentReference(Guid Id, string Code, string BillingPeriod, PaymentStatus Status);

public sealed record PriceLookupOption(Guid Id, string Name);
public sealed record PriceLookupOptions(IReadOnlyList<PriceLookupOption> Services, IReadOnlyList<PriceLookupOption> Areas);

public interface IPriceLookupRepository
{
    Task<PriceLookupOptions> Options(Actor actor, CancellationToken ct);
    Task<PriceLookupPage> List(Actor actor, PriceLookupFilter filter, CancellationToken ct);
    Task<PriceCoverageData> Coverage(Actor actor, PriceLookupFilter filter, DateOnly from, DateOnly to, CancellationToken ct);
    Task<PriceVersionHistory> History(Actor actor, string code, CancellationToken ct);
}

public sealed class PriceLookupService(IPriceLookupRepository repo)
{
    public Task<PriceLookupOptions> Options(Actor actor, CancellationToken ct)
    {
        RequireViewer(actor);
        return repo.Options(actor, ct);
    }

    public Task<PriceLookupPage> List(Actor actor, PriceLookupFilter filter, CancellationToken ct)
    {
        RequireViewer(actor);
        Validate(filter);
        return repo.List(actor, filter, ct);
    }

    public async Task<IReadOnlyList<PriceCoverage>> Coverage(Actor actor, PriceLookupFilter filter, CancellationToken ct)
    {
        RequireViewer(actor);
        Validate(filter);
        if (filter.From is not DateOnly from || string.IsNullOrWhiteSpace(filter.Contract) && string.IsNullOrWhiteSpace(filter.Customer))
            throw new BusinessException("PRICE_LOOKUP_SCOPE_REQUIRED", 422);
        var to = filter.To ?? from;
        if (to.DayNumber - from.DayNumber > 366) throw new BusinessException("PRICE_LOOKUP_PERIOD_TOO_LONG", 422);
        var data = await repo.Coverage(actor, filter, from, to, ct);
        var byService = data.Prices.ToLookup(p => (p.Scope.ContractId, p.Scope.ServiceId));
        var result = new List<PriceCoverage>();
        foreach (var scope in data.Scopes)
        {
            var candidates = byService[(scope.ContractId, scope.ServiceId)].Where(p => p.Scope.AreaId == null || p.Scope.AreaId == scope.AreaId).ToArray();
            var boundaries = candidates.SelectMany(p => new[]
                    { Math.Max(from.DayNumber, p.From.DayNumber), Math.Min(to.DayNumber, p.To.DayNumber) + 1 })
                .Append(from.DayNumber).Append(to.DayNumber + 1).Distinct().Order().ToArray();
            for (var i = 1; i < boundaries.Length; i++)
            {
                var start = DateOnly.FromDayNumber(boundaries[i - 1]);
                var end = DateOnly.FromDayNumber(boundaries[i] - 1);
                var prices = candidates.Where(p => p.From <= start && p.To >= end)
                    .OrderBy(p => p.Code, StringComparer.Ordinal).ThenBy(p => p.Version).ToArray();
                if (prices.Any(p => p.Scope.AreaId == scope.AreaId)) prices = prices.Where(p => p.Scope.AreaId == scope.AreaId).ToArray();
                result.Add(new(scope, start, end, prices.Length switch { 0 => "Gap", 1 => "Applied", _ => "Overlap" }, prices));
            }
        }
        return result;
    }

    public Task<PriceVersionHistory> History(Actor actor, string code, CancellationToken ct)
    {
        RequireViewer(actor);
        return repo.History(actor, code.Trim(), ct);
    }

    private static void RequireViewer(Actor actor)
    {
        if (actor.Role is not ("SalesStaff" or "SalesManager" or "Accountant" or "AccountingManager" or "BoardMember" or "BoardChair"))
            throw new BusinessException("FORBIDDEN", 403);
    }

    private static void Validate(PriceLookupFilter filter)
    {
        // "all" is the existing pricing UI's contract-wide group.
        if (filter.Page is < 1 or > 100000 || filter.PageSize is < 1 or > 100 || filter.From > filter.To ||
            filter.Customer?.Length > 100 || filter.Contract?.Length > 100 ||
            (filter.ServiceGroup is not null && !string.Equals(filter.ServiceGroup, "all", StringComparison.OrdinalIgnoreCase)))
            throw new BusinessException("INVALID_PRICE_LOOKUP_FILTER", 422);
    }
}
