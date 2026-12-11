using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class BillingDossierRepository(QtkdDbContext db, IHttpContextAccessor? http = null) : IBillingDossierRepository
{
    public const string Marked = "BILLING_LINE_MARKED";
    private const string Confirmed = "Confirmed";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public Task<DossierCustomerRow[]> SuspendedAsync(CancellationToken ct) =>
        db.Set<Customer>().AsNoTracking().Where(c => c.Status == ActiveStatus.Suspended)
            .OrderBy(c => c.CustomerName).ThenBy(c => c.CustomerCode)
            .Select(c => new DossierCustomerRow(c.CustomerCode, c.CustomerName, c.StatusDecidedAt, c.StatusReason)).ToArrayAsync(ct);

    public async Task<DossierCustomer?> CustomerAsync(string code, CancellationToken ct)
    {
        var c = await db.Set<Customer>().AsNoTracking().SingleOrDefaultAsync(c => c.CustomerCode == code, ct);
        return c is null ? null : new(c.CustomerId, c.CustomerCode, c.CustomerName, c.Status.ToString(), c.StatusDecisionId, c.StatusDecidedAt,
            c.StatusReason, c.StatusFollowUpPlan, c.StatusReviewMetadata);
    }

    public async Task<DossierLine[]> LinesAsync(Guid customer, Guid? decision, CancellationToken ct)
    {
        var rows = await (from l in db.Set<VolumeLine>().AsNoTracking()
                          join p in db.Set<VolumePeriod>() on l.VolumePeriodId equals p.VolumePeriodId
                          join c in db.Contracts on p.ContractId equals c.ContractId
                          join s in db.Services on l.ServiceId equals s.ServiceId
                          where c.CustomerId == customer && l.ConfirmationStatus == Confirmed
                              && (p.Status == VolumeStatus.Confirmed || p.Status == VolumeStatus.Locked)
                          orderby c.ContractCode, p.BillingPeriod, l.PerformedAt, l.VolumeLineId
                          select new { l, p.BillingPeriod, p.Status, c.ContractId, c.ContractCode, s.ServiceName }).ToListAsync(ct);
        var ids = rows.Select(r => r.l.VolumeLineId).ToArray();
        var billed = (await (from sl in db.Set<PaymentStatementLine>().AsNoTracking()
                             join st in db.Set<PaymentStatement>() on sl.StatementId equals st.StatementId
                             where ids.Contains(sl.VolumeLineId)
                             select new { sl.VolumeLineId, st.Status }).ToListAsync(ct)).ToLookup(x => x.VolumeLineId, x => x.Status);
        var files = (await db.Set<Attachment>().AsNoTracking().Where(f => f.VolumeLineId.HasValue && ids.Contains(f.VolumeLineId.Value))
            .OrderBy(f => f.UploadedAt).ToListAsync(ct)).ToLookup(f => f.VolumeLineId!.Value, f => new DossierFile(f.AttachmentId, f.FileName, f.FileSize, f.UploadedAt));
        var marks = decision is null ? new Dictionary<Guid, BillingLineMark>()
            : await db.Set<BillingLineMark>().AsNoTracking().Where(m => m.DecisionId == decision && ids.Contains(m.VolumeLineId))
                .ToDictionaryAsync(m => m.VolumeLineId, ct);
        return rows.Select(r =>
        {
            var mark = marks.GetValueOrDefault(r.l.VolumeLineId);
            return new DossierLine(r.l.VolumeLineId, r.l.RecordCode, r.ContractId, r.ContractCode, r.l.VolumePeriodId, r.BillingPeriod, r.Status,
                r.ServiceName, r.l.Unit, r.l.Quantity, r.l.PerformedAt, r.l.RecordedAt, r.l.AreaNameSnapshot, billed[r.l.VolumeLineId].ToArray(),
                files[r.l.VolumeLineId].ToArray(), mark?.Mark, mark?.Note, mark?.MarkedAt);
        }).ToArray();
    }

    public Task<DossierStatement[]> StatementsAsync(Guid customer, CancellationToken ct) =>
        (from s in db.Set<PaymentStatement>().AsNoTracking()
         join c in db.Contracts on s.ContractId equals c.ContractId
         where c.CustomerId == customer
         orderby s.CreatedAt descending, s.StatementId
         select new DossierStatement(s.StatementId, c.ContractCode, s.BillingPeriod, s.TotalAmount, s.Status, s.CreatedAt)).ToArrayAsync(ct);

    public async Task MarkAsync(Actor actor, Guid customer, Guid decision, Guid line, string mark, string? note, CancellationToken ct)
    {
        var now = await db.ClockTimestampAsync(ct);
        var existing = await db.Set<BillingLineMark>().SingleOrDefaultAsync(m => m.DecisionId == decision && m.VolumeLineId == line, ct);
        var before = existing is null ? null : JsonSerializer.Serialize(new { existing.Mark, existing.Note }, Web);
        if (existing is null)
            db.Add(existing = new BillingLineMark { MarkId = Guid.NewGuid(), CustomerId = customer, DecisionId = decision, VolumeLineId = line });
        existing.Mark = mark;
        existing.Note = note;
        existing.MarkedBy = actor.Id;
        existing.MarkedAt = now;
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = "Customer", EntityId = customer, Action = Marked, ActorId = actor.Id, ActedAt = now,
            ValueBefore = before, ValueAfter = JsonSerializer.Serialize(new { volumeLineId = line, decisionId = decision, mark, note }, Web),
            Note = note, IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString()
        });
        await db.SaveChangesAsync(ct);
    }
}
