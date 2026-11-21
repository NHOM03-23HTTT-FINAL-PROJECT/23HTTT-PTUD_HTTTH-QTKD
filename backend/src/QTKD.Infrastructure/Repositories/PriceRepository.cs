using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using QTKD.Application.Features.Prices;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Application.Common.Interfaces;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class PriceRepository(QtkdDbContext db, ILogger<PriceRepository> logger, IPriceListRepository documents, IPriceMailSender mail, TimeProvider clock) : IPriceRepository
{
    private IQueryable<PriceList> Lists => db.Set<PriceList>();
    private IQueryable<PriceListLine> Lines => db.Set<PriceListLine>();
    // Apply filters before projecting the positional record so EF translates all predicates.
    private async Task<PriceRow[]> Read(IQueryable<PriceList> selection, CancellationToken ct)
    {
        var rows = await (from p in selection.AsNoTracking() join c in db.Contracts on p.ContractId equals c.ContractId
            orderby p.VersionNo descending select new { p,c.ContractCode,c.CustomerId }).ToListAsync(ct);
        var contractIds = rows.Select(x => x.p.ContractId).Distinct().ToArray();
        var parents = await Lists.Where(p => contractIds.Contains(p.ContractId)).Select(p => new { p.PriceListId, p.ParentPriceListId })
            .ToDictionaryAsync(p => p.PriceListId, p => p.ParentPriceListId, ct);
        Guid Root(Guid id)
        {
            while (parents.GetValueOrDefault(id) is Guid parent) id = parent;
            return id;
        }
        return rows.Select(x => new PriceRow(x.p.PriceListId,x.p.ContractId,x.ContractCode,x.CustomerId,x.p.CreatedBy,x.p.VersionNo,
            x.p.Status.ToString(),x.p.EffectiveFrom,x.p.EffectiveTo,x.p.AppliedFrom,x.p.AppliedTo,x.p.ParentPriceListId,
            Root(x.p.PriceListId),x.p.AppendixContractId,x.p.AdjustmentReason,x.p.RecipientContactId,x.p.PriceListCode)).ToArray();
    }
    public async Task<PriceRow?> Find(Guid id, CancellationToken ct) =>
        (await Read(Lists.Where(p => p.PriceListId == id), ct)).SingleOrDefault();
    public async Task<Guid?> IdByCode(string code, CancellationToken ct) =>
        await Lists.Where(p => p.PriceListCode == code).Select(p => (Guid?)p.PriceListId).SingleOrDefaultAsync(ct);
    public Task LockContract(Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.contract WHERE contract_id={id} FOR UPDATE", ct);
    public async Task<PriceRow[]> Chain(PriceRow selected, CancellationToken ct)
    {
        var root = selected.ChainId ?? selected.Id;
        return (await Read(Lists.Where(p => p.ContractId == selected.ContractId), ct)).Where(p => p.ChainId == root).ToArray();
    }
    public Task<PriceRow[]> ForCustomer(Guid customer, CancellationToken ct) =>
        Read(Lists.Where(p => db.Contracts.Any(c => c.ContractId == p.ContractId && c.CustomerId == customer)), ct);

    public async Task<PriceView> View(PriceRow row, bool canManage, CancellationToken ct)
    {
        var items = await (from l in Lines.AsNoTracking() join s in db.Services on l.ServiceId equals s.ServiceId
            join area in db.Areas on l.AreaId equals area.AreaId into areas
            from a in areas.DefaultIfEmpty() where l.PriceListId == row.Id orderby s.ServiceName,a.AreaName
            select new PriceItem(l.LineId,l.ServiceId,l.AreaId,s.ServiceName,a == null ? "" : a.AreaName,l.Unit,l.UnitPrice)).ToArrayAsync(ct);
        var key = await db.Database.SqlQuery<string>($"SELECT qtkd.price_content_key({row.Id}) AS \"Value\"").SingleAsync(ct);
        var readiness = await db.Database.SqlQuery<string>($"""
            SELECT qtkd.price_readiness({row.Id},(clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date)::text AS "Value"
            """).SingleAsync(ct);
        var origin = row.SourceId is Guid sid ? await Lists.Where(p => p.PriceListId == sid)
            .Select(p => new { p.VersionNo, p.PriceListCode, Status = p.Status.ToString() }).SingleAsync(ct) : null;
        var source = origin?.VersionNo;
        var confirmed = await db.Database.SqlQuery<bool>($"SELECT qtkd.price_customer_agreed({row.Id}) AS \"Value\"").SingleAsync(ct);
        var reselect = row.RecipientContactId is Guid person && !await db.Set<CustomerContactPerson>().AnyAsync(c =>
            c.CustomerId == row.CustomerId && c.Id == person && c.RemovedAt == null, ct);
        var replacedBy = await db.Database.SqlQuery<int?>($"""
            SELECT (value_after->>'version')::int AS "Value" FROM qtkd.audit_log
            WHERE entity_type='PriceList' AND entity_id={row.Id} AND action='PRICE_INTERVAL_CLOSED'
            ORDER BY acted_at DESC LIMIT 1
            """).SingleOrDefaultAsync(ct);
        return new(row.Id,row.Code,row.ContractCode,row.Version,row.From,row.To,row.AppliedFrom.HasValue ? "approved" : "pending",
            row.Status,row.AppliedFrom,row.AppliedTo,row.SourceId,source,row.AppendixId,row.Reason,
            string.Join(", ",items.Select(i => i.Name).Distinct()),items,JsonSerializer.Deserialize<JsonElement>(readiness),
            row.RecipientContactId, reselect && row.Status == "Approved", canManage, key, confirmed, row.ChainId ?? row.Id, replacedBy,
            origin?.PriceListCode, origin?.Status);
    }

    public Task<AppendixOption[]> Appendices(Guid contract, CancellationToken ct) =>
        (from c in db.Contracts join d in db.Set<AppendixDetails>() on c.ContractId equals d.ContractId
         where c.ParentContractId==contract && c.DocumentType==ContractDocumentType.Appendix
            && (c.Status==ContractStatus.Active || c.Status==ContractStatus.Signed || c.Status==ContractStatus.Expired)
         orderby c.ContractCode select new AppendixOption(c.ContractId,c.ContractCode,c.Title)).ToArrayAsync(ct);

    public async Task<DateBasis> Basis(Guid source, DateOnly? proposed, Guid? appendix, bool writing, CancellationToken ct)
    {
        try
        {
            if (writing) await db.Database.ExecuteSqlRawAsync("LOCK TABLE qtkd.payment_statement, qtkd.payment_statement_line IN SHARE MODE", ct);
            return await db.Database.SqlQuery<DateBasis>($"SELECT * FROM qtkd.price_date_basis({source},{proposed}::date,{appendix}::uuid)")
                .SingleOrDefaultAsync(ct) ?? throw new BusinessException("PRICE_APPENDIX_INVALID", 400);
        }
        catch (NpgsqlException) { throw new BusinessException("BILLING_SOURCE_UNAVAILABLE", 503); }
    }

    public async Task<Guid> SaveRevision(PriceRow source, PriceRow? working, RevisionRequest request, Guid actor, CancellationToken ct)
    {
        PriceList version;
        if (working is null)
        {
            version = db.Add(new PriceList
            {
                PriceListId = Guid.NewGuid(),
                PriceListCode = await PriceListRepository.NextCode(db, ct),
                ContractId = source.ContractId,
                ParentPriceListId = source.Id,
                OwnerId = actor,
                CreatedBy = actor,
                Status = PriceListStatus.Draft,
                VersionNo = source.Version + 1
            }).Entity;
        }
        else
        {
            version = await Lists.SingleAsync(p => p.PriceListId == working.Id, ct);
            version.Version++;
        }

        version.EffectiveFrom = request.From;
        version.EffectiveTo = request.To;
        version.AdjustmentReason = request.Reason!.Trim();
        version.AppendixContractId = request.AppendixId;

        var rates = request.Rates!.ToDictionary(l => (l.ServiceId, l.AreaId), l => l.Price);
        var origin = working?.Id ?? source.Id;
        var lines = await Lines.Where(l => l.PriceListId == origin).ToListAsync(ct);
        foreach (var line in lines)
        {
            var target = line;
            if (working is null)
            {
                target = db.Add(new PriceListLine
                {
                    PriceListId = version.PriceListId,
                    ContractItemId = line.ContractItemId,
                    ContractId = line.ContractId,
                    TaxRate = line.TaxRate,
                    ServiceId = line.ServiceId,
                    AreaId = line.AreaId,
                    Unit = line.Unit
                }).Entity;
            }
            target.UnitPrice = rates[(line.ServiceId, line.AreaId)];
        }

        db.Add(new AuditLog
        {
            ActorId = actor,
            EntityId = version.PriceListId,
            EntityType = "PriceList",
            Action = working is null ? "PRICE_REVISION_CREATED" : "PRICE_REVISION_UPDATED",
            ActedAt = DateTime.UtcNow,
            Note = version.AdjustmentReason,
            ValueAfter = JsonSerializer.Serialize(new
            {
                source = source.Id, version.VersionNo, version.EffectiveFrom, version.EffectiveTo, version.AppendixContractId, request.Rates
            })
        });
        await db.SaveChangesAsync(ct);
        return version.PriceListId;
    }

    public async Task Cancel(PriceRow row, string reason, Guid actor, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await Lists.Where(p => p.PriceListId == row.Id).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, PriceListStatus.Cancelled).SetProperty(p => p.CancelledAt, now)
            .SetProperty(p => p.CancelledBy, actor).SetProperty(p => p.CancellationReason, reason), ct);
        db.Add(new AuditLog { ActorId = actor, EntityType = "PriceList", EntityId = row.Id, Action = "PRICE_CANCELLED",
            StatusBefore = row.Status, StatusAfter = "Cancelled", Note = reason, ActedAt = now });
        await db.SaveChangesAsync(ct);
    }

    public async Task SelectRecipient(PriceRow row, Guid person, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM qtkd.customer_contact WHERE contact_id={person} FOR SHARE",ct);
        if (!await db.Set<CustomerContactPerson>().AnyAsync(c => c.CustomerId==row.CustomerId && c.Id==person && c.RemovedAt==null,ct))
            throw new BusinessException("PRICE_RESELECT_CONTACT",409);
        if (await db.Set<MailOutbox>().AnyAsync(d => d.PriceListId==row.Id && d.Purpose=="PriceListOfficial" && d.Party=="customer" && (d.State=="Sent" || d.State=="Pending" || d.State=="Blocked"),ct))
            throw new BusinessException("PRICE_ALREADY_SENT",409);
        await Lists.Where(p=>p.PriceListId==row.Id).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.RecipientContactId,person),ct);
    }

    public async Task ToAccounting(PriceRow row, AccountingRequest request, Guid actor, string key, CancellationToken ct)
    {
        var eventKey = $"price:refer:{actor}:{key}";
        var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { row.Id, request })));
        const string operation = "price:refer";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({eventKey},0))",ct);
        var prior = await db.Set<IdempotencyRequest>().FindAsync([actor,operation,key],ct);
        if (prior is not null)
        {
            if (prior.Fingerprint!=fingerprint) throw new BusinessException("IDEMPOTENCY_KEY_REUSED",409);
            return;
        }
        string? serviceName;
        try
        {
            serviceName = await db.Database.SqlQuery<string>($"""
                SELECT s.service_name AS "Value"
                FROM qtkd.price_billed_periods({row.SourceId ?? row.Id}, {row.From}) AS billed
                JOIN qtkd.service AS s ON s.service_id = billed.service_id
                WHERE billed.period = {request.Period} AND billed.service_id = {request.ServiceId}
                """).SingleOrDefaultAsync(ct);
        }
        catch (NpgsqlException) { throw new BusinessException("BILLING_SOURCE_UNAVAILABLE", 503); }
        if (serviceName is null) throw new BusinessException("PRICE_PERIOD_NOT_BILLED", 409);
        var message = $"Đề nghị áp giá vào kỳ {request.Period} · {row.ContractCode} · {serviceName}. {request.Reason}. Căn cứ: {request.Basis}";
        var count=await db.Database.SqlQuery<int>($"SELECT qtkd.price_accounting_notice({row.Id},{eventKey},{message}) AS \"Value\"").SingleAsync(ct);
        if (count==0) throw new BusinessException("ACCOUNTING_UNAVAILABLE",503);
        db.Add(new AuditLog { ActorId=actor,EntityId=row.Id,EntityType="PriceList",Action="PRICE_ACCOUNTING_REQUEST",ActedAt=DateTime.UtcNow,Note=message });
        db.Add(new IdempotencyRequest { ActorId=actor, Operation=operation, Key=key, Fingerprint=fingerprint, Response="{}", CreatedAt=DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }

    public async Task ProcessDue(CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT qtkd.retry_price_accounting_notices()", ct);
        await db.Database.ExecuteSqlRawAsync("SELECT qtkd.price_calendar_tick()", ct);
        await DeliverStatusNotices(ct);
        await db.Database.ExecuteSqlRawAsync("""
            SELECT qtkd.reconcile_price_billing(entity_id,(value_after->>'through')::date)
            FROM qtkd.audit_log pending
            WHERE entity_type='PriceList' AND action='PRICE_BILLING_PENDING'
              AND NOT EXISTS (SELECT 1 FROM qtkd.audit_log done WHERE done.entity_id=pending.entity_id
                  AND done.entity_type='PriceList' AND done.action='PRICE_BILLING_CHECKED')
            ORDER BY entity_id
            """, ct);
        var due = await db.Database.SqlQuery<Guid>($"""
            SELECT price_list_id AS "Value" FROM qtkd.price_list p WHERE status='Approved'
              AND effective_from <= (clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date
              AND (SELECT count(*) FROM qtkd.price_delivery_receipt d WHERE d.price_list_id=p.price_list_id)=2
            ORDER BY contract_id,version_no
            """).ToListAsync(ct);
        foreach (var id in due)
        {
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    SELECT qtkd.apply_price_version({id},(clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date)
                    """, ct);
            }
            catch (NpgsqlException error) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Retrying price version {PriceId} after database error {SqlState}", id, error.SqlState);
            }
        }
    }
}
