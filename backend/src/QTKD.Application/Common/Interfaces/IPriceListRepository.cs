using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Delivers a price list email with its file attached. Throws <see cref="BusinessException"/> MAIL_NOT_CONFIGURED when SMTP is off.</summary>
public interface IPriceMailSender
{
    /// <param name="htmlBody">May contain the <c>{{REPLY_TO}}</c> placeholder; the sender replaces it with the mailbox customers reply to.</param>
    Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct);
}

/// <summary>Data access for SYS-PRC-01 (lập bảng giá dự thảo) and SYS-PRC-02.</summary>
public interface IPriceListRepository
{
    /// <summary>The contract with its customer state; null when it is outside the actor's scope.</summary>
    Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct);
    Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct);
    /// <summary>Price lists of the contract that are not Cancelled, Superseded or Expired, with their lines.</summary>
    Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct);
    Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct);
    /// <summary>Runs <paramref name="validate"/> under a per-contract lock, then saves the Draft in the same transaction.</summary>
    Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        Func<Task> validate, CancellationToken ct);
    /// <summary>Creates (code null) or overwrites the owner's Draft with content that may be incomplete; returns its code and content version.</summary>
    Task<(string Code, int Version)> SaveWorkingDraftAsync(Actor actor, Guid contractId, string? code, int? baseVersion, DateOnly? from, DateOnly? to,
        IReadOnlyList<WorkingPriceLine> lines, CancellationToken ct);
    /// <summary>The actor's most recently updated Draft that lacks a period, lines, or any unit or price.</summary>
    Task<PriceListView?> FindIncompleteDraftAsync(Actor actor, CancellationToken ct);
    /// <summary>Deletes a Draft of the actor that was never sent, reviewed or answered.</summary>
    Task DeleteDraftAsync(Actor actor, string code, CancellationToken ct);
    /// <summary>
    /// Under the per-contract and per-list locks: checks the list is still editable at <paramref name="baseVersion"/>, runs
    /// <paramref name="validate"/>, replaces the period and lines, bumps the content version and logs before/after with the reason.
    /// </summary>
    Task UpdateDraftAsync(Actor actor, Guid priceListId, int baseVersion, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        string reason, Func<Task> validate, CancellationToken ct);
    /// <summary>
    /// Under the per-list lock: checks the list is still open at <paramref name="baseVersion"/>, marks it Cancelled and, when the
    /// customer was ever sent the draft, queues a notice; returns whether the notice was queued.
    /// </summary>
    Task<bool> CancelAsync(Actor actor, Guid priceListId, int baseVersion, string reason, CancellationToken ct);
    /// <summary>Allowed period of a new version of <paramref name="parentId"/>; null when it cannot be determined.</summary>
    Task<(DateOnly Earliest, DateOnly End)?> VersionDateRangeAsync(Guid parentId, DateOnly from, Guid? appendixId, CancellationToken ct);

    // SYS-PRC-02 – gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng.
    /// <summary>Every price list in the actor's contract scope, with lines.</summary>
    Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct);
    Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct);
    Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> priceListIds, CancellationToken ct);
    /// <summary>Under a per-list lock: checks the list is still open and at <paramref name="version"/>, then logs the send.</summary>
    Task RecordSendAsync(Guid priceListId, int version, MailOutbox send, Func<Task>? deliver, CancellationToken ct);
    /// <summary>Same lock and checks; links the response to the latest send of that version (NOT_SENT when none).</summary>
    Task RecordResponseAsync(Guid priceListId, int version, PriceListCustomerResponse response, CancellationToken ct);
    Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct);
}
