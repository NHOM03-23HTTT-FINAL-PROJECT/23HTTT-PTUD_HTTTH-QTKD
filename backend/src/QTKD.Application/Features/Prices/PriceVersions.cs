using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;

namespace QTKD.Application.Features.Prices;

public sealed record PriceRow(Guid Id, Guid ContractId, string ContractCode, Guid CustomerId, Guid CreatedBy,
    int Version, string Status, DateOnly From, DateOnly To, DateOnly? AppliedFrom, DateOnly? AppliedTo,
    Guid? SourceId, Guid? ChainId, Guid? AppendixId, string? Reason, Guid? RecipientContactId, string Code);
public sealed record PriceItem(Guid Id, Guid ServiceId, Guid? AreaId, string Name, string Area, string Unit, decimal Price)
{
    public string PriceText => Price.ToString("0.00", CultureInfo.InvariantCulture);
}
public sealed record PriceView(Guid Id, string Code, string ContractCode, int Version, DateOnly From, DateOnly To,
    string State, string Status, DateOnly? AppliedFrom, DateOnly? AppliedTo, Guid? SourceId, int? SourceVersion,
    Guid? AppendixId, string? Reason, string Service, PriceItem[] Items, JsonElement Readiness,
    Guid? RecipientContactId, bool ReselectRecipient, bool CanManage, string ContentKey, bool Confirmed,
    Guid ChainId, int? ReplacedByVersion, string? SourceCode = null, string? SourceStatus = null);
public sealed record DateBasis(DateOnly SourceStart, DateOnly ContractStart, DateOnly ContractEnd, DateOnly? AppendixStart,
    string? LastPeriod, DateOnly? PeriodEnd, DateOnly Earliest);
public sealed record PriceRate(Guid ServiceId, Guid? AreaId,
    [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] decimal Price);
public sealed record RevisionRequest(string? ContentKey, string? Reason, DateOnly From, DateOnly To, Guid? AppendixId, PriceRate[]? Rates);
public sealed record DraftRate(Guid ServiceId, Guid? AreaId, string? Price);
/// <summary>An autosaved new version: every field may be missing until "Lưu dự thảo" completes it.</summary>
public sealed record RevisionDraftRequest(string? ContentKey, string? Reason, string? From, string? To, Guid? AppendixId, DraftRate[]? Rates);
public sealed record RevisionDraftValues(string? Reason, DateOnly? From, DateOnly? To, Guid? AppendixId, (Guid ServiceId, Guid? AreaId, decimal? Price)[] Rates);
public sealed record RevisionDraftSaved(string Code, string ContentKey);
public sealed record RevisionDraftView(string Code, string ContentKey, string? Reason, DateOnly? From, DateOnly? To, Guid? AppendixId,
    DraftRate[] Rates, DateTime? SavedAt);
public sealed record AppendixOption(Guid Id, string Code, string Title);
public sealed record RevisionContext(PriceView Source, PriceView? Working, DateBasis Basis, AppendixOption[] Appendices);
public sealed record AccountingRequest(string? Period, Guid ServiceId, string? Reason, string? Basis);

public sealed record OfficialDispatch(Guid? MailId = null, string? Error = null);

public interface IPriceRepository
{
    Task<PriceRow?> Find(Guid id, CancellationToken ct);
    Task<Guid?> IdByCode(string code, CancellationToken ct);
    Task LockContract(Guid id, CancellationToken ct);
    Task<PriceRow[]> Chain(PriceRow selected, CancellationToken ct);
    Task<PriceRow[]> ForCustomer(Guid customer, CancellationToken ct);
    Task<PriceView> View(PriceRow row, bool canManage, CancellationToken ct);
    Task<AppendixOption[]> Appendices(Guid contract, CancellationToken ct);
    Task<DateBasis> Basis(Guid source, DateOnly? proposed, Guid? appendix, bool writing, CancellationToken ct);
    Task<Guid> SaveRevision(PriceRow source, PriceRow? working, RevisionRequest request, Guid actor, CancellationToken ct);
    Task<Guid> SaveRevisionDraft(PriceRow source, PriceRow? working, RevisionDraftValues values, Guid actor, CancellationToken ct);
    Task<RevisionDraftView> RevisionDraft(PriceRow working, CancellationToken ct);
    Task DeleteRevisionDraft(PriceRow working, CancellationToken ct);
    Task SelectRecipient(PriceRow row, Guid person, CancellationToken ct);
    Task ToAccounting(PriceRow row, AccountingRequest request, Guid actor, string key, CancellationToken ct);
    Task<OfficialDispatch> PrepareDispatch(PriceRow row, Actor actor, string party, string contentKey, string? message, CancellationToken ct);
    Task<string?> DeliverReserved(PriceRow row, Actor actor, Guid attempt, CancellationToken ct);
    Task ApplyAfterDelivery(Guid id, CancellationToken ct);
    Task ProcessDue(CancellationToken ct);
}

