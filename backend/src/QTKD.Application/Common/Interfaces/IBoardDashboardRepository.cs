namespace QTKD.Application.Common.Interfaces;

public interface IBoardDashboardRepository
{
    Task<IReadOnlyList<BoardTaskRow>> AssignedAsync(Guid member, CancellationToken ct);
    Task<IReadOnlyList<BoardWaitingRow>> WaitingAsync(Guid member, bool chair, CancellationToken ct);
    Task<IReadOnlyList<BoardOverviewRow>> OverviewAsync(CancellationToken ct);
    Task<IReadOnlyList<BoardResultRow>> ResultsAsync(Guid member, CancellationToken ct);
    Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid contractId, CancellationToken ct);
}

/// <summary>Kind: Approval, Signing, Cancel. BillingPeriod chỉ có ở bảng thanh toán, khi đó Code là mã hợp đồng.</summary>
public sealed record BoardTaskRow(string Kind, string RecordType, Guid Id, string Code, string? BillingPeriod, string Customer, decimal Value,
    string State, DateTime Since, string? LegalDecision, string? LegalNote, string? PaymentCode = null);

/// <summary>Kind: Step (đang ở bước Phê duyệt, Person null là chưa phân công), Signing (đã duyệt, chờ ký kết).</summary>
public sealed record BoardWaitingRow(string Kind, string RecordType, Guid Id, string Code, string Customer, decimal Value, string State,
    string? Person, DateTime Since);

/// <summary>Group: Contract, Payment (Key là trạng thái); PriceList (Key là thứ tự bước đang chờ duyệt).</summary>
public sealed record BoardOverviewRow(string Group, string Key, int Count);

public sealed record BoardResultRow(string RecordType, string Code, string? BillingPeriod, string Customer, string Decision, string? Comment, DateTime At,
    string Title, string Status, int RoundNo, int LatestRoundNo);
