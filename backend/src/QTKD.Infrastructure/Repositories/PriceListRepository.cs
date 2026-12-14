using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using UserAccount = QTKD.Domain.Identity.UserAccount;

namespace QTKD.Infrastructure.Repositories;

/// <summary>SYS-PRC-01 data access. Contract scope mirrors the appendix repository: staff see their own contracts, managers their department's.</summary>
public sealed class PriceListRepository(QtkdDbContext db, TimeProvider clock) : IPriceListRepository, IAreaPriceListSource
{
    public const string CancellationNotice = "PriceListCancelled";
    private static readonly PriceListStatus[] Ended = [PriceListStatus.Cancelled, PriceListStatus.Superseded, PriceListStatus.Expired];

    private IQueryable<Contract> Scoped(Actor actor)
    {
        var source = db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract);
        return actor.Role switch
        {
            "SalesStaff" => source.Where(c => c.OwnerId == actor.Id),
            "SalesManager" when actor.ManagedDepartmentId is Guid department => source.Where(c => c.OwningDepartmentId == department),
            _ => source.Where(c => false)
        };
    }

    public async Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct) =>
        await (from c in Scoped(actor).Where(c => c.ContractCode == contractCode)
               join u in db.Set<Customer>().AsNoTracking() on c.CustomerId equals u.CustomerId
               select new PriceContract(c.ContractId, c.ContractCode, c.Title, u.CustomerId, u.CustomerCode, u.CustomerName,
                   u.Status == ActiveStatus.Suspended, c.Status.ToString(), c.StartDate, c.EndDate))
            .SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct) =>
        await (from i in db.Set<ContractItem>().AsNoTracking().Where(i => i.ContractId == contractId)
               join s in db.Set<Service>().AsNoTracking() on i.ServiceId equals s.ServiceId
               join a in db.Set<Area>().AsNoTracking() on i.AreaId equals a.AreaId into areas
               from a in areas.DefaultIfEmpty()
               orderby s.ServiceName, a.AreaName
               select new PriceContractItem(i.ItemId, s.ServiceId, s.ServiceCode, s.ServiceName, s.Unit, s.RequiresArea,
                   i.AreaId, a.AreaCode, a.AreaName, a == null || a.Status == ActiveStatus.Active))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PriceContractItem>> AppendixItemsAsync(Guid contractId, CancellationToken ct) =>
        await (from i in db.Set<ContractItem>().AsNoTracking()
               join c in db.Contracts.AsNoTracking() on i.ContractId equals c.ContractId
               join s in db.Set<Service>().AsNoTracking() on i.ServiceId equals s.ServiceId
               join a in db.Set<Area>().AsNoTracking() on i.AreaId equals a.AreaId into areas
               from a in areas.DefaultIfEmpty()
               where c.ParentContractId == contractId && c.DocumentType == ContractDocumentType.Appendix && c.Status != ContractStatus.Cancelled
               orderby c.CreatedAt, s.ServiceName, a.AreaName
               select new PriceContractItem(i.ItemId, s.ServiceId, s.ServiceCode, s.ServiceName, s.Unit, s.RequiresArea,
                   i.AreaId, a.AreaCode, a.AreaName, a == null || a.Status == ActiveStatus.Active))
            .ToListAsync(ct);

    public Task<PriceAppendix?> FindAppendixAsync(Actor actor, string appendixCode, CancellationToken ct) =>
        LoadAppendixAsync(actor, c => c.ContractCode == appendixCode, ct);

    public Task<PriceAppendix?> FindAppendixAsync(Actor actor, Guid appendixId, CancellationToken ct) =>
        LoadAppendixAsync(actor, c => c.ContractId == appendixId, ct);

    private async Task<PriceAppendix?> LoadAppendixAsync(Actor actor, System.Linq.Expressions.Expression<Func<Contract, bool>> match, CancellationToken ct)
    {
        var row = await (from a in db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Appendix).Where(match)
                         join d in db.Set<AppendixDetails>().AsNoTracking() on a.ContractId equals d.ContractId
                         join parent in Scoped(actor) on a.ParentContractId equals (Guid?)parent.ContractId
                         select new { a.ContractId, a.ContractCode, a.Title, a.Status, a.OwnerId, ParentId = parent.ContractId, ParentCode = parent.ContractCode,
                             d.EffectiveFrom, d.ApplicableUntil, d.Reason, d.ServiceChanges }).SingleOrDefaultAsync(ct);
        if (row == null) return null;
        var changes = JsonSerializer.Deserialize<AppendixServiceChange[]>(row.ServiceChanges, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var serviceCodes = changes.Select(c => c.ServiceCode).Distinct().ToList();
        var areaCodes = changes.Select(c => c.AreaCode).OfType<string>().Distinct().ToList();
        var services = await db.Set<Service>().AsNoTracking().Where(s => serviceCodes.Contains(s.ServiceCode)).ToDictionaryAsync(s => s.ServiceCode, ct);
        var areas = await db.Set<Area>().AsNoTracking().Where(a => areaCodes.Contains(a.AreaCode)).ToDictionaryAsync(a => a.AreaCode, ct);
        return new PriceAppendix(row.ContractId, row.ContractCode, row.Title, row.Status.ToString(), row.OwnerId, row.ParentId, row.ParentCode,
            row.EffectiveFrom, row.ApplicableUntil, row.Reason,
            changes.Where(c => services.ContainsKey(c.ServiceCode) && (c.AreaCode == null || areas.ContainsKey(c.AreaCode)))
                .Select(c => new PriceAppendixChange(c.Operation, services[c.ServiceCode].ServiceId, services[c.ServiceCode].ServiceName,
                    services[c.ServiceCode].Unit, c.AreaCode == null ? null : areas[c.AreaCode].AreaId, c.AreaCode == null ? null : areas[c.AreaCode].AreaName))
                .ToList());
    }

    public async Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct)
    {
        var ids = await db.Set<PriceList>().AsNoTracking()
            .Where(p => p.ContractId == contractId && !Ended.Contains(p.Status)).Select(p => p.PriceListId).ToListAsync(ct);
        return await Load(db.Set<PriceList>().AsNoTracking().Where(p => ids.Contains(p.PriceListId)), ct);
    }

    public async Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct)
    {
        var query = ScopedLists(actor).Where(p => p.PriceListCode == code);
        return (await Load(query, ct)).SingleOrDefault();
    }

    private IQueryable<PriceList> ScopedLists(Actor actor)
    {
        var contracts = Scoped(actor);
        var lists = db.Set<PriceList>().AsNoTracking();
        if (actor.Role is not ("BoardMember" or "BoardChair" or "LegalStaff" or "LegalManager"))
            return lists.Where(p => contracts.Any(c => c.ContractId == p.ContractId) && (!actor.IsSalesStaff || p.OwnerId == actor.Id));
        var manager = db.UserAccounts.Where(u => u.UserId == actor.Id && u.Status == QTKD.Domain.Identity.UserStatus.Active && !u.MustChangePassword &&
            db.Departments.Any(d => d.ManagerId == u.UserId && d.DepartmentId == u.DepartmentId) &&
            db.Set<QTKD.Domain.Identity.RoleDefinition>().Any(r => r.Code == u.Role && db.Departments.Any(d => d.DepartmentId == u.DepartmentId && d.Code == r.DepartmentCode)) &&
            db.Set<QTKD.Domain.Identity.RolePermission>().Any(r => r.Role == u.Role && r.PermissionCode == "approvals.assign"));
        return lists.Where(p => db.Set<ApprovalRound>().Any(r => (r.PriceListId == p.PriceListId || r.ContractId == p.ContractId) &&
            (db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id) ||
             (r.Result == ApprovalResult.Running && manager.Any() && db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.StepOrder == 1 && s.Decision == ApprovalDecision.Approve)))));
    }

    private async Task<IReadOnlyList<PriceListView>> Load(IQueryable<PriceList> lists, CancellationToken ct)
    {
        var heads = await (from p in lists
                           join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
                           join cu in db.Set<Customer>().AsNoTracking() on c.CustomerId equals cu.CustomerId
                           join u in db.Set<UserAccount>().AsNoTracking() on p.CreatedBy equals u.UserId
                           join x in db.Set<UserAccount>().AsNoTracking() on p.CancelledBy equals x.UserId into cancellers
                           from x in cancellers.DefaultIfEmpty()
                           orderby p.CreatedAt
                           select new { p.PriceListId, p.PriceListCode, c.ContractCode, ContractTitle = c.Title, ContractStart = c.StartDate, ContractEnd = c.EndDate, cu.CustomerCode, cu.CustomerName, p.VersionNo, p.Status,
                               p.EffectiveFrom, p.EffectiveTo, u.FullName, p.CreatedAt, p.Version, p.UpdatedAt, p.ParentPriceListId, p.OwnerId, p.AppendixContractId,
                               CancelledByName = x.FullName, p.CancelledAt, p.CancellationReason,
                               AppendixCode = db.Contracts.Where(a => a.ContractId == p.AppendixContractId).Select(a => a.ContractCode).FirstOrDefault(),
                               WithContract = c.Status == ContractStatus.Draft || c.Status == ContractStatus.Submitted ||
                                   c.Status == ContractStatus.UnderReview || c.Status == ContractStatus.RevisionRequested ||
                                   db.Contracts.Any(a => a.ContractId == p.AppendixContractId && (a.Status == ContractStatus.Draft ||
                                       a.Status == ContractStatus.Submitted || a.Status == ContractStatus.UnderReview ||
                                       a.Status == ContractStatus.RevisionRequested)) }).ToListAsync(ct);
        var ids = heads.Select(h => h.PriceListId).ToList();
        var lines = await (from l in db.Set<PriceListLine>().AsNoTracking().Where(l => ids.Contains(l.PriceListId))
                           join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                           join a in db.Set<Area>().AsNoTracking() on l.AreaId equals a.AreaId into areas
                           from a in areas.DefaultIfEmpty()
                           orderby s.ServiceName, a.AreaName
                           select new { l.PriceListId, View = new PriceListLineView(l.ServiceId, s.ServiceName, l.AreaId, a.AreaName, l.Unit, l.UnitPrice, l.TaxRate) })
            .ToListAsync(ct);
        var cancelledIds = heads.Where(h => h.CancelledAt != null).Select(h => h.PriceListId).ToList();
        var notices = cancelledIds.Count == 0 ? [] : await db.Set<MailOutbox>().AsNoTracking()
            .Where(m => m.PriceListId != null && cancelledIds.Contains(m.PriceListId.Value) && m.Purpose == CancellationNotice)
            .Select(m => new { PriceListId = m.PriceListId!.Value, m.State }).ToListAsync(ct);
        return heads.Select(h => new PriceListView(h.PriceListId, h.PriceListCode, h.ContractCode, h.ContractTitle, h.ContractStart, h.ContractEnd, h.CustomerCode, h.CustomerName, h.VersionNo, h.Status,
            h.EffectiveFrom, h.EffectiveTo, h.FullName, h.CreatedAt, lines.Where(l => l.PriceListId == h.PriceListId).Select(l => l.View).ToList(), h.Version, h.UpdatedAt,
            h.ParentPriceListId, h.OwnerId, h.AppendixContractId,
            h.CancelledAt is DateTime at ? new PriceListCancellation(h.CancelledByName ?? "", at, h.CancellationReason ?? "",
                notices.FirstOrDefault(n => n.PriceListId == h.PriceListId)?.State) : null, h.WithContract, h.AppendixCode)).ToList();
    }

    public async Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct)
    {
        return await Load(ScopedLists(actor), ct);
    }

    // Accounting has no contract scope; a list becomes Effective only after it has been sent to them.
    public async Task<IReadOnlyList<PriceListView>> ViewableAsync(Actor actor, CancellationToken ct)
    {
        if (!actor.IsAccounting) return await ListAsync(actor, ct);
        await RequirePricesView(actor, ct);
        return await Load(db.Set<PriceList>().AsNoTracking().Where(p => p.Status == PriceListStatus.Effective), ct);
    }

    // The version sent officially to accounting stays readable from its notice, before and after it is in effect.
    public async Task<PriceListView?> NotifiedAsync(Actor actor, string code, CancellationToken ct)
    {
        if (!actor.IsAccounting) return null;
        await RequirePricesView(actor, ct);
        var lists = db.Set<PriceList>().AsNoTracking().Where(p => p.PriceListCode == code &&
            db.Set<MailOutbox>().Any(m => m.PriceListId == p.PriceListId && m.Purpose == "PriceListOfficial" && m.Party == "accounting" && m.State == "Sent"));
        return (await Load(lists, ct)).SingleOrDefault();
    }

    private async Task RequirePricesView(Actor actor, CancellationToken ct)
    {
        var role = Enum.Parse<QTKD.Domain.Identity.UserRole>(actor.Role);
        if (!await db.Set<QTKD.Domain.Identity.RolePermission>().AnyAsync(r => r.Role == role && r.PermissionCode == "prices.view", ct))
            throw new BusinessException("FORBIDDEN", 403);
    }

    public async Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct)
    {
        var c = await db.Set<Customer>().AsNoTracking().Where(x => x.CustomerCode == customerCode)
            .Select(x => new { x.CustomerId, x.LegalRepresentative, x.Email }).SingleOrDefaultAsync(ct);
        if (c == null) return new CustomerContact(null, null);
        var primary = await db.Set<CustomerContactPerson>().AsNoTracking().SingleOrDefaultAsync(
            x => x.CustomerId == c.CustomerId && x.RemovedAt == null && x.IsPrimary, ct);
        return new CustomerContact(primary?.Name ?? c.LegalRepresentative,
            string.IsNullOrWhiteSpace(primary?.Email) ? c.Email : primary.Email, string.IsNullOrWhiteSpace(primary?.Email) ? null : primary.Id);
    }

    public async Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> priceListIds, CancellationToken ct)
    {
        var ids = priceListIds.ToList();
        var sends = await (from m in db.Set<MailOutbox>().AsNoTracking().Where(m => m.Purpose == SendPurpose && m.PriceListId != null && ids.Contains(m.PriceListId.Value))
                           join u in db.Set<UserAccount>().AsNoTracking() on m.CreatedBy equals (Guid?)u.UserId
                           orderby m.CreatedAt
                           select new PriceListSend(m.Id, m.PriceListId!.Value, m.Channel, m.Recipient, m.Subject, m.Body, m.ContentVersion ?? 1, m.Payload, m.CreatedAt, u.FullName))
            .ToListAsync(ct);
        var responses = await (from r in db.Set<CustomerResponse>().AsNoTracking().Where(r => r.PriceListId != null && ids.Contains(r.PriceListId.Value))
                               join u in db.Set<UserAccount>().AsNoTracking() on r.RecordedBy equals u.UserId
                               orderby r.RecordedAt
                               select new PriceListResponse(r.CustomerResponseId, r.PriceListId!.Value, r.MailOutboxId, r.Version!.Value, r.Result, r.DocumentName, r.DocumentPath,
                                   r.DocumentContentType, r.DocumentSize, r.Snapshot, r.RecordedAt, u.FullName))
            .ToListAsync(ct);
        return new PriceActivity(sends, responses);
    }

    public async Task<PriceLink?> LinkAsync(Guid sendId, CancellationToken ct)
    {
        var send = await db.Set<MailOutbox>().AsNoTracking()
            .Where(m => m.Id == sendId && m.Purpose == SendPurpose && m.Channel == "Email" && m.PriceListId != null && m.CreatedBy != null)
            .Select(m => new { PriceListId = m.PriceListId!.Value, SenderId = m.CreatedBy!.Value }).SingleOrDefaultAsync(ct);
        if (send == null) return null;
        var list = (await Load(db.Set<PriceList>().AsNoTracking().Where(p => p.PriceListId == send.PriceListId), ct)).SingleOrDefault();
        return list == null ? null : new PriceLink(list, send.SenderId);
    }

    public async Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct) =>
        (await ActivityAsync([priceListId], ct)).Responses.SingleOrDefault(r => r.Id == responseId);

    private static readonly PriceListStatus[] Open = [PriceListStatus.Draft, PriceListStatus.RevisionRequested, PriceListStatus.Rejected];
    private const string SendPurpose = "PriceListDraft";

    /// <summary>Locks the list for the transaction and re-checks what the service saw (status and content version).</summary>
    private async Task LockAndCheckAsync(Guid priceListId, int version, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"price-list:" + priceListId}, 0))", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.price_list WHERE price_list_id={priceListId} FOR UPDATE", ct);
        var p = await db.Set<PriceList>().AsNoTracking().Where(x => x.PriceListId == priceListId).Select(x => new { x.Status, x.Version }).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (!Open.Contains(p.Status)) throw new BusinessException("PRICE_LIST_STATUS", 409, new { status = p.Status.ToString() });
        if (p.Version != version) throw new BusinessException("PRICE_LIST_CHANGED", 409);
    }

    public async Task RecordSendAsync(Guid priceListId, int version, MailOutbox send, Func<Task>? deliver, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (send.Channel == "ExportFile")
        {
            // A lost acknowledgement can be replayed even after the price list has moved on.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({send.Id.ToString()}, 0))", ct);
            var prior = await db.Set<MailOutbox>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == send.Id, ct);
            if (prior != null)
            {
                static string? HandoverDate(string? payload)
                {
                    using var doc = JsonDocument.Parse(payload!);
                    return doc.RootElement.GetProperty("handoverDate").GetString();
                }
                if (prior.PriceListId != priceListId || prior.ContentVersion != version || prior.CreatedBy != send.CreatedBy ||
                    prior.Purpose != SendPurpose || prior.Channel != "ExportFile" || prior.Recipient != send.Recipient ||
                    HandoverDate(prior.Payload) != HandoverDate(send.Payload))
                    throw new BusinessException("IDEMPOTENCY_KEY_REUSED", 409);
                await tx.CommitAsync(ct);
                return;
            }
        }
        await LockAndCheckAsync(priceListId, version, ct);
        if (deliver != null)
        {
            // Directory changes lock this same customer until commit.
            var owner = await (from list in db.Set<PriceList>() join c in db.Contracts on list.ContractId equals c.ContractId
                               where list.PriceListId == priceListId select c.CustomerId).SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.customer WHERE customer_id={owner} FOR SHARE", ct);
            var contacts = db.Set<CustomerContactPerson>().AsNoTracking().Where(c => c.CustomerId == owner);
            var normalized = send.Recipient.ToLowerInvariant();
            var matches = contacts.Where(c => c.Email.ToLower() == normalized);
            var active = await matches.Where(c => c.RemovedAt == null && (send.SourceId == null || c.Id == send.SourceId))
                .OrderByDescending(c => c.IsPrimary).ThenBy(c => c.Id).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);
            // A reused address cannot identify which person the operator meant.
            var historicAddress = send.SourceId == null && await matches.AnyAsync(c => c.RemovedAt != null, ct);
            if ((active == null && send.SourceId != null) || historicAddress)
            {
                var choices = await contacts.Where(c => c.RemovedAt == null && c.Email != "")
                    .OrderByDescending(c => c.IsPrimary).ThenBy(c => c.Name).Select(c => new { c.Id, c.Name, c.Email }).ToListAsync(ct);
                throw new BusinessException("PRICE_RESELECT_CONTACT", 409, new { contacts = choices });
            }
            send.SourceId = active;
            await deliver();
        }
        db.Add(send);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RecordResponseAsync(Guid priceListId, int version, CustomerResponse response, CancellationToken ct, Guid? onlySendId = null, string? notice = null)
    {
        var owned = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            await LockAndCheckAsync(priceListId, version, ct);
            var sendId = await db.Set<MailOutbox>().AsNoTracking()
                .Where(m => m.Purpose == SendPurpose && m.PriceListId == priceListId && m.ContentVersion == version)
                .OrderByDescending(m => m.CreatedAt).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct)
                ?? throw new BusinessException("NOT_SENT", 409, new { message = "Chưa gửi bảng giá này cho khách hàng." });
            if (onlySendId != null && (sendId != onlySendId || await db.Set<CustomerResponse>().AnyAsync(x => x.MailOutboxId == sendId, ct)))
                throw new BusinessException("LINK_CLOSED", 410);
            response.MailOutboxId = sendId;
            db.Add(response);
            if (notice != null)
                db.Notifications.Add(new Notification
                {
                    NotificationId = Guid.NewGuid(), RecipientId = response.RecordedBy, RecordType = RecordType.PriceList, RecordId = priceListId,
                    Content = notice, SourceEventKey = $"price:response:{response.CustomerResponseId}", SendStatus = SendStatus.Pending,
                    CreatedAt = response.RecordedAt
                });
            await db.SaveChangesAsync(ct);
            if (response.Result == CustomerResult.Agreed) await ContractPriceBundle.RefreshValueAsync(db, priceListId, ct);
            if (owned is not null) await owned.CommitAsync(ct);
        }
        finally { if (owned is not null) await owned.DisposeAsync(); }
    }

    internal static async Task<string> NextCode(QtkdDbContext db, CancellationToken ct) =>
        (await db.Database.SqlQuery<string>(
            $"SELECT 'BG-' || lpad(nextval('qtkd.price_list_code_seq')::text, 6, '0') AS \"Value\"").ToListAsync(ct)).Single();

    public async Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        Func<Task> validate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Same lock key family as the database overlap guard, so concurrent drafts for one contract are serialized.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"price-draft:" + contractId}, 0))", ct);
        await validate();
        var code = await NextCode(db, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var list = new PriceList
        {
            PriceListId = Guid.NewGuid(), PriceListCode = code, ContractId = contractId, VersionNo = 1, Version = 1,
            EffectiveFrom = from, EffectiveTo = to, Status = PriceListStatus.Draft,
            CreatedBy = actor.Id, OwnerId = actor.Id, CreatedAt = now, UpdatedAt = now
        };
        db.Add(list);
        foreach (var l in lines)
            db.Add(new PriceListLine
            {
                LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractItemId = l.Item.ItemId, ContractId = contractId,
                ServiceId = l.Item.ServiceId, AreaId = l.Item.AreaId, Unit = l.Unit, UnitPrice = l.UnitPrice, TaxRate = l.TaxRate
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return code;
    }

    public async Task<string> CreateAppendixDraftAsync(Actor actor, PriceAppendix appendix, PriceListView source, DateOnly from, DateOnly to,
        IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"price-draft:" + appendix.ParentId}, 0))", ct);
        await validate();
        var code = await NextCode(db, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var list = new PriceList
        {
            PriceListId = Guid.NewGuid(), PriceListCode = code, ContractId = appendix.ParentId, ParentPriceListId = source.Id,
            VersionNo = source.VersionNo + 1, Version = 1, AppendixContractId = appendix.Id,
            AdjustmentReason = $"Điều chỉnh theo phụ lục {appendix.Code}: {appendix.Reason}",
            EffectiveFrom = from, EffectiveTo = to, Status = PriceListStatus.Draft,
            CreatedBy = actor.Id, OwnerId = actor.Id, CreatedAt = now, UpdatedAt = now
        };
        db.Add(list);
        foreach (var l in lines)
            db.Add(new PriceListLine
            {
                LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractItemId = l.Item.ItemId, ContractId = appendix.ParentId,
                ServiceId = l.Item.ServiceId, AreaId = l.Item.AreaId, Unit = l.Unit, UnitPrice = l.UnitPrice, TaxRate = l.TaxRate
            });
        db.Add(new AuditLog
        {
            ActorId = actor.Id, EntityType = "PriceList", EntityId = list.PriceListId, Action = "PRICE_REVISION_CREATED", ActedAt = now,
            Note = list.AdjustmentReason,
            ValueAfter = JsonSerializer.Serialize(new { source = source.Id, list.VersionNo, list.EffectiveFrom, list.EffectiveTo, list.AppendixContractId })
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return code;
    }

    public async Task UpdateDraftAsync(Actor actor, Guid priceListId, int baseVersion, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines,
        string reason, Func<Task> validate, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var contractId = await db.Set<PriceList>().AsNoTracking().Where(p => p.PriceListId == priceListId).Select(p => (Guid?)p.ContractId).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"price-draft:" + contractId}, 0))", ct);
        await LockAndCheckAsync(priceListId, baseVersion, ct);
        await validate();

        var list = await db.Set<PriceList>().SingleAsync(p => p.PriceListId == priceListId, ct);
        var current = await db.Set<PriceListLine>().Where(l => l.PriceListId == priceListId).ToListAsync(ct);
        static object Snapshot(int version, DateOnly from, DateOnly to, IEnumerable<PriceListLine> lines) => new
        {
            version, effectiveFrom = from.ToString("yyyy-MM-dd"), effectiveTo = to.ToString("yyyy-MM-dd"),
            lines = lines.OrderBy(l => l.ServiceId).ThenBy(l => l.AreaId).Select(l => new { l.ServiceId, l.AreaId, l.Unit, l.UnitPrice, l.TaxRate }).ToList()
        };
        var before = JsonSerializer.Serialize(Snapshot(list.Version, list.EffectiveFrom, list.EffectiveTo, current));

        var wanted = lines.ToDictionary(l => (l.Item.ServiceId, l.Item.AreaId));
        foreach (var line in current.Where(l => !wanted.ContainsKey((l.ServiceId, l.AreaId)))) db.Remove(line);
        var kept = current.Where(l => wanted.ContainsKey((l.ServiceId, l.AreaId))).ToList();
        foreach (var line in kept)
        {
            var l = wanted[(line.ServiceId, line.AreaId)];
            line.ContractItemId = l.Item.ItemId;
            line.Unit = l.Unit;
            line.UnitPrice = l.UnitPrice;
            line.TaxRate = l.TaxRate;
        }
        var added = lines.Where(l => !current.Any(c => c.ServiceId == l.Item.ServiceId && c.AreaId == l.Item.AreaId))
            .Select(l => new PriceListLine
            {
                LineId = Guid.NewGuid(), PriceListId = priceListId, ContractItemId = l.Item.ItemId, ContractId = contractId,
                ServiceId = l.Item.ServiceId, AreaId = l.Item.AreaId, Unit = l.Unit, UnitPrice = l.UnitPrice, TaxRate = l.TaxRate
            }).ToList();
        db.AddRange(added);

        list.EffectiveFrom = from;
        list.EffectiveTo = to;
        list.Version = baseVersion + 1;
        var now = clock.GetUtcNow().UtcDateTime;
        db.Add(new AuditLog
        {
            ActorId = actor.Id, EntityType = "PriceList", EntityId = priceListId, Action = "PRICE_UPDATED", ActedAt = now, Note = reason,
            StatusBefore = list.Status.ToString(), StatusAfter = list.Status.ToString(),
            ValueBefore = before, ValueAfter = JsonSerializer.Serialize(Snapshot(list.Version, from, to, kept.Concat(added)))
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> CancelAsync(Actor actor, Guid priceListId, int baseVersion, string reason, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAndCheckAsync(priceListId, baseVersion, ct);
        var list = await db.Set<PriceList>().SingleAsync(p => p.PriceListId == priceListId, ct);
        var before = list.Status;
        var now = clock.GetUtcNow().UtcDateTime;
        list.Status = PriceListStatus.Cancelled;
        list.CancelledBy = actor.Id;
        list.CancelledAt = now;
        list.CancellationReason = reason;
        db.Add(new AuditLog
        {
            ActorId = actor.Id, EntityType = "PriceList", EntityId = priceListId, Action = "PRICE_CANCELLED", ActedAt = now, Note = reason,
            StatusBefore = before.ToString(), StatusAfter = nameof(PriceListStatus.Cancelled)
        });
        await db.SaveChangesAsync(ct);
        // The customer notice is queued by the price_cancellation_notice trigger.
        var queued = await db.Set<MailOutbox>().AnyAsync(m => m.PriceListId == priceListId && m.Purpose == CancellationNotice, ct);
        await tx.CommitAsync(ct);
        return queued;
    }

    public async Task<(DateOnly Earliest, DateOnly End)?> VersionDateRangeAsync(Guid parentId, DateOnly from, Guid? appendixId, CancellationToken ct)
    {
        var basis = await db.Database.SqlQuery<VersionRange>(
            $"SELECT \"Earliest\", \"ContractEnd\" FROM qtkd.price_date_basis({parentId},{from}::date,{appendixId}::uuid)").SingleOrDefaultAsync(ct);
        return basis == null ? null : (basis.Earliest, basis.ContractEnd);
    }

    private sealed record VersionRange(DateOnly Earliest, DateOnly ContractEnd);
}
