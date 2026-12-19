using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using AreaService = QTKD.Domain.Entities.AreaService;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;
using UserAccount = QTKD.Domain.Identity.UserAccount;

namespace QTKD.Infrastructure.Repositories;

public sealed class AppendixRepository(QtkdDbContext db, IContractRepository contracts, IContractManagementRepository management,
    IAppendixEffectivity effectivity) : IAppendixRepository
{
    public async Task<IReadOnlyDictionary<string, string>> CatalogNamesAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        var services = await db.Services.AsNoTracking().Where(s => codes.Contains(s.ServiceCode)).Select(s => new { Code = "service:" + s.ServiceCode, Name = s.ServiceName }).ToListAsync(ct);
        var areas = await db.Set<Area>().AsNoTracking().Where(a => codes.Contains(a.AreaCode)).Select(a => new { Code = "area:" + a.AreaCode, Name = a.AreaName }).ToListAsync(ct);
        return services.Concat(areas).GroupBy(x => x.Code).ToDictionary(g => g.Key, g => g.First().Name);
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private IQueryable<Contract> Scoped(Actor actor)
    {
        var source = db.Contracts.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Appendix);
        return actor.Role switch
        {
            "SalesStaff" => source.Where(c => c.OwnerId == actor.Id),
            "SalesManager" when actor.ManagedDepartmentId is Guid department => source.Where(c => c.OwningDepartmentId == department),
            // Assignment on one appendix also grants reading its sibling appendices.
            // The board and the legal manager read every document; writing still needs ownership or an assignment.
            "BoardMember" or "BoardChair" or "LegalManager" => source,
            "LegalStaff" => source.Where(c => db.Contracts.Any(a => a.DocumentType == ContractDocumentType.Appendix
                && a.ParentContractId == c.ParentContractId && db.Set<ApprovalRound>().Any(r => r.ContractId == a.ContractId
                    && db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == actor.Id)))),
            _ => source.Where(c => false)
        };
    }

    public Task<ContractRecord?> ParentAsync(Actor actor, string code, bool forUpdate, CancellationToken ct) =>
        forUpdate ? management.LockAsync(actor, code, ct) : contracts.FindAsync(actor, code, ct);

    public async Task<AppendixDocument?> GetAsync(Actor actor, string code, bool forUpdate, CancellationToken ct)
    {
        var row = await Scoped(actor).SingleOrDefaultAsync(c => c.ContractCode == code, ct);
        if (row == null) return null;
        // Parent first is the common ordering for every operation that reserves an amendment interval.
        if (forUpdate)
        {
            await db.Contracts.Where(c => c.ContractId == row.ParentContractId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
            await db.Contracts.Where(c => c.ContractId == row.ContractId).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
            row = await Scoped(actor).SingleOrDefaultAsync(c => c.ContractCode == code, ct);
            if (row == null) return null;
        }
        return await Read(row, ct);
    }

    private async Task<AppendixDocument> Read(Contract row, CancellationToken ct)
    {
        var parent = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == row.ParentContractId && c.DocumentType == ContractDocumentType.Contract, ct);
        var detail = await db.Set<AppendixDetails>().AsNoTracking().SingleOrDefaultAsync(d => d.ContractId == row.ContractId, ct)
            ?? throw new BusinessException("APPENDIX_DETAILS_UNAVAILABLE", 409,
                new { message = "Phụ lục cũ chưa có dữ liệu điều chỉnh có cấu trúc; cần bổ sung từ nguồn gốc trước khi xử lý." });
        var owner = await db.Set<UserAccount>().AsNoTracking().Where(u => u.UserId == row.OwnerId).Select(u => u.FullName).SingleAsync(ct);
        var creator = await db.Set<UserAccount>().AsNoTracking().Where(u => u.UserId == detail.CreatedBy).Select(u => u.FullName).SingleAsync(ct);
        var customer = await db.Set<Customer>().AsNoTracking().SingleAsync(c => c.CustomerId == row.CustomerId, ct);
        var attachments = await db.Set<Attachment>().AsNoTracking().Where(f => f.ContractId == row.ContractId).OrderBy(f => f.UploadedAt)
            .Select(f => new ContractAttachmentRecord(f.AttachmentId, f.FileName, f.FileSize)).ToListAsync(ct);
        var rounds = await db.Set<ApprovalRound>().AsNoTracking().Where(r => r.ContractId == row.ContractId).OrderBy(r => r.RoundNo).ToListAsync(ct);
        var approval = new List<ApprovalRoundRecord>();
        foreach (var r in rounds)
        {
            var submittedBy = await db.Set<UserAccount>().Where(u => u.UserId == r.SubmittedBy).Select(u => u.FullName).SingleAsync(ct);
            var steps = await (from s in db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == r.RoundId)
                               from a in db.Set<UserAccount>().Where(u => u.UserId == s.AssigneeId).DefaultIfEmpty()
                               from d in db.Set<UserAccount>().Where(u => u.UserId == s.DecidedBy).DefaultIfEmpty()
                               orderby s.StepOrder
                               select new ApprovalStepRecord(s.StepId, s.StepOrder, s.StepName, s.AssigneeId, a == null ? null : a.FullName,
                                   a == null ? null : a.Role.ToString(), s.AssignedAt, s.AcceptedAt, s.StepStatus.ToString(), s.Decision == null ? null : s.Decision.ToString(), d == null ? null : d.FullName, s.DecidedAt, s.Comment)).ToListAsync(ct);
            var log = await ApprovalLogOf(row.ContractId, r.RoundId, steps.Select(s => s.Id).ToHashSet(), ct);
            approval.Add(new(r.RoundId, r.RoundNo, r.SubmittedBy, submittedBy, r.SubmittedAt, r.RecordVersion, r.RecordSnapshot, r.EndedAt, r.Result.ToString(), steps, log, r.EndReason));
        }
        var history = await (from a in db.Set<AuditLog>().AsNoTracking().Where(a => a.EntityType == "Contract" && a.EntityId == row.ContractId)
                             from u in db.Set<UserAccount>().Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
                             orderby a.ActedAt
                             select new ContractHistoryRecord(a.ActedAt, a.Action, u == null ? null : u.FullName, a.ValueAfter, a.Note, a.StatusBefore, a.StatusAfter)).ToListAsync(ct);
        var cancellation = row.CancelledAt is DateTime at ? new ContractCancellationRecord(await db.Set<UserAccount>().Where(u => u.UserId == row.CancelledBy).Select(u => u.FullName).SingleOrDefaultAsync(ct), at, row.CancellationReason) : null;
        var last = approval.SelectMany(r => r.Steps).Where(s => s.Decision is "RequestRevision" or "Reject").OrderByDescending(s => s.DecidedAt).FirstOrDefault();
        var record = new ContractRecord(row.ContractId, row.ContractCode, row.Title, row.ContractType, row.SourceMode, row.TemplateCode,
            row.StartDate, row.EndDate, row.ContractValue, row.PaymentTerms, row.Content, row.Status.ToString(), row.OwnerId, owner,
            row.OwningDepartmentId, customer.CustomerCode, customer.CustomerName, row.CustomerSnapshot, row.Version, row.CreatedAt, row.UpdatedAt,
            [], attachments, approval, [], cancellation, last == null ? null : new ApprovalDecisionRecord(last.Label, last.DecidedByName ?? "", last.DecidedAt, last.Comment), history);
        return new(record, detail, new(parent.ContractId, parent.ContractCode, parent.Title, customer.CustomerName, parent.ContractType, parent.Status.ToString(), parent.StartDate, parent.EndDate, parent.Version), creator);
    }

    // Match main's contract mapper: approval/assignment events belong to the round of their step;
    // assignments show the resolved assignee name and do not masquerade as status transitions.
    private async Task<IReadOnlyList<ApprovalLogRecord>> ApprovalLogOf(Guid contractId, Guid roundId, HashSet<Guid> stepIds, CancellationToken ct)
    {
        var users = db.Set<UserAccount>().AsNoTracking();
        var rows = await (from a in db.Set<AuditLog>().AsNoTracking()
                          where a.EntityId == contractId && (a.EntityType == "ContractApproval" || a.EntityType == "ContractApprovalAssignment")
                          from u in users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
                          orderby a.ActedAt
                          select new { a.ActedAt, a.EntityType, a.Action, ActorName = u == null ? null : u.FullName, a.StatusBefore, a.StatusAfter, a.ValueAfter, a.Note }).ToListAsync(ct);
        var parsed = rows.Select(r =>
        {
            var value = r.ValueAfter is null ? null : JsonNode.Parse(r.ValueAfter);
            return (Row: r, StepId: Id(value?["stepId"]), RoundId: Id(value?["roundId"]), AssigneeId: Id(value?["assigneeId"]));
        }).Where(r => r.StepId is Guid step && stepIds.Contains(step) && (r.RoundId is null || r.RoundId == roundId)).ToList();
        var assigneeIds = parsed.Where(p => p.AssigneeId is not null).Select(p => p.AssigneeId!.Value).Distinct().ToList();
        var names = await users.Where(u => assigneeIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);
        return parsed.Select(p =>
        {
            var r = p.Row;
            var assignment = r.EntityType == "ContractApprovalAssignment";
            var note = assignment ? p.AssigneeId is Guid id && names.TryGetValue(id, out var name) ? $"Giao cho {name}" : null : r.Note;
            return new ApprovalLogRecord(r.ActedAt, p.StepId, r.Action, r.ActorName,
                assignment ? null : r.StatusBefore, assignment ? null : r.StatusAfter, note);
        }).ToList();
    }
    private static Guid? Id(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : null;

    private IQueryable<Contract> Filter(Actor actor, AppendixQuery q)
    {
        // Legacy demo appendices have no structured adjustments. Keep their metadata in the combined
        // contract list, without inventing adjustment types or failing this whole structured list.
        var source = Scoped(actor).Where(c => db.Set<AppendixDetails>().Any(d => d.ContractId == c.ContractId));
        if (!string.IsNullOrWhiteSpace(q.Keyword))
        {
            var text = "%" + q.Keyword.Trim() + "%";
            source = source.Where(c => EF.Functions.ILike(c.Title, text) || EF.Functions.ILike(c.ContractCode, text) || db.Set<Customer>().Any(u => u.CustomerId == c.CustomerId && EF.Functions.ILike(u.CustomerName, text)));
        }
        if (!string.IsNullOrEmpty(q.Status)) { var status = Enum.Parse<ContractStatus>(q.Status.Replace("-", ""), true); source = source.Where(c => c.Status == status); }
        if (!string.IsNullOrEmpty(q.ParentCode)) source = source.Where(c => db.Contracts.Any(p => p.ContractId == c.ParentContractId && p.ContractCode == q.ParentCode));
        if (!string.IsNullOrEmpty(q.CustomerCode)) source = source.Where(c => db.Set<Customer>().Any(p => p.CustomerId == c.CustomerId && p.CustomerCode == q.CustomerCode));
        if (q.OwnerId is Guid owner) source = source.Where(c => c.OwnerId == owner);
        if (q.EffectiveTo is DateOnly to) source = source.Where(c => c.StartDate <= to);
        if (!string.IsNullOrEmpty(q.AreaCode)) source = source.Where(c => db.Set<ContractItem>().Any(i => i.ContractId == c.ContractId && db.Set<Area>().Any(a => a.AreaId == i.AreaId && a.AreaCode == q.AreaCode)));
        return source;
    }
    private async Task<IQueryable<Contract>> DateFiltered(Actor actor, AppendixQuery query, CancellationToken ct)
    {
        var source = Filter(actor, query);
        if (query.EffectiveFrom is not DateOnly from) return source;
        var dates = await (from c in source
                           join d in db.Set<AppendixDetails>().AsNoTracking() on c.ContractId equals d.ContractId
                           select new { c.ContractId, c.ParentContractId, c.Status, d.EffectiveFrom, d.ApplicableUntil }).ToListAsync(ct);
        var ends = await effectivity.ResolveAppendixEndsAsync(dates.Select(row =>
            (row.ParentContractId!.Value, row.Status.ToString(), row.EffectiveFrom, row.ApplicableUntil)).ToList(), ct);
        var included = dates.Where((row, i) => ends[i] >= from).Select(row => row.ContractId).ToList();
        return source.Where(c => included.Contains(c.ContractId));
    }
    public async Task<int> CountAsync(Actor actor, AppendixQuery query, CancellationToken ct) =>
        await (await DateFiltered(actor, query, ct)).CountAsync(ct);
    public async Task<IReadOnlyList<AppendixDocument>> ListAsync(Actor actor, AppendixQuery query, CancellationToken ct)
    {
        // Summary rows only: rounds, attachments and history are loaded by Read() for the detail view.
        var page = (await DateFiltered(actor, query, ct)).OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.ContractId)
            .Skip((query.Page - 1) * query.Size).Take(query.Size);
        var rows = await (from row in page
                          join parent in db.Contracts on row.ParentContractId equals parent.ContractId
                          join customer in db.Set<Customer>() on row.CustomerId equals customer.CustomerId
                          join owner in db.Set<UserAccount>() on row.OwnerId equals owner.UserId
                          from detail in db.Set<AppendixDetails>().Where(d => d.ContractId == row.ContractId).DefaultIfEmpty()
                          from creator in db.Set<UserAccount>().Where(u => detail != null && u.UserId == detail.CreatedBy).DefaultIfEmpty()
                          orderby row.UpdatedAt descending, row.ContractId
                          select new { row, parent, customer.CustomerCode, customer.CustomerName, OwnerName = owner.FullName, detail, CreatorName = creator == null ? null : creator.FullName })
            .AsNoTracking().ToListAsync(ct);
        return rows.Select(r =>
        {
            var detail = r.detail ?? throw new BusinessException("APPENDIX_DETAILS_UNAVAILABLE", 409,
                new { message = "Phụ lục cũ chưa có dữ liệu điều chỉnh có cấu trúc; cần bổ sung từ nguồn gốc trước khi xử lý." });
            var row = r.row;
            var record = new ContractRecord(row.ContractId, row.ContractCode, row.Title, row.ContractType, row.SourceMode, row.TemplateCode,
                row.StartDate, row.EndDate, row.ContractValue, row.PaymentTerms, row.Content, row.Status.ToString(), row.OwnerId, r.OwnerName,
                row.OwningDepartmentId, r.CustomerCode, r.CustomerName, row.CustomerSnapshot, row.Version, row.CreatedAt, row.UpdatedAt,
                [], [], [], [], null, null, []);
            return new AppendixDocument(record, detail, new(r.parent.ContractId, r.parent.ContractCode, r.parent.Title, r.CustomerName,
                r.parent.ContractType, r.parent.Status.ToString(), r.parent.StartDate, r.parent.EndDate, r.parent.Version), r.CreatorName ?? "");
        }).ToList();
    }

    public async Task<string> SaveAsync(Actor actor, ContractRecord parent, AppendixDocument? current, AppendixDraft draft, DateOnly originalEnd, CancellationToken ct)
    {
        await ValidateCatalog(draft, false, ct);
        var entity = current == null ? new Contract
        {
            ContractId = Guid.NewGuid(), ContractCode = await NextCode(ct), DocumentType = ContractDocumentType.Appendix,
            ParentContractId = parent.Id, CustomerId = await db.Contracts.Where(p => p.ContractId == parent.Id).Select(p => p.CustomerId).SingleAsync(ct),
            OwnerId = actor.Id, OwningDepartmentId = actor.DepartmentId, Status = ContractStatus.Draft, Version = 1,
            SourceMode = "blank", CustomerSnapshot = parent.CustomerSnapshot, ContractType = parent.ContractType,
            ContractValue = parent.Value, PaymentTerms = parent.PaymentTerms
        } : await db.Contracts.SingleAsync(c => c.ContractId == current.Document.Id, ct);
        if (current != null) { await db.Entry(entity).ReloadAsync(ct); entity.Version++; }
        entity.Title = draft.Title.Trim();
        entity.StartDate = DateOnly.ParseExact(draft.EffectiveFrom, "yyyy-MM-dd");
        entity.EndDate = draft.ApplicableUntil == null ? draft.NewContractEndDate == null ? originalEnd : DateOnly.ParseExact(draft.NewContractEndDate, "yyyy-MM-dd") : DateOnly.ParseExact(draft.ApplicableUntil, "yyyy-MM-dd");
        entity.Content = JsonSerializer.Serialize(draft, Web);
        if (current == null) db.Add(entity);
        var detail = current == null ? new AppendixDetails { ContractId = entity.ContractId, CreatedBy = actor.Id } : await db.Set<AppendixDetails>().SingleAsync(d => d.ContractId == entity.ContractId, ct);
        detail.AdjustmentTypes = JsonSerializer.Serialize(draft.AdjustmentTypes, Web);
        detail.EffectiveFrom = entity.StartDate;
        detail.ApplicableUntil = draft.ApplicableUntil == null ? null : DateOnly.ParseExact(draft.ApplicableUntil, "yyyy-MM-dd");
        detail.OriginalEndDate = draft.ExtensionBaseEndDate == null ? null : DateOnly.ParseExact(draft.ExtensionBaseEndDate, "yyyy-MM-dd");
        detail.NewContractEndDate = draft.NewContractEndDate == null ? null : DateOnly.ParseExact(draft.NewContractEndDate, "yyyy-MM-dd");
        detail.ServiceChanges = JsonSerializer.Serialize(draft.ServiceChanges, Web);
        detail.TermsBefore = draft.TermsBefore?.Trim(); detail.TermsAfter = draft.TermsAfter?.Trim();
        detail.OtherName = draft.OtherName?.Trim(); detail.OtherBefore = draft.OtherBefore?.Trim(); detail.OtherAfter = draft.OtherAfter?.Trim(); detail.Reason = draft.Reason.Trim();
        if (current == null) db.Add(detail);
        await db.SaveChangesAsync(ct);
        // Items that price lines already use are kept, so editing the appendix does not orphan its price lists.
        var existing = await db.Set<ContractItem>().Where(i => i.ContractId == entity.ContractId).ToListAsync(ct);
        var wanted = new List<ContractItem>();
        foreach (var change in draft.ServiceChanges)
        {
            var serviceId = await db.Set<Service>().Where(s => s.ServiceCode == change.ServiceCode).Select(s => s.ServiceId).SingleAsync(ct);
            var area = change.AreaCode == null ? null : await db.Set<Area>().AsNoTracking().SingleAsync(a => a.AreaCode == change.AreaCode, ct);
            wanted.Add(new ContractItem { ContractId = entity.ContractId, ServiceId = serviceId, AreaId = area?.AreaId, AreaNameSnapshot = area?.AreaName ?? "" });
        }
        var stale = existing.Where(i => !wanted.Any(w => w.ServiceId == i.ServiceId && w.AreaId == i.AreaId)).ToList();
        var staleIds = stale.Select(i => i.ItemId).ToList();
        if (await db.Set<PriceListLine>().AnyAsync(l => staleIds.Contains(l.ContractItemId), ct))
            throw new BusinessException("APPENDIX_PRICE_IN_USE", 409, new { message = "Dịch vụ bị bỏ khỏi phụ lục đang có trong bảng giá đi kèm; hủy bảng giá đó trước." });
        db.RemoveRange(stale);
        var added = wanted.Where(w => !existing.Any(i => i.ServiceId == w.ServiceId && i.AreaId == w.AreaId)).ToList();
        db.AddRange(added);
        var addedCodes = draft.ServiceChanges.Where(c => c.Operation == "add").Select(c => c.ServiceCode).ToList();
        var addedServices = await db.Set<Service>().Where(s => addedCodes.Contains(s.ServiceCode)).Select(s => s.ServiceId).ToListAsync(ct);
        await ContractAreaRepository.NotifyPendingAsync(db, entity, added.Where(i => addedServices.Contains(i.ServiceId)).ToList(), ct);
        await db.SaveChangesAsync(ct);
        return entity.ContractCode;
    }
    private async Task<string> NextCode(CancellationToken ct)
    {
        try
        {
            var number = await db.NextValueAsync("appendix_code_seq", ct);
            return "PL-" + number.ToString("D6", CultureInfo.InvariantCulture);
        }
        catch (Npgsql.PostgresException error) when (error.SqlState == "2200H")
        {
            throw new BusinessException("APPENDIX_CODE_EXHAUSTED", 409);
        }
    }
    public async Task CheckResubmissionAsync(Guid appendixId, AppendixDraft draft, CancellationToken ct)
    {
        var current = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == appendixId, ct);
        var running = await db.Contracts.Where(c => c.ParentContractId == current.ParentContractId && c.ContractId != appendixId &&
            (c.Status == ContractStatus.Submitted || c.Status == ContractStatus.UnderReview)).Select(c => c.ContractCode).FirstOrDefaultAsync(ct);
        if (running != null) throw new BusinessException("APPENDIX_REVIEW_RUNNING", 409, new { appendixCode = running });
        if (!await db.Set<Customer>().AnyAsync(c => c.CustomerId == current.CustomerId && c.Status == ActiveStatus.Active, ct))
            throw new BusinessException("CUSTOMER_SUSPENDED");
        await ValidateCatalog(draft, true, ct);
    }

    private static readonly PriceListStatus[] LivePrice = [PriceListStatus.Draft, PriceListStatus.RevisionRequested, PriceListStatus.Submitted,
        PriceListStatus.UnderReview, PriceListStatus.Approved, PriceListStatus.Effective];

    /// <summary>Services the appendix adds that neither its own price lists nor the decided lists of the contract price.</summary>
    public async Task<IReadOnlyList<string>> UnpricedAdditionsAsync(Guid appendixId, AppendixDraft draft, CancellationToken ct)
    {
        var parentId = await db.Contracts.Where(c => c.ContractId == appendixId).Select(c => c.ParentContractId).SingleAsync(ct);
        var start = DateOnly.ParseExact(draft.EffectiveFrom, "yyyy-MM-dd");
        var priced = await (from l in db.Set<PriceListLine>().AsNoTracking()
                            join p in db.Set<PriceList>().AsNoTracking() on l.PriceListId equals p.PriceListId
                            join s in db.Set<Service>().AsNoTracking() on l.ServiceId equals s.ServiceId
                            join a in db.Set<Area>().AsNoTracking() on l.AreaId equals a.AreaId into areas
                            from a in areas.DefaultIfEmpty()
                            where p.AppendixContractId == appendixId && LivePrice.Contains(p.Status) ||
                                p.ContractId == parentId && l.AreaId == null && p.EffectiveTo >= start &&
                                (p.Status == PriceListStatus.Approved || p.Status == PriceListStatus.Effective)
                            select new { s.ServiceCode, AreaCode = a == null ? null : a.AreaCode }).ToListAsync(ct);
        return draft.ServiceChanges.Where(c => c.Operation == "add" &&
                !priced.Any(p => p.ServiceCode == c.ServiceCode && (p.AreaCode == null || p.AreaCode == c.AreaCode)))
            .Select(c => c.ServiceCode).Distinct().ToList();
    }

    private async Task ValidateCatalog(AppendixDraft draft, bool submitting, CancellationToken ct)
    {
        var inactive = new List<string>();
        var unassigned = new List<string>();
        foreach (var change in draft.ServiceChanges.OrderBy(c => c.ServiceCode, StringComparer.Ordinal).ThenBy(c => c.AreaCode, StringComparer.Ordinal))
        {
            var service = (await db.Set<Service>().AsNoTracking().Where(s => s.ServiceCode == change.ServiceCode).ForShare().ToListAsync(ct)).SingleOrDefault();
            if (service == null) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { serviceChanges = "Dịch vụ không tồn tại." } });
            // Existing pairs are validated against the contract's service timeline by AppendixEffectivity.
            // Removing a historical pair must remain possible if its catalog area/link was retired.
            if (change.Operation == "remove" || !submitting) continue;
            if (service.RequiresArea && string.IsNullOrWhiteSpace(change.AreaCode)) { unassigned.Add($"Khu vực thực hiện của \"{service.ServiceName}\" (chờ Trưởng phòng Khai thác gán)"); continue; }
            if (change.AreaCode == null) continue;
            var chain = await AreaChains.LockAsync(db, change.AreaCode, ct);
            var area = chain.SingleOrDefault(a => a.AreaCode == change.AreaCode);
            if (area == null || chain.Any(a => a.Status != AreaStatus.Active)) { inactive.Add($"{service.ServiceName} · {change.AreaCode}"); continue; }
            var link = (await db.Set<AreaService>().AsNoTracking().Where(l => l.ServiceId == service.ServiceId && l.AreaId == area.AreaId)
                .ForShare().ToListAsync(ct)).SingleOrDefault();
            if (link == null) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { serviceChanges = "Dịch vụ không khả dụng tại khu vực đã chọn." } });
        }
        if (unassigned.Count > 0) throw new BusinessException("MISSING", 409, new { items = unassigned });
        if (inactive.Count > 0) throw new BusinessException("AREA_INACTIVE", 409, new { items = inactive });
    }
    public async Task CancelAsync(Guid id, Actor actor, string reason, CancellationToken ct)
    {
        var row = await db.Contracts.SingleAsync(c => c.ContractId == id, ct);
        await db.Entry(row).ReloadAsync(ct);
        row.Status = ContractStatus.Cancelled; row.CancelledBy = actor.Id; row.CancelledAt = DateTime.UtcNow; row.CancellationReason = reason.Trim(); row.Version++;
        await db.SaveChangesAsync(ct);
        var cancelledAt = row.CancelledAt;
        await db.Set<PriceList>().Where(p => p.AppendixContractId == id &&
                (p.Status == PriceListStatus.Draft || p.Status == PriceListStatus.RevisionRequested || p.Status == PriceListStatus.Rejected))
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PriceListStatus.Cancelled).SetProperty(p => p.CancelledBy, actor.Id)
                .SetProperty(p => p.CancelledAt, cancelledAt).SetProperty(p => p.CancellationReason, "Phụ lục đã hủy."), ct);
    }

    public async Task<JsonObject> OptionsAsync(CancellationToken ct)
    {
        var services = await db.Set<Service>().AsNoTracking().OrderBy(s => s.ServiceCode).Select(s => new { s.ServiceCode, s.ServiceName, s.RequiresArea, s.Unit }).ToListAsync(ct);
        var areas = await db.Set<Area>().AsNoTracking().ToListAsync(ct);
        var byId = areas.ToDictionary(a => a.AreaId);
        bool Active(Area a)
        {
            var seen = new HashSet<Guid>();
            while (seen.Add(a.AreaId) && a.Status == AreaStatus.Active)
            {
                if (a.ParentAreaId == null) return true;
                if (!byId.TryGetValue(a.ParentAreaId.Value, out a!)) return false;
            }
            return false;
        }
        var activeIds = areas.Where(Active).Select(a => a.AreaId).ToArray();
        var links = await (from link in db.Set<AreaService>().AsNoTracking()
                           join area in db.Set<Area>().AsNoTracking() on link.AreaId equals area.AreaId
                           join service in db.Set<Service>().AsNoTracking() on link.ServiceId equals service.ServiceId
                           where activeIds.Contains(area.AreaId)
                           select new { service.ServiceCode, area.AreaCode, area.AreaName }).ToListAsync(ct);
        return JsonSerializer.SerializeToNode(new { adjustmentTypes = AppendixValidator.Types.Select(t => new { code = t.Key, name = t.Value }), services, serviceAreas = links }, Web)!.AsObject();
    }
}