public sealed class PriceVersionService(IPriceRepository prices, ICustomerRepository customers)
{
    private static bool Eligible(PriceRow p) => p.Status is "Approved" or "Effective";
    private static bool Open(PriceRow p) => p.SourceId.HasValue && p.Status is "Draft" or "RevisionRequested" or "Submitted" or "UnderReview" or "Rejected";

    private async Task<CustomerActor> Reader(Guid actorId, CancellationToken ct)
    {
        var actor = await customers.Actor(actorId, ct) ?? throw new BusinessException("FORBIDDEN", 403);
        if (!await customers.HasPermission(actor.Role, "prices.view", ct)) throw new BusinessException("FORBIDDEN", 403);
        return actor;
    }

    public async Task<PriceView[]> List(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Reader(actorId, ct);
        var row = await customers.Find(actor, code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var canManage = await customers.HasPermission(actor.Role, "prices.manage", ct);
        var result = new List<PriceView>();
        foreach (var version in (await prices.ForCustomer(row.Id, ct)).Where(v => !Autosaved(v)))
            result.Add(await prices.View(version, canManage && actor.Id == version.CreatedBy, ct));
        return result.ToArray();
    }

    /// <summary>Đổi mã bảng giá (BG-…) sang id nội bộ; mọi API bảng giá đều định danh theo mã.</summary>
    public async Task<Guid> IdOf(string code, CancellationToken ct) =>
        await prices.IdByCode(code, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    public async Task<DateBasis> ReviewBasis(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Reader(actorId, ct);
        var version = await prices.Find(await IdOf(code, ct), ct);
        if (version is null || await customers.Find(actor, version.CustomerId, ct) is null)
            throw new BusinessException("NOT_FOUND", 404);
        return await prices.Basis(version.SourceId ?? version.Id, version.From, version.AppendixId, false, ct);
    }

    private async Task<PriceRow> Authorized(Guid actorId, Guid session, Guid id, CancellationToken ct)
    {
        var actor = await customers.AuthorizeMutation(actorId, session, "prices.manage", false, ct)
            ?? throw new BusinessException("FORBIDDEN", 403);
        if (!await customers.HasPermission(actor.Role, "prices.view", ct)) throw new BusinessException("FORBIDDEN", 403);
        if (!await customers.SessionValid(actor.Id, session, ct)) throw new BusinessException("SESSION_ENDED", 401);
        var row = await prices.Find(id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (row.CreatedBy != actorId || await customers.Find(actor, row.CustomerId, ct) is null)
            throw new BusinessException("FORBIDDEN", 403);
        await prices.LockContract(row.ContractId, ct);
        row = await prices.Find(id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (row.CreatedBy != actorId) throw new BusinessException("FORBIDDEN", 403);
        return row;
    }

    private async Task<(PriceRow Source, PriceRow? Working)> Resolve(Guid actor, PriceRow selected, CancellationToken ct)
    {
        var chain = await prices.Chain(selected, ct);
        var working = chain.SingleOrDefault(Open);
        if (!Eligible(selected) && selected.Id != working?.Id) throw new BusinessException("PRICE_SOURCE_INELIGIBLE", 409);
        var source = working?.SourceId is Guid id ? chain.Single(p => p.Id == id) : chain.FirstOrDefault(Eligible);
        if (source is null) throw new BusinessException("PRICE_SOURCE_INELIGIBLE", 409);
        if ((working?.CreatedBy ?? source.CreatedBy) != actor) throw new BusinessException("FORBIDDEN", 403);
        return (source, working);
    }

    public async Task<RevisionContext> Context(Guid actor, Guid session, Guid id, DateOnly? proposed, Guid? appendix, bool useSelection, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var (source, working) = await Resolve(actor, await Authorized(actor, session, id, ct), ct);
        var result = new RevisionContext(await prices.View(source, true, ct), working is null ? null : await prices.View(working, true, ct),
            await prices.Basis(source.Id, proposed ?? working?.From, useSelection ? appendix : working?.AppendixId, false, ct),
            await prices.Appendices(source.ContractId, ct));
        await tx.Commit(ct);
        return result;
    }

    public async Task<PriceView> Save(Guid actor, Guid session, Guid id, RevisionRequest request, bool update, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var selected = await Authorized(actor, session, id, ct);
        var (source, working) = await Resolve(actor, selected, ct);
        if (!update && working is not null && !Autosaved(working))
        {
            var existing = await prices.View(working, true, ct);
            await tx.Commit(ct);
            return existing;
        }
        if (working is null && !Eligible(source)) throw new BusinessException("PRICE_SOURCE_INELIGIBLE", 409);
        if (update && (working?.Id != id || working.Status is not ("Draft" or "RevisionRequested")))
            throw new BusinessException("PRICE_NOT_EDITABLE", 409);
        var baseline = await prices.View(working ?? source, true, ct);
        if (request.ContentKey != baseline.ContentKey || !update && selected.Id != source.Id)
            throw new BusinessException("PRICE_CHANGED", 409);
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 5000 || request.Rates is not { Length: > 0 } rates)
            throw new BusinessException("PRICE_DATA_REQUIRED", 400);
        if (rates.Any(r => r.Price < 0 || r.Price > 99999999999999999.99m || decimal.Round(r.Price, 2) != r.Price))
            throw new BusinessException("PRICE_RATE_INVALID", 400);
        var scope = baseline.Items.Select(i => (i.ServiceId, i.AreaId)).ToHashSet();
        if (scope.Count != rates.Length || !scope.SetEquals(rates.Select(r => (r.ServiceId,r.AreaId))))
            throw new BusinessException("PRICE_NEW_SCOPE", 400);
        var basis = await prices.Basis(source.Id, request.From, request.AppendixId, true, ct);
        if (request.From < basis.Earliest || request.To > basis.ContractEnd || request.To < request.From)
            throw new BusinessException("PRICE_DATE_OUTSIDE_RANGE", 409, new { basis });
        var savedId = await prices.SaveRevision(source, working, request, actor, ct);
        var result = await prices.View((await prices.Find(savedId, ct))!, true, ct);
        await tx.Commit(ct);
        return result;
    }

    // A completed version always has a reason; a Draft without one is still being autosaved from the dialog.
    private static bool Autosaved(PriceRow p) => p.SourceId.HasValue && p.Status == "Draft" && p.Reason is null;

    public async Task<RevisionDraftSaved> SaveDraft(Guid actor, Guid session, Guid id, RevisionDraftRequest request, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var (source, working) = await Resolve(actor, await Authorized(actor, session, id, ct), ct);
        if (working is null && !Eligible(source)) throw new BusinessException("PRICE_SOURCE_INELIGIBLE", 409);
        if (working is not null && !Autosaved(working)) throw new BusinessException("PRICE_NOT_EDITABLE", 409);
        if (working is not null && request.ContentKey != (await prices.View(working, true, ct)).ContentKey)
            throw new BusinessException("DRAFT_CHANGED", 409);
        static DateOnly? Date(string? s) => DateOnly.TryParseExact(s, "yyyy-MM-dd", out var d) ? d : null;
        static decimal? Price(string? s) => decimal.TryParse(s?.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var p) && p >= 0 && p <= 99999999999999999.99m && decimal.Round(p, 2) == p ? p : null;
        var reason = request.Reason?.Trim() is { Length: > 0 and <= 5000 } r ? r : null;
        var (from, to) = (Date(request.From), Date(request.To));
        if (from > to) to = null;
        var appendix = request.AppendixId is Guid a && (await prices.Appendices(source.ContractId, ct)).Any(x => x.Id == a) ? a : (Guid?)null;
        var rates = (await prices.View(source, true, ct)).Items.Select(i => (i.ServiceId, i.AreaId,
            Price(request.Rates?.FirstOrDefault(x => x.ServiceId == i.ServiceId && x.AreaId == i.AreaId)?.Price))).ToArray();
        var savedId = await prices.SaveRevisionDraft(source, working, new(reason, from, to, appendix, rates), actor, ct);
        var saved = (await prices.Find(savedId, ct))!;
        var result = new RevisionDraftSaved(saved.Code, (await prices.View(saved, true, ct)).ContentKey);
        await tx.Commit(ct);
        return result;
    }

    /// <summary>The autosaved version of this chain, for restoring the dialog; null when there is none.</summary>
    public async Task<RevisionDraftView?> Draft(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var (_, working) = await Resolve(actor, await Authorized(actor, session, id, ct), ct);
        var result = working is not null && Autosaved(working) ? await prices.RevisionDraft(working, ct) : null;
        await tx.Commit(ct);
        return result;
    }

    public async Task DiscardDraft(Guid actor, Guid session, Guid id, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var (_, working) = await Resolve(actor, await Authorized(actor, session, id, ct), ct);
        if (working is null || !Autosaved(working)) throw new BusinessException("NOT_FOUND", 404);
        await prices.DeleteRevisionDraft(working, ct);
        await tx.Commit(ct);
    }

    public async Task Recipient(Guid actor, Guid session, Guid id, Guid person, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var row = await Authorized(actor, session, id, ct);
        if (row.Status != "Approved") throw new BusinessException("PRICE_NOT_APPROVED", 409);
        await prices.SelectRecipient(row, person, ct);
        await tx.Commit(ct);
    }

    public async Task Dispatch(Actor actor, Guid session, Guid id, string party, string contentKey, string? message, CancellationToken ct)
    {
        if (party is not ("customer" or "accounting")) throw new BusinessException("VALIDATION", 422);
        // SYS-PRC-03 step 3/5: the sender may edit the notice text; an empty or oversized text is rejected.
        if (message is not null && (string.IsNullOrWhiteSpace(message) || message.Trim().Length > 5000)) throw new BusinessException("PRICE_MESSAGE_REQUIRED", 422);
        message = message?.Trim();
        OfficialDispatch plan;
        await using (var tx = await customers.Begin(ct))
        {
            var row = await Authorized(actor.Id, session, id, ct);
            plan = await prices.PrepareDispatch(row, actor, party, contentKey, message, ct);
            await tx.Commit(ct);
        }
        var failure = plan.Error;
        if (plan.MailId is Guid attempt)
        {
            // A committed reservation prevents a second send if the transport reply or final commit is lost.
            await using var tx = await customers.Begin(ct);
            var row = await Authorized(actor.Id, session, id, ct);
            failure = await prices.DeliverReserved(row, actor, attempt, ct);
            try { await tx.Commit(ct); }
            catch (System.Data.Common.DbException) when (!ct.IsCancellationRequested)
            {
                throw new BusinessException("PRICE_DELIVERY_UNCONFIRMED", 409);
            }
        }
        if (failure != null) throw new BusinessException(failure, failure is "PRICE_CHANGED" or "PRICE_RESELECT_CONTACT" or "PRICE_DELIVERY_UNCONFIRMED" ? 409 : 503);
        await prices.ApplyAfterDelivery(id, ct);
    }

    public async Task RetryApplication(Guid actor, Guid session, Guid id, string contentKey, CancellationToken ct)
    {
        await using var tx = await customers.Begin(ct);
        var row = await Authorized(actor, session, id, ct);
        var view = await prices.View(row, true, ct);
        if (view.ContentKey != contentKey) throw new BusinessException("PRICE_CHANGED", 409);
        await prices.ApplyAfterDelivery(id, ct);
        await tx.Commit(ct);
    }

    public async Task Refer(Guid actor, Guid session, Guid id, AccountingRequest request, string key, CancellationToken ct)
    {
        QTKD.Application.Features.Customers.CustomerValidator.Key(key);
        await using var tx = await customers.Begin(ct);
        var row = await Authorized(actor, session, id, ct);
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Period ?? "", @"\A[0-9]{4}-(0[1-9]|1[0-2])\z")
            || string.IsNullOrWhiteSpace(request.Reason) || string.IsNullOrWhiteSpace(request.Basis))
            throw new BusinessException("PRICE_DATA_REQUIRED", 400);
        await prices.ToAccounting(row, request, actor, key, ct);
        await tx.Commit(ct);
    }
}
