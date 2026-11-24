namespace QTKD.Application.Common.Interfaces;

public interface ISalesDashboardRepository
{
    Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid owner, DateOnly today, DateOnly horizon, CancellationToken ct);
    Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid owner, CancellationToken ct);
    Task<IReadOnlyList<SalesContractRow>> LatestContractsAsync(Guid owner, int size, CancellationToken ct);
    Task<IReadOnlyList<SalesProgressStepRow>> LatestProgressAsync(Guid owner, CancellationToken ct);
}

/// <summary>Hồ sơ đang chờ chủ hồ sơ xử lý. RecordType: Contract, Appendix, PriceList. Kind: Draft, Revision, Rejected, Sign, Expiring, PriceSend, PriceReady, PriceOfficial, PriceExpiring, PriceMissing.</summary>
public sealed record SalesTaskRow(string RecordType, string Code, string Title, string Customer, string Kind, string? Reviewer, DateTime Since, DateOnly? DueDate);

/// <summary>Hồ sơ của chủ hồ sơ đang ở bước của người khác. Kind: Review, Customer, CancelRequest.</summary>
public sealed record SalesWaitingRow(string RecordType, string Code, string Title, string Customer, string Kind, string Status, string? Step, string? Person, DateTime Since);

public sealed record SalesContractRow(string Code, string Title, string Customer, decimal Value, string Status, DateTime UpdatedAt);

public sealed record SalesProgressStepRow(string Code, string Customer, string Step, int Order, string State, string? Decision, string? Person, DateTime? At);
