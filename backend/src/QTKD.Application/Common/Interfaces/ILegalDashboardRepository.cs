namespace QTKD.Application.Common.Interfaces;

public interface ILegalDashboardRepository
{
    Task<IReadOnlyList<LegalTaskRow>> AssignedAsync(Guid reviewer, CancellationToken ct);
    Task<IReadOnlyList<LegalWaitingRow>> WaitingAsync(Guid reviewer, bool manager, CancellationToken ct);
    Task<IReadOnlyList<LegalConclusionRow>> ConclusionsAsync(Guid reviewer, CancellationToken ct);
}

/// <summary>State là trạng thái bước của người rà soát: Pending hoặc Reviewing.</summary>
public sealed record LegalTaskRow(Guid ContractId, string Code, string Customer, string DocumentType, decimal Value, string State, DateTime Since);

public sealed record LegalWaitingRow(Guid ContractId, string Code, string Customer, string DocumentType, string Step, string State, string? Person, DateTime Since);

/// <summary>Một lượt kết luận; Areas là tên các khu vực nối bằng '|'.</summary>
public sealed record LegalConclusionRow(string Code, string Decision, string? Comment, DateTime At, string DocumentType, string Title, string Customer,
    decimal Value, string Status, int RoundNo, int StepOrder, int StepCount, DateTime SubmittedAt, string? SubmittedByName,
    DateOnly? StartDate, DateOnly? EndDate, string? Areas, int LatestRoundNo);
