using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using UserAccount = QTKD.Domain.Identity.UserAccount;

namespace QTKD.Infrastructure.Repositories;

public sealed class SigningRepository(QtkdDbContext db, IAppendixEffectivity effectivity, TimeProvider clock) : ISigningRepository
{
    public async Task<T> LockedAsync<T>(Actor? actor, string code, Func<SigningDocument, Task<T>> action, CancellationToken ct, bool requireLive = false)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var initial = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.ContractCode == code &&
            (c.DocumentType == ContractDocumentType.Contract || c.DocumentType == ContractDocumentType.Appendix), ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (initial.ParentContractId is Guid parentId) await Lock(parentId, ct);
        await Lock(initial.ContractId, ct);
        var document = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == initial.ContractId, ct);
        if (actor is not null)
        {
            await AssertActor(actor, ct);
            if (!await Scoped(actor).AnyAsync(c => c.ContractId == document.ContractId, ct))
                throw new BusinessException("NOT_FOUND", 404);
        }
        if (requireLive) await RequireLive(document, ct);
        var evidence = await db.Set<QTKD.Domain.Contracts.AppendixDetails>().AsNoTracking()
            .SingleOrDefaultAsync(a => a.ContractId == document.ContractId, ct);
        var items = await (from item in db.Set<ContractItem>().AsNoTracking()
                           join service in db.Set<QTKD.Domain.Entities.Service>().AsNoTracking() on item.ServiceId equals service.ServiceId
                           where item.ContractId == document.ContractId
                           select new { service.ServiceCode, service.ServiceName, service.Unit, item.AreaNameSnapshot }).ToListAsync(ct);
        var attachments = await db.Set<Attachment>().AsNoTracking().Where(a => a.ContractId == document.ContractId)
            .Select(a => new { a.AttachmentId, a.FileName, a.FilePath, a.FileSize, a.ContentType }).ToListAsync(ct);
        var parentCode = document.ParentContractId is Guid parent
            ? await db.Contracts.Where(c => c.ContractId == parent).Select(c => c.ContractCode).SingleAsync(ct) : null;
        var changes = evidence is null ? [] : JsonSerializer.Deserialize<AppendixServiceChange[]>(evidence.ServiceChanges, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var serviceCodes = changes.Select(c => c.ServiceCode).ToArray();
        var areaCodes = changes.Select(c => c.AreaCode).Where(c => c is not null).ToArray();
        var serviceNames = await db.Set<QTKD.Domain.Entities.Service>().Where(s => serviceCodes.Contains(s.ServiceCode)).ToDictionaryAsync(s => s.ServiceCode, s => s.ServiceName, ct);
        var areaNames = await db.Set<QTKD.Domain.Entities.Area>().Where(a => areaCodes.Contains(a.AreaCode)).ToDictionaryAsync(a => a.AreaCode, a => a.AreaName, ct);
        var adjustmentServices = changes.Select(c => new { c.Operation, c.ServiceCode, ServiceName = serviceNames.GetValueOrDefault(c.ServiceCode, c.ServiceCode),
            c.AreaCode, AreaName = c.AreaCode is null ? "" : areaNames.GetValueOrDefault(c.AreaCode, c.AreaCode) }).ToArray();
        var customerContact = await db.Set<Customer>().AsNoTracking().Where(c => c.CustomerId == document.CustomerId)
            .Select(c => new { Name = c.LegalRepresentative, Title = c.ContactTitle ?? "", Email = c.Email ?? "" }).SingleAsync(ct);
        DateOnly? resolvedApplicableUntil = null;
        if (evidence is not null && document.ParentContractId is Guid originalId)
        {
            var parentEnd = await effectivity.EffectiveEndAsync(originalId, ContractCalendar.Today(clock), ct);
            var plannedEnd = evidence.NewContractEndDate is DateOnly extension && extension > parentEnd ? extension : parentEnd;
            resolvedApplicableUntil = evidence.ApplicableUntil ?? plannedEnd;
        }
        var snapshot = JsonSerializer.Serialize(new { document, parentCode, appendix = evidence, resolvedApplicableUntil,
            services = items, adjustmentServices, attachments, customerContact });
        var result = await action(new SigningDocument(document.ContractId, document.ContractCode, document.Title,
            document.Status.ToString(), document.Version, document.OwnerId, document.ParentContractId, snapshot));
        await tx.CommitAsync(ct);
        return result;
    }

    private Task Lock(Guid id, CancellationToken ct) => db.Contracts.FromSqlInterpolated($"SELECT * FROM qtkd.contract WHERE contract_id={id} FOR UPDATE")
        .AsNoTracking().ToListAsync(ct);

    private async Task RequireLive(Contract document, CancellationToken ct)
    {
        await effectivity.RequireLiveDocumentAsync(document.ContractId, ct);
        if (await db.Set<ContractCancellationRequest>().AnyAsync(r =>
            (r.ContractId == document.ContractId || r.ContractId == document.ParentContractId) &&
            (r.Status == "pending-sales" || r.Status == "pending-board"), ct))
            throw new BusinessException("CANCELLATION_PENDING");
    }

    private async Task AssertActor(Actor actor, CancellationToken ct)
    {
        if (!Enum.TryParse<QTKD.Domain.Identity.UserRole>(actor.Role, out var role) ||
            !await db.Set<UserAccount>().AnyAsync(u => u.UserId == actor.Id && u.Role == role && u.Status == UserStatus.Active && !u.MustChangePassword, ct))
            throw new BusinessException("FORBIDDEN", 403);
    }

    private IQueryable<Contract> Scoped(Actor a) => db.Contracts.AsNoTracking().Where(c =>
        (a.Role == "SalesStaff" && c.OwnerId == a.Id) ||
        (a.Role == "SalesManager" && a.ManagedDepartmentId != null && c.OwningDepartmentId == a.ManagedDepartmentId) ||
        ((a.Role == "LegalStaff" || a.Role == "LegalManager" || a.Role == "BoardMember" || a.Role == "BoardChair") &&
            (db.Set<ApprovalRound>().Any(r => r.ContractId == c.ContractId && db.Set<ApprovalStep>().Any(s => s.RoundId == r.RoundId && s.AssigneeId == a.Id)) ||
             db.Set<SigningSession>().Any(s => s.ContractId == c.ContractId && s.CompanySignerId == a.Id))));

    public async Task<IReadOnlyList<SigningCandidate>> CandidatesAsync(CancellationToken ct) =>
        await db.Set<UserAccount>().AsNoTracking().Where(u => u.Status == UserStatus.Active && !u.MustChangePassword && u.CanSign)
            .OrderBy(u => u.FullName).Select(u => new SigningCandidate(u.UserId, u.FullName, u.CompanyEmail)).ToListAsync(ct);

    public Task<SigningCandidate?> SignerAsync(Guid id, CancellationToken ct) => db.Set<UserAccount>().AsNoTracking()
        .Where(u => u.UserId == id && u.Status == UserStatus.Active && !u.MustChangePassword && u.CanSign)
        .Select(u => new SigningCandidate(u.UserId, u.FullName, u.CompanyEmail)).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<SigningSessionData>> SessionsAsync(Guid documentId, CancellationToken ct)
    {
        var sessions = await db.Set<SigningSession>().AsNoTracking().Where(s => s.ContractId == documentId).OrderByDescending(s => s.SentAt).ToListAsync(ct);
        var results = new List<SigningSessionData>();
        foreach (var session in sessions)
        {
            var record = await SessionAsync(documentId, session.SigningSessionId, ct);
            if (record is not null) results.Add(record.Summary);
        }
        return results;
    }

    public async Task<SigningSessionRecord?> SessionAsync(Guid documentId, Guid sessionId, CancellationToken ct)
    {
        var session = await db.Set<SigningSession>().AsNoTracking().SingleOrDefaultAsync(s => s.ContractId == documentId && s.SigningSessionId == sessionId, ct);
        if (session is null) return null;
        var evidence = await db.Set<SigningEvidence>().AsNoTracking().SingleOrDefaultAsync(e => e.SigningSessionId == sessionId, ct);
        if (evidence is null) return null; // Historical/demo sessions do not expose bearer signing pages.
        var deliveries = await db.Set<SigningMail>().AsNoTracking().Where(m => m.SigningSessionId == sessionId)
            .OrderBy(m => m.Party).Select(m => new SigningMailData(m.Party, m.State, m.Attempts, m.SentAt)).ToListAsync(ct);
        return new(new(sessionId, session.Status.ToString(), session.CompanySignerId, evidence.CompanySignerName,
            session.CustomerSignerName, session.CustomerSignerEmail, session.SentAt, session.CustomerSignedAt, session.CompanySignedAt,
            session.ResultAt, evidence.ExpiresAt, session.Reason, session.SignedFileId, deliveries), evidence);
    }

    public async Task<(string Code, Guid SessionId)?> ResolveTokenAsync(string hash, CancellationToken ct)
    {
        var found = await (from e in db.Set<SigningEvidence>().AsNoTracking()
                           join s in db.Set<SigningSession>().AsNoTracking() on e.SigningSessionId equals s.SigningSessionId
                           join c in db.Contracts.AsNoTracking() on s.ContractId equals c.ContractId
                           where e.CustomerTokenHash == hash || e.CompanyTokenHash == hash
                           select new { c.ContractCode, e.SigningSessionId }).SingleOrDefaultAsync(ct);
        return found is null ? null : (found.ContractCode, found.SigningSessionId);
    }

    public async Task CreateAsync(SigningDocument d, Actor actor, Guid id, StartSigningRequest request,
        SigningCandidate company, SigningEvidence evidence, SigningMail customerMail, SigningMail companyMail, CancellationToken ct)
    {
        await effectivity.ValidateSigningAsync(d.Id, ct);
        if (await db.Set<SigningSession>().AnyAsync(s => s.ContractId == d.Id &&
            (s.Status == SigningStatus.PendingSend || s.Status == SigningStatus.Signing || s.Status == SigningStatus.Succeeded), ct))
            throw new BusinessException("SIGNING_ALREADY_EXISTS");
        db.Add(new SigningSession
        {
            SigningSessionId = id, ContractId = d.Id, RecordType = DocumentRecordType.Contract,
            ProviderSessionId = $"whiteboard:{id:N}", Status = SigningStatus.PendingSend,
            CompanySignerId = company.Id, CustomerSignerName = request.CustomerSignerName.Trim(),
            CustomerSignerEmail = request.CustomerSignerEmail.Trim(), SentBy = actor.Id, SentAt = evidence.CreatedAt
        });
        db.Add(evidence);
        db.AddRange(customerMail, companyMail);
        Audit(d.Id, actor.Id, "SIGNING_REQUESTED", new { sessionId = id, evidence.DocumentVersion });
        await db.SaveChangesAsync(ct);
    }

    public async Task SignAsync(SigningDocument d, SigningSessionRecord s, string party, string canvas,
        StagedContractFile? artifact, DateTime now, CancellationToken ct)
    {
        await effectivity.ValidateSigningAsync(d.Id, ct);
        var session = await db.Set<SigningSession>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        var evidence = await db.Set<SigningEvidence>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        if (party == "customer")
        {
            session.CustomerSignedAt = now;
            evidence.CustomerCanvas = canvas;
            var mail = await db.Set<SigningMail>().SingleAsync(m => m.SigningSessionId == session.SigningSessionId && m.Party == "company", ct);
            mail.State = "Pending";
            mail.NextAttemptAt = now;
            session.Status = SigningStatus.Signing;
        }
        else
        {
            if (artifact is null || session.CustomerSignedAt is null) throw new BusinessException("CUSTOMER_SIGNATURE_REQUIRED");
            session.CompanySignedAt = now;
            evidence.CompanyCanvas = canvas;
            var fileId = Guid.NewGuid();
            db.Add(new Attachment
            {
                AttachmentId = fileId, ContractId = d.Id, RecordType = DocumentRecordType.Contract,
                FileName = artifact.Name, FilePath = artifact.StorageKey, FileSize = artifact.Size,
                ContentType = "text/html; charset=utf-8", UploadedBy = session.CompanySignerId, UploadedAt = now
            });
            // The success CHECK needs the attachment to exist; EF knows the foreign key dependency.
            session.SignedFileId = fileId;
            session.Status = SigningStatus.Succeeded;
            session.ResultAt = now;
            var contract = await db.Contracts.SingleAsync(c => c.ContractId == d.Id, ct);
            contract.Status = ContractStatus.Signed;
            Audit(d.Id, session.CompanySignerId, "SIGNING_COMPLETED", new { sessionId = session.SigningSessionId, signedFileId = fileId, artifact.Fingerprint });
        }
        // Customer signature is a bearer interaction: do not falsely attribute it to an internal user.
        Audit(d.Id, party == "company" ? session.CompanySignerId : null,
            party == "company" ? "COMPANY_SIGNED" : "CUSTOMER_SIGNED", new { sessionId = session.SigningSessionId, party, channel = "bearer-whiteboard", signedAt = now });
        await db.SaveChangesAsync(ct);
    }

    public async Task CancelAsync(SigningDocument d, SigningSessionRecord s, Actor actor, string reason, DateTime now, CancellationToken ct)
    {
        var session = await db.Set<SigningSession>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        session.Status = SigningStatus.Cancelled;
        session.Reason = reason;
        session.ResultAt = now;
        foreach (var mail in await db.Set<SigningMail>().Where(m => m.SigningSessionId == session.SigningSessionId && m.State != "Sent").ToListAsync(ct))
            mail.State = "Cancelled";
        Audit(d.Id, actor.Id, "SIGNING_CANCELLED", new { sessionId = session.SigningSessionId, reason });
        await db.SaveChangesAsync(ct);
    }

    public async Task RetryAsync(SigningSessionRecord session, CancellationToken ct)
    {
        foreach (var mail in await db.Set<SigningMail>().Where(m => m.SigningSessionId == session.Summary.Id && m.State == "Failed").ToListAsync(ct))
        {
            mail.State = "Pending";
            mail.Attempts = 0;
            mail.NextAttemptAt = clock.GetUtcNow().UtcDateTime;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> DueMailAsync(DateTime now, CancellationToken ct) =>
        await db.Set<SigningMail>().AsNoTracking().Where(m => (m.State == "Pending" || m.State == "Failed") && m.Attempts < 5 && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt).Select(m => m.Id).Take(10).ToListAsync(ct);

    public async Task DeliverAsync(Guid mailId, Func<string, string, CancellationToken, Task> send, DateTime now, CancellationToken ct)
    {
        var initial = await (from mail in db.Set<SigningMail>().AsNoTracking()
                             join session in db.Set<SigningSession>().AsNoTracking() on mail.SigningSessionId equals session.SigningSessionId
                             join c in db.Contracts.AsNoTracking() on session.ContractId equals c.ContractId
                             where mail.Id == mailId select new { c.ContractCode }).SingleOrDefaultAsync(ct);
        if (initial is null) return;
        await LockedAsync<object?>(null, initial.ContractCode, async document =>
        {
            var mail = await db.Set<SigningMail>().SingleAsync(m => m.Id == mailId, ct);
            if (mail.State is not ("Pending" or "Failed") || mail.Attempts >= 5 || mail.NextAttemptAt > now) return null;
            var session = await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == mail.SigningSessionId, ct);
            var evidence = await db.Set<SigningEvidence>().SingleAsync(s => s.SigningSessionId == mail.SigningSessionId, ct);
            if (session.Status is not (SigningStatus.PendingSend or SigningStatus.Signing) || evidence.ExpiresAt <= now || document.Status != "Approved")
            {
                mail.State = "Cancelled";
                await db.SaveChangesAsync(ct);
                return null;
            }
            if (mail.Party == "company" && session.CustomerSignedAt is null) return null;
            try
            {
                await RequireLive(await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.Id, ct), ct);
            }
            catch (BusinessException)
            {
                mail.State = "Cancelled";
                await db.SaveChangesAsync(ct);
                return null;
            }
            mail.Attempts++;
            try
            {
                await send(mail.Recipient, mail.Body, ct);
                mail.State = "Sent";
                mail.SentAt = now;
                session.Status = SigningStatus.Signing;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch
            {
                mail.State = "Failed";
                mail.NextAttemptAt = now.AddMinutes(Math.Min(60, Math.Pow(2, mail.Attempts)));
            }
            await db.SaveChangesAsync(ct);
            return null;
        }, ct);
    }

    private void Audit(Guid documentId, Guid? actorId, string action, object value) => db.Add(new AuditLog
    {
        EntityType = "ContractSigning", EntityId = documentId, ActorId = actorId, Action = action,
        ActedAt = clock.GetUtcNow().UtcDateTime, ValueAfter = JsonSerializer.Serialize(value)
    });
}
