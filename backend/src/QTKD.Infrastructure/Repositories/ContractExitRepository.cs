using System.Text.Json;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractExits;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed class ContractExitRepository(QtkdDbContext db, AppendixEffectivity effectivity, TimeProvider clock) : IContractExitRepository
{
    public async Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await action();
            await tx.CommitAsync(ct);
            return result;
        }
        catch (PostgresException error) when (error.SqlState is "40001" or "40P01")
        {
            throw new BusinessException("CONFLICT", 409);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: "40001" or "40P01" }
            or PostgresException { SqlState: "23505", ConstraintName: "contract_exit_code_key" })
        {
            throw new BusinessException("CONFLICT", 409);
        }
    }

    public async Task<string> NextCode(string prefix, CancellationToken ct)
    {
        var length = prefix.Length + 6;
        var last = await db.Set<ContractExitCase>().Where(row => row.Code.StartsWith(prefix) && row.Code.Length == length)
            .OrderByDescending(row => row.Code).Select(row => row.Code).FirstOrDefaultAsync(ct);
        var number = last is null ? 0 : int.Parse(last.AsSpan(prefix.Length), System.Globalization.CultureInfo.InvariantCulture);
        if (number >= 999999) throw new BusinessException("CONTRACT_EXIT_CODE_LIMIT", 409);
        return FormattableString.Invariant($"{prefix}{number + 1:D6}");
    }

    public Task<ContractExitParent> Parent(string code, bool locked, CancellationToken ct) =>
        Parent(db.Contracts.Where(c => c.ContractCode == code), locked, ct);

    public Task<ContractExitParent> Parent(Guid id, bool locked, CancellationToken ct) =>
        Parent(db.Contracts.Where(c => c.ContractId == id), locked, ct);

    private async Task<ContractExitParent> Parent(IQueryable<Contract> query, bool locked, CancellationToken ct)
    {
        var source = query.AsNoTracking().Where(c => c.DocumentType == ContractDocumentType.Contract);
        if (locked) await source.Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
        var parent = await (from contract in source
                            join customer in db.Set<Customer>() on contract.CustomerId equals customer.CustomerId
                            select new { contract, customer.CustomerName }).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        var row = parent.contract;
        var signature = await db.Set<SigningSession>().Where(s => s.ContractId == row.ContractId && s.Status == SigningStatus.Succeeded)
            .Select(s => s.ResultAt ?? s.CompanySignedAt).MaxAsync(ct);
        var signedOn = signature is DateTime at
            ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(at, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")))
            : (DateOnly?)null;
        var end = await effectivity.EffectiveEndAsync(row.ContractId, ContractCalendar.Today(clock), ct);
        return new(row.ContractId, row.ContractCode, row.Title, parent.CustomerName, row.OwnerId,
            row.Status.ToString().ToLowerInvariant(), row.Version, row.StartDate, end, signedOn, null);
    }

    public async Task<IReadOnlyDictionary<Guid, (string Code, string Title, string CustomerName)>> ParentNames(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        (await (from contract in db.Contracts.AsNoTracking().Where(c => ids.Contains(c.ContractId))
                join customer in db.Set<Customer>() on contract.CustomerId equals customer.CustomerId
                select new { contract.ContractId, contract.ContractCode, contract.Title, customer.CustomerName }).ToListAsync(ct))
        .ToDictionary(r => r.ContractId, r => (r.ContractCode, r.Title, r.CustomerName));

    public async Task<ContractExitCase> Find(string code, bool locked, CancellationToken ct)
    {
        var source = db.Set<ContractExitCase>().Where(c => c.Code == code);
        if (locked) await source.Select(c => c.Id).ForUpdate().ToListAsync(ct);
        return await source.Include(c => c.Tasks).Include(c => c.Files).AsSplitQuery().SingleOrDefaultAsync(ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
    }

    public Task<ContractExitCase?> Open(Guid contractId, CancellationToken ct) =>
        db.Set<ContractExitCase>().AsNoTracking().Where(c => c.ContractId == contractId &&
            !db.Contracts.Any(d => d.ContractId == c.DocumentId && d.Status == ContractStatus.Rejected))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ContractExitCase>> List(Actor actor, CancellationToken ct)
    {
        var managed = ContractExitService.ManagedStage(actor);
        return await db.Set<ContractExitCase>().AsNoTracking().Where(c => c.OwnerId == actor.Id ||
            c.Tasks.Any(t => t.AssigneeId == actor.Id || managed != null && t.Stage == managed))
            .OrderByDescending(c => c.RequestedOn).ThenBy(c => c.Code).Include(c => c.Tasks).Include(c => c.Files).AsSplitQuery().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string stage, CancellationToken ct) =>
        await db.UserAccounts.AsNoTracking().Where(u => u.DepartmentId == actor.ManagedDepartmentId &&
            u.Status == UserStatus.Active && !u.MustChangePassword &&
            (stage == "legal" && u.Role == UserRole.LegalStaff ||
             stage == "operations" && u.Role == UserRole.OperationsStaff ||
             stage == "accounting" && u.Role == UserRole.Accountant ||
             u.UserId == actor.Id && (stage == "legal" && u.Role == UserRole.LegalManager ||
                                      stage == "operations" && u.Role == UserRole.OperationsManager ||
                                      stage == "accounting" && u.Role == UserRole.AccountingManager)))
            .OrderBy(u => u.UserId != actor.Id).ThenBy(u => u.FullName)
            .Select(u => new ContractExitCandidate(u.UserId, u.UserId == actor.Id ? u.FullName + " (tôi)" : u.FullName)).ToListAsync(ct);

    public async Task NotifyStage(ContractExitCase request, string stage, CancellationToken ct)
    {
        var managers = await (from department in db.Departments
                              join user in db.UserAccounts on department.ManagerId equals (Guid?)user.UserId
                              where user.Status == UserStatus.Active &&
                                  (stage == "legal" && user.Role == UserRole.LegalManager ||
                                   stage == "operations" && user.Role == UserRole.OperationsManager ||
                                   stage == "accounting" && user.Role == UserRole.AccountingManager)
                              select user.UserId).Distinct().ToListAsync(ct);
        foreach (var manager in managers)
            Notify(request, manager, $"Cần phân công xử lý hồ sơ {request.Code}.");
    }

    public async Task<ContractExitDocument?> Document(Guid? id, CancellationToken ct)
    {
        if (id is null) return null;
        var row = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == id, ct);
        var rounds = new List<ApprovalRoundRecord>();
        foreach (var r in await db.Set<ApprovalRound>().AsNoTracking().Where(r => r.ContractId == id).OrderBy(r => r.RoundNo).ToListAsync(ct))
        {
            var submittedBy = await db.UserAccounts.Where(u => u.UserId == r.SubmittedBy).Select(u => u.FullName).SingleAsync(ct);
            var steps = await (from s in db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == r.RoundId)
                               from a in db.UserAccounts.Where(u => u.UserId == s.AssigneeId).DefaultIfEmpty()
                               from d in db.UserAccounts.Where(u => u.UserId == s.DecidedBy).DefaultIfEmpty()
                               orderby s.StepOrder
                               select new ApprovalStepRecord(s.StepId, s.StepOrder, s.StepName, s.AssigneeId, a == null ? null : a.FullName,
                                   a == null ? null : a.Role.ToString(), s.AssignedAt, s.AcceptedAt, s.StepStatus.ToString(),
                                   s.Decision == null ? null : s.Decision.ToString(), d == null ? null : d.FullName, s.DecidedAt, s.Comment)).ToListAsync(ct);
            rounds.Add(new(r.RoundId, r.RoundNo, r.SubmittedBy, submittedBy, r.SubmittedAt, r.RecordVersion, r.RecordSnapshot, r.EndedAt,
                r.Result.ToString(), steps, [], r.EndReason));
        }
        return new(row.ContractId, row.ContractCode, row.Status.ToString(), row.Version, rounds);
    }

    public async Task SubmitDocument(ContractExitCase request, Actor actor, string title, string content, decimal value, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        Contract document;
        if (request.DocumentId is Guid id)
        {
            await db.Contracts.Where(c => c.ContractId == id).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);
            document = await db.Contracts.SingleAsync(c => c.ContractId == id, ct);
            document.Version++;
        }
        else
        {
            var parent = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == request.ContractId, ct);
            document = new Contract
            {
                ContractId = Guid.NewGuid(), ContractCode = request.Code, ParentContractId = parent.ContractId,
                DocumentType = request.Kind == "cancellation" ? ContractDocumentType.CancellationAgreement : ContractDocumentType.TerminationRecord,
                CustomerId = parent.CustomerId, OwnerId = request.OwnerId, OwningDepartmentId = parent.OwningDepartmentId, Version = 1,
                SourceMode = "blank", CustomerSnapshot = parent.CustomerSnapshot, ContractType = parent.ContractType,
                PaymentTerms = parent.PaymentTerms, StartDate = request.EffectiveOn, EndDate = request.EffectiveOn, CreatedAt = now
            };
            db.Add(document);
            request.DocumentId = document.ContractId;
        }
        document.Title = title;
        document.StartDate = request.EffectiveOn;
        document.EndDate = request.EffectiveOn;
        document.Content = content;
        document.ContractValue = value;
        document.Status = ContractStatus.UnderReview;
        document.UpdatedAt = now;
        var no = (await db.Set<ApprovalRound>().Where(r => r.ContractId == document.ContractId).MaxAsync(r => (int?)r.RoundNo, ct) ?? 0) + 1;
        var roundId = Guid.NewGuid();
        db.Add(new ApprovalRound
        {
            RoundId = roundId, RecordType = DocumentRecordType.Contract, ContractId = document.ContractId,
            RecordVersion = document.Version, RoundNo = no, SubmittedBy = actor.Id, SubmittedAt = now,
            RecordSnapshot = JsonSerializer.Serialize(new
            {
                contractId = document.ContractId, code = document.ContractCode, title, documentType = document.DocumentType.ToString(),
                parentContractId = request.ContractId, content, version = document.Version,
                workflow = new { version = 1, stages = new[] { "BoardMember" } }
            })
        });
        var role = BoardApprovalPolicy.FinalSignerRole(value);
        var approver = await ContractApprovalRepository.BoardApproverAsync(db, role, ct)
            ?? throw new BusinessException("NO_BOARD_APPROVER", 409);
        db.Add(new ApprovalStep { RoundId = roundId, StepName = "Phê duyệt", StepOrder = 1,
            AssigneeId = approver, AssignedAt = now, AcceptedAt = now, StepStatus = ApprovalStepStatus.Reviewing });
        Notify(request, approver, $"Văn bản {request.Code} chờ Ban Giám đốc phê duyệt.");
    }

    public void Notify(ContractExitCase request, Guid recipient, string content) => db.Notifications.Add(new()
    {
        NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordId = request.ContractId,
        RecordType = RecordType.Contract, Content = NotificationKinds.ContractExitMessage(request.Code, content),
        CreatedAt = clock.GetUtcNow().UtcDateTime
    });

    public void Audit(ContractExitCase request, Actor actor, string action) => db.AuditLogs.Add(new()
    {
        LogId = Guid.NewGuid(), EntityId = request.ContractId, EntityType = "Contract", ActorId = actor.Id,
        ActedAt = clock.GetUtcNow().UtcDateTime, Action = action,
        ValueAfter = JsonSerializer.Serialize(new { request.Code, request.Version, request.Status })
    });

    public void Add(ContractExitCase request) => db.Add(request);
    public Task Save(CancellationToken ct) => db.SaveChangesAsync(ct);
}
