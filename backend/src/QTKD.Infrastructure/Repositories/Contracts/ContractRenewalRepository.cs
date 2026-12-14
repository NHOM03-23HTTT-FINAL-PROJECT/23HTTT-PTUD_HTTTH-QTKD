using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts.Renewals;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories.Contracts;

public sealed class ContractRenewalRepository(QtkdDbContext db, AppendixEffectivity effectivity, TimeProvider clock) : IContractRenewalRepository
{
    private DateOnly Today => ContractCalendar.Today(clock);

    public Task<RenewalContract?> ContractAsync(string code, bool lockRow, CancellationToken ct) =>
        Contract(db.Contracts.Where(c => c.ContractCode == code && c.DocumentType == ContractDocumentType.Contract), lockRow, ct);

    public Task<RenewalContract?> ContractAsync(Guid id, bool lockRow, CancellationToken ct) =>
        Contract(db.Contracts.Where(c => c.ContractId == id), lockRow, ct);

    private async Task<RenewalContract?> Contract(IQueryable<Contract> source, bool lockRow, CancellationToken ct)
    {
        if (lockRow && await source.Select(c => (Guid?)c.ContractId).FirstOrDefaultAsync(ct) is Guid id)
            await db.Contracts.Where(c => c.ContractId == id).ForUpdate().AsNoTracking().ToListAsync(ct);
        var row = await (from c in source.AsNoTracking()
                         join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
                         join owner in db.UserAccounts.AsNoTracking() on c.OwnerId equals owner.UserId
                         select new { Contract = c, customer.CustomerCode, customer.CustomerName, OwnerName = owner.FullName }).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        var c0 = row.Contract;
        var end = c0.DocumentType == ContractDocumentType.Contract ? await effectivity.EffectiveEndAsync(c0.ContractId, Today, ct) : c0.EndDate;
        return new RenewalContract(c0.ContractId, c0.ContractCode, c0.Title, row.CustomerCode, row.CustomerName, c0.OwnerId, row.OwnerName,
            c0.OwningDepartmentId, c0.Status.ToString(), c0.StartDate, c0.EndDate, end);
    }

    public async Task<RenewalStatusFacts> StatusAsync(RenewalContract contract, CancellationToken ct)
    {
        var effects = await effectivity.Effects(contract.Id, ct);
        var pending = effects.Where(a => a.NewEnd > contract.CurrentEnd && a.Reserves).OrderBy(a => a.NewEnd).FirstOrDefault();
        var applied = effects.Where(a => a.NewEnd == contract.CurrentEnd && a.IsSigned).FirstOrDefault();
        var shown = pending ?? (contract.CurrentEnd > contract.OriginalEnd ? applied : null);
        return new RenewalStatusFacts(pending is not null, contract.CurrentEnd > contract.OriginalEnd,
            shown is null ? null : new RenewalAppendix(shown.Id, shown.Code, contract.Id, shown.Status, true, shown.NewEnd));
    }

    public Task<RenewalProposal?> ProposalAsync(string code, CancellationToken ct) =>
        db.Set<RenewalProposal>().SingleOrDefaultAsync(p => p.ProposalCode == code, ct);

    public async Task<(RenewalContract Contract, RenewalProposal Proposal)?> LockProposalAsync(string code, CancellationToken ct)
    {
        var contractId = await db.Set<RenewalProposal>().AsNoTracking().Where(p => p.ProposalCode == code)
            .Select(p => (Guid?)p.ContractId).FirstOrDefaultAsync(ct);
        if (contractId is null || await ContractAsync(contractId.Value, true, ct) is not { } contract) return null;
        return await ProposalAsync(code, ct) is { } proposal ? (contract, proposal) : null;
    }

    public Task<RenewalProposal?> OpenProposalAsync(Guid contractId, CancellationToken ct) =>
        db.Set<RenewalProposal>().SingleOrDefaultAsync(p => p.ContractId == contractId && RenewalProposalStatus.Open.Contains(p.Status), ct);

    public Task<ContractNonRenewal?> CurrentNonRenewalAsync(Guid contractId, CancellationToken ct) =>
        db.Set<ContractNonRenewal>().SingleOrDefaultAsync(n => n.ContractId == contractId && n.SupersededAt == null, ct);

    public async Task<IReadOnlyList<Attachment>> FilesAsync(Guid proposalId, CancellationToken ct) =>
        await db.Set<Attachment>().Where(f => f.RenewalProposalId == proposalId).OrderBy(f => f.UploadedAt).ThenBy(f => f.FileName).ToListAsync(ct);

