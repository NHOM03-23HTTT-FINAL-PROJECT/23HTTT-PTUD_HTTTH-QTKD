using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Delivers a price list email with its file attached. Throws <see cref="BusinessException"/> MAIL_NOT_CONFIGURED when SMTP is off.</summary>
public interface IPriceMailSender
{
    Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct);
}

/// <summary>Data access for SYS-PRC-01 (lập bảng giá dự thảo) and SYS-PRC-02.</summary>
public interface IAreaPriceListSource
{
    /// <summary>Price lists, with their lines, that the actor may view.</summary>
    Task<IReadOnlyList<PriceListView>> ViewableAsync(Actor actor, CancellationToken ct);
    /// <summary>The price list whose official notice was sent to accounting, whatever its status now; null for other actors or lists.</summary>
    Task<PriceListView?> NotifiedAsync(Actor actor, string code, CancellationToken ct);
}

public interface IPriceListRepository
{
    /// <summary>The contract with its customer state; null when it is outside the actor's scope.</summary>
    Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct);
    Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct);
    /// <summary>Items of the appendices of the contract; their services are priced by the price lists drafted with those appendices.</summary>
    Task<IReadOnlyList<PriceContractItem>> AppendixItemsAsync(Guid contractId, CancellationToken ct);
    /// <summary>The appendix in the actor's contract scope; null when it is outside that scope or has no adjustment data.</summary>
    Task<PriceAppendix?> FindAppendixAsync(Actor actor, string appendixCode, CancellationToken ct);
    Task<PriceAppendix?> FindAppendixAsync(Actor actor, Guid appendixId, CancellationToken ct);
    /// <summary>Like <see cref="CreateDraftAsync"/> for the next version of <paramref name="source"/>, drafted with <paramref name="appendix"/>.</summary>
    Task<string> CreateAppendixDraftAsync(Actor actor, PriceAppendix appendix, PriceListView source, DateOnly from, DateOnly to,
        IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct);
    /// <summary>Price lists of the contract that are not Cancelled, Superseded or Expired, with their lines.</summary>
    Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct);
    Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct);
    /// <summary>Runs <paramref name="validate"/> under a per-contract lock, then saves the Draft in the same transaction.</summary>
    Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        Func<Task> validate, CancellationToken ct);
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
    /// <summary>Same lock and checks; with <paramref name="onlySendId"/> the send must still be the latest and unanswered; <paramref name="notice"/> notifies the recorder.</summary>
    Task RecordResponseAsync(Guid priceListId, int version, CustomerResponse response, CancellationToken ct, Guid? onlySendId = null, string? notice = null);
    /// <summary>The price list behind an emailed send, whoever asks; the caller must verify the link token.</summary>
    Task<PriceLink?> LinkAsync(Guid sendId, CancellationToken ct);
    Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct);
}