    public async Task<IReadOnlyList<RenewalHistoryItem>> HistoryAsync(Guid proposalId, CancellationToken ct) =>
        await (from log in db.Set<AuditLog>().AsNoTracking()
               where log.EntityType == "RenewalProposal" && log.EntityId == proposalId
               from user in db.UserAccounts.AsNoTracking().Where(u => u.UserId == log.ActorId).DefaultIfEmpty()
               orderby log.ActedAt descending
               select new RenewalHistoryItem(log.Action, user == null ? null : user.FullName, log.ActedAt, log.Note)).ToListAsync(ct);

    public async Task<IReadOnlyList<EndNoticeItem>> NoticesAsync(Guid contractId, CancellationToken ct)
    {
        var rows = await (from log in db.Set<AuditLog>().AsNoTracking()
                          where log.EntityType == "Contract" && log.EntityId == contractId && log.Action == EndNoticeSent
                          from user in db.UserAccounts.AsNoTracking().Where(u => u.UserId == log.ActorId).DefaultIfEmpty()
                          orderby log.ActedAt descending
                          select new { log.ActedAt, SentBy = user == null ? null : user.FullName, log.ValueAfter }).ToListAsync(ct);
        return rows.Select(r => JsonSerializer.Deserialize<SentNotice>(r.ValueAfter ?? "{}", Json) is { } n
            ? new EndNoticeItem(r.ActedAt, n.Delivered, r.SentBy, n.Recipients ?? []) : null).OfType<EndNoticeItem>().ToList();
    }

    public async Task<IReadOnlyList<NoticeRecipient>> EndNoticeRecipientsAsync(Guid contractId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var areaIds = Items(contractId).Where(i => i.AreaId != null).Select(i => i.AreaId!.Value);
        var active = db.UserAccounts.AsNoTracking().Where(u => u.Status == UserStatus.Active);
        var managers = await active.Where(u => u.Role == UserRole.OperationsManager).OrderBy(u => u.FullName)
            .Select(u => new { u.UserId, u.FullName }).ToListAsync(ct);
        var staff = await (from a in db.AreaAssignments.AsNoTracking()
                           join area in db.Areas.AsNoTracking() on a.AreaId equals area.AreaId
                           join u in active on a.UserId equals u.UserId
                           where u.Role == UserRole.OperationsStaff && areaIds.Contains(a.AreaId) && a.FromDate <= now && (a.ToDate == null || a.ToDate > now)
                           orderby area.AreaCode, u.FullName
                           select new { u.UserId, u.FullName, area.AreaCode }).ToListAsync(ct);
        var accountants = await active.Where(u => u.Role == UserRole.Accountant || u.Role == UserRole.AccountingManager).OrderBy(u => u.FullName)
            .Select(u => new { u.UserId, u.FullName }).ToListAsync(ct);
        return managers.Select(m => new NoticeRecipient(m.UserId, m.FullName, "Trưởng phòng Khai thác"))
            .Concat(staff.GroupBy(s => s.UserId).Select(g => new NoticeRecipient(g.Key, g.First().FullName,
                $"Nhân viên Khai thác phụ trách {string.Join(", ", g.Select(x => x.AreaCode).Distinct())}")))
            .Concat(accountants.Select(a => new NoticeRecipient(a.UserId, a.FullName, "Phòng Kế toán")))
            .DistinctBy(r => r.UserId).ToList();
    }

    public async Task<EndNoticeItem> AddEndNoticeAsync(RenewalContract contract, Guid? sentBy, CancellationToken ct)
    {
        var recipients = await EndNoticeRecipientsAsync(contract.Id, ct);
        var lines = await (from i in Items(contract.Id)
                           join s in db.Services.AsNoTracking() on i.ServiceId equals s.ServiceId
                           from a in db.Areas.AsNoTracking().Where(a => a.AreaId == i.AreaId).DefaultIfEmpty()
                           select new { s.ServiceName, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        var areas = lines.Where(l => l.AreaCode != null).Select(l => l.AreaCode!).Distinct().Order().ToList();
        var services = lines.Select(l => l.ServiceName).Distinct().Order().ToList();
        var content = NotificationKinds.ContractEnding(contract.Code, contract.CustomerName, contract.CurrentEnd.ToString("dd/MM/yyyy"),
            areas.Count == 0 ? "không có" : string.Join(", ", areas), services.Count == 0 ? "không có" : string.Join(", ", services));
        foreach (var r in recipients) Notify(r.UserId, contract.Id, content);
        var item = new EndNoticeItem(clock.GetUtcNow().UtcDateTime, recipients.Count > 0, null, recipients.Select(r => r.Name).ToList());
        Audit(sentBy, "Contract", contract.Id, EndNoticeSent, null, null, new SentNotice(item.Delivered, item.Recipients));
        return item;
    }

    public async Task<Guid?> SalesManagerAsync(Guid? departmentId, CancellationToken ct) =>
        departmentId is null ? null : await (from d in db.Departments.AsNoTracking()
                                             join u in db.UserAccounts.AsNoTracking() on d.ManagerId equals u.UserId
                                             where d.DepartmentId == departmentId && u.DepartmentId == d.DepartmentId &&
                                                 u.Role == UserRole.SalesManager && u.Status == UserStatus.Active
                                             select (Guid?)u.UserId).FirstOrDefaultAsync(ct);

    public async Task<RenewalAppendix?> AppendixAsync(string code, CancellationToken ct) =>
        await (from c in db.Contracts.AsNoTracking()
               join d in db.Set<AppendixDetails>().AsNoTracking() on c.ContractId equals d.ContractId
               where c.ContractCode == code && c.DocumentType == ContractDocumentType.Appendix && c.ParentContractId != null
               select new RenewalAppendix(c.ContractId, c.ContractCode, c.ParentContractId!.Value, c.Status.ToString(),
                   d.NewContractEndDate != null, d.NewContractEndDate)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PendingRenewalItem>> PendingAsync(Guid departmentId, CancellationToken ct) =>
        await (from p in db.Set<RenewalProposal>().AsNoTracking()
               join c in db.Contracts.AsNoTracking() on p.ContractId equals c.ContractId
               join customer in db.Set<Customer>().AsNoTracking() on c.CustomerId equals customer.CustomerId
               join owner in db.UserAccounts.AsNoTracking() on c.OwnerId equals owner.UserId
               where c.OwningDepartmentId == departmentId && p.Status == RenewalProposalStatus.PendingDecision
               orderby p.SubmittedAt
               select new PendingRenewalItem(p.ProposalCode, c.ContractCode, customer.CustomerName, owner.FullName, p.Status,
                   p.NewEndDate, p.OverdueDebt, p.SubmittedAt)).ToListAsync(ct);

    public async Task<string> NextCodeAsync(int year, CancellationToken ct)
    {
        var prefix = $"GH-{year}-";
        var codes = await db.Set<RenewalProposal>().AsNoTracking().Where(p => p.ProposalCode.StartsWith(prefix))
            .Select(p => p.ProposalCode).ToListAsync(ct);
        var next = codes.Select(c => int.TryParse(c[prefix.Length..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        return $"{prefix}{next:000}";
    }

    public Task<string?> UserNameAsync(Guid userId, CancellationToken ct) =>
        db.UserAccounts.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.FullName).FirstOrDefaultAsync(ct);

    public void Add(object entity) => db.Add(entity);
    public void Remove(object entity) => db.Remove(entity);

    public void Notify(Guid recipient, Guid contractId, string content) =>
        db.Notifications.Add(new Notification
        {
            RecipientId = recipient, RecordType = RecordType.Contract, RecordId = contractId, Content = content, SendStatus = SendStatus.Pending,
        });

    public void Audit(Guid? actor, string entityType, Guid entityId, string action, string? before, string? after, object? value, string? note = null) =>
        db.Add(new AuditLog
        {
            LogId = Guid.NewGuid(), EntityType = entityType, EntityId = entityId, Action = action, ActorId = actor,
            ActedAt = clock.GetUtcNow().UtcDateTime, StatusBefore = before, StatusAfter = after,
            ValueAfter = value is null ? null : JsonSerializer.Serialize(value, Json), Note = note,
        });

    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new BusinessException("CONFLICT"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "renewal_proposal_open_key" })
        { throw new BusinessException("RENEWAL_OPEN_EXISTS"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { ConstraintName: "contract_non_renewal_current_key" })
        { throw new BusinessException("NON_RENEWAL_EXISTS"); }
    }

    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await work();
        await tx.CommitAsync(ct);
        return result;
    }

    private IQueryable<ContractItem> Items(Guid contractId) =>
        db.Set<ContractItem>().AsNoTracking().Where(i => i.ContractId == contractId);

    private const string EndNoticeSent = "CONTRACT_END_NOTICE_SENT";
    private sealed record SentNotice(bool Delivered, IReadOnlyList<string>? Recipients);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
