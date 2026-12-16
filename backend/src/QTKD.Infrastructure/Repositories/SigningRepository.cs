using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Signatures;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using RolePermission = QTKD.Domain.Identity.RolePermission;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using UserAccount = QTKD.Domain.Identity.UserAccount;

namespace QTKD.Infrastructure.Repositories;

public sealed class SigningRepository(QtkdDbContext db, IAppendixEffectivity effectivity, ContractLifecycle lifecycle, TimeProvider clock) : ISigningRepository
{
    public async Task<T> LockedAsync<T>(Actor? actor, string code, Func<SigningDocument, Task<T>> action, CancellationToken ct, bool requireLive = false)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var initial = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.ContractCode == code, ct)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (initial.ParentContractId is Guid parentId) await Lock(parentId, ct);
        await Lock(initial.ContractId, ct);
        var document = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == initial.ContractId, ct);
        var mayViewDocument = false;
        if (actor is not null)
        {
            await AssertActor(actor, ct);
            mayViewDocument = await ContractReadScope.Query(db, actor).AnyAsync(c => c.ContractId == document.ContractId, ct);
            if (!mayViewDocument && (!actor.CanViewContracts ||
                !await db.Set<SigningSession>().AnyAsync(s => s.ContractId == document.ContractId && s.CompanySignerId == actor.Id, ct) ||
                await SignerAsync(actor.Id, ct) is null))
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
            var today = ContractCalendar.Today(clock);
            var effectiveAt = evidence.EffectiveFrom > today ? evidence.EffectiveFrom : today;
            var parentEnd = await effectivity.EffectiveEndAsync(originalId, effectiveAt, ct);
            var plannedEnd = evidence.NewContractEndDate is DateOnly extension && extension > parentEnd ? extension : parentEnd;
            resolvedApplicableUntil = evidence.ApplicableUntil ?? plannedEnd;
        }
        var exit = document.DocumentType is ContractDocumentType.CancellationAgreement or ContractDocumentType.TerminationRecord
            ? document.DocumentType.ToString() : null;
        var priceLists = exit is null ? await ContractPriceBundle.SignedContentAsync(db, document.ContractId, ct) : [];
        var snapshot = JsonSerializer.Serialize(new { document, parentCode, appendix = evidence, resolvedApplicableUntil,
            services = items, adjustmentServices, attachments, customerContact, exit, priceLists });
        var result = await action(new SigningDocument(document.ContractId, document.ContractCode, document.Title,
            document.Status.ToString(), document.Version, document.OwnerId, document.ParentContractId, snapshot, mayViewDocument));
        await tx.CommitAsync(ct);
        return result;
    }

    private Task Lock(Guid id, CancellationToken ct) =>
        db.Contracts.Where(c => c.ContractId == id).Select(c => c.ContractId).ForUpdate().ToListAsync(ct);

    private async Task RequireLive(Contract document, CancellationToken ct)
    {
        await effectivity.RequireLiveDocumentAsync(document.ContractId, ct);
        if (await db.Set<ContractCancellationRequest>().AnyAsync(r =>
            (r.ContractId == document.ContractId || r.ContractId == document.ParentContractId) &&
            (r.Status == "pending-sales" || r.Status == "pending-board"), ct))
            throw new BusinessException("CANCELLATION_PENDING");
        if (document.DocumentType is ContractDocumentType.CancellationAgreement or ContractDocumentType.TerminationRecord)
        {
            if (document.StartDate < ContractCalendar.Today(clock))
                throw new BusinessException("CONTRACT_EXIT_EFFECTIVE_DATE_PASSED", 409);
            var parent = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ParentContractId, ct);
            var eligible = document.DocumentType == ContractDocumentType.CancellationAgreement
                ? parent.Status == ContractStatus.Signed && ContractCalendar.Today(clock) < parent.StartDate
                : parent.Status == ContractStatus.Active;
            if (!eligible) throw new BusinessException("CONTRACT_EXIT_INELIGIBLE", 409);
        }
    }

    private async Task AssertActor(Actor actor, CancellationToken ct)
    {
        if (!Enum.TryParse<QTKD.Domain.Identity.UserRole>(actor.Role, out var role) ||
            !await db.Set<UserAccount>().AnyAsync(u => u.UserId == actor.Id && u.Role == role && u.Status == UserStatus.Active && !u.MustChangePassword, ct))
            throw new BusinessException("FORBIDDEN", 403);
    }

    public async Task<IReadOnlyList<SigningCandidate>> CandidatesAsync(CancellationToken ct) =>
        await db.Set<UserAccount>().AsNoTracking().Where(u => u.Status == UserStatus.Active && !u.MustChangePassword && u.CanSign)
            .OrderBy(u => u.FullName).Select(u => new SigningCandidate(u.UserId, u.FullName, u.CompanyEmail)).ToListAsync(ct);

    public Task<SigningCandidate?> SignerAsync(Guid id, CancellationToken ct) => db.Set<UserAccount>().AsNoTracking()
        .Where(u => u.UserId == id && u.Status == UserStatus.Active && !u.MustChangePassword && u.CanSign)
        .Select(u => new SigningCandidate(u.UserId, u.FullName, u.CompanyEmail)).SingleOrDefaultAsync(ct);

    public async Task<Guid?> DefaultSignerAsync(Guid documentId, CancellationToken ct)
    {
        var round = await db.Set<ApprovalRound>().AsNoTracking().Where(r => r.ContractId == documentId)
            .OrderByDescending(r => r.RoundNo).Select(r => new { r.RoundId, r.Result }).FirstOrDefaultAsync(ct);
        if (round?.Result != ApprovalResult.Completed) return null;
        return await (from step in db.Set<ApprovalStep>().AsNoTracking()
                      join user in db.Set<UserAccount>().AsNoTracking() on step.DecidedBy equals (Guid?)user.UserId
                      where step.RoundId == round.RoundId && step.Decision == ApprovalDecision.Approve &&
                          (user.Role == QTKD.Domain.Identity.UserRole.BoardMember || user.Role == QTKD.Domain.Identity.UserRole.BoardChair)
                      orderby step.StepOrder descending
                      select step.DecidedBy).FirstOrDefaultAsync(ct);
    }

    public async Task<(string Code, Guid SessionId)?> SignedWithPriceAsync(string priceCode, CancellationToken ct)
    {
        var signed = await (from p in db.Set<PriceList>().AsNoTracking()
                            join s in db.Set<SigningSession>().AsNoTracking() on (p.AppendixContractId ?? p.ContractId) equals s.ContractId
                            join c in db.Contracts.AsNoTracking() on s.ContractId equals c.ContractId
                            where p.PriceListCode == priceCode && s.Status == SigningStatus.Succeeded
                            orderby s.ResultAt descending
                            select new { c.ContractCode, s.SigningSessionId }).FirstOrDefaultAsync(ct);
        return signed is null ? null : (signed.ContractCode, signed.SigningSessionId);
    }

    public Task<FileMetadata?> SignedFileAsync(Guid documentId, Guid fileId, CancellationToken ct) =>
        db.Set<Attachment>().AsNoTracking().Where(f => f.ContractId == documentId && f.AttachmentId == fileId)
            .Select(f => new FileMetadata(f.AttachmentId, f.FileName, f.FileSize, f.ContentType, f.FilePath))
            .SingleOrDefaultAsync(ct);

    public async Task<SigningInboxPage> InboxAsync(Actor actor, SigningInboxQuery query, DateTime now, CancellationToken ct)
    {
        await AssertActor(actor, ct);
        if (await SignerAsync(actor.Id, ct) is null) throw new BusinessException("FORBIDDEN", 403);
        var keyword = query.Keyword?.Trim() ?? "";
        var today = ContractCalendar.Today(clock);
        var pendingCancellations = db.Set<ContractCancellationRequest>().AsNoTracking()
            .Where(r => r.Status == "pending-sales" || r.Status == "pending-board");
        var candidates =
            from session in db.Set<SigningSession>().AsNoTracking()
            join evidence in db.Set<SigningEvidence>().AsNoTracking() on session.SigningSessionId equals evidence.SigningSessionId
            join document in db.Contracts.AsNoTracking() on session.ContractId equals document.ContractId
            join parent in db.Contracts.AsNoTracking() on (document.ParentContractId ?? document.ContractId) equals parent.ContractId
            join customer in db.Set<Customer>().AsNoTracking() on document.CustomerId equals customer.CustomerId
            join requester in db.Set<UserAccount>().AsNoTracking() on session.SentBy equals requester.UserId
            join appendix in db.Set<AppendixDetails>().AsNoTracking() on document.ContractId equals appendix.ContractId into appendices
            from appendix in appendices.DefaultIfEmpty()
            where session.CompanySignerId == actor.Id && session.CompanySignedAt == null &&
                (session.Status == SigningStatus.PendingSend || session.Status == SigningStatus.Signing) &&
                evidence.ExpiresAt > now && evidence.DocumentVersion == document.Version &&
                (document.Status == ContractStatus.Signing || document.Status == ContractStatus.UnderReview) &&
                parent.DocumentType == ContractDocumentType.Contract && parent.Status != ContractStatus.Cancelled && parent.Status != ContractStatus.Expired && parent.Status != ContractStatus.Terminated &&
                (document.DocumentType == ContractDocumentType.Contract || document.DocumentType == ContractDocumentType.CancellationAgreement ||
                 document.DocumentType == ContractDocumentType.TerminationRecord ||
                 (document.DocumentType == ContractDocumentType.Appendix && appendix != null &&
                  (appendix.ApplicableUntil == null || appendix.ApplicableUntil >= today))) &&
                !pendingCancellations.Any(r => r.ContractId == document.ContractId || r.ContractId == parent.ContractId) &&
                (keyword == "" || document.ContractCode.Contains(keyword) || document.Title.Contains(keyword) || customer.CustomerName.Contains(keyword))
            select new
            {
                session.SigningSessionId, SessionStatus = session.Status, session.SentAt, session.CustomerSignedAt,
                evidence.ExpiresAt, document.ContractCode, document.Title, document.DocumentType,
                customer.CustomerName, RequestedByName = requester.FullName,
                ParentId = parent.ContractId, ParentEnd = parent.EndDate
            };

        // Do not paginate over entries whose original contract can no longer be signed.
        // Only parents past their original end need a signed extension timeline.
        var overdueParents = await candidates.Where(row => row.ParentEnd < today)
            .Select(row => new { row.ParentId, row.ParentEnd }).Distinct().ToListAsync(ct);
        var liveExtendedParents = await LiveExtendedParentsAsync(overdueParents.Select(row => (row.ParentId, row.ParentEnd)).ToArray(), today, ct);
        var live = liveExtendedParents.Length == 0
            ? candidates.Where(row => row.ParentEnd >= today)
            : candidates.Where(row => row.ParentEnd >= today || liveExtendedParents.Contains(row.ParentId));
        var inbox = live.Select(row => new
        {
            row.SigningSessionId, row.SessionStatus, row.SentAt, row.CustomerSignedAt, row.ExpiresAt, Code = row.ContractCode,
            row.Title, DocumentType = (ContractDocumentType?)row.DocumentType, row.CustomerName, row.RequestedByName, PaymentId = (Guid?)null
        });
        if (Enum.TryParse<UserRole>(actor.Role, out var role) && role is UserRole.BoardChair or UserRole.BoardMember)
        {
            var paymentInbox =
                from session in db.Set<SigningSession>().AsNoTracking()
                join evidence in db.Set<SigningEvidence>() on session.SigningSessionId equals evidence.SigningSessionId
                join payment in db.Set<PaymentStatement>() on session.StatementId equals payment.StatementId
                join requester in db.UserAccounts on session.SentBy equals requester.UserId
                where session.RecordType == DocumentRecordType.PaymentStatement && session.CompanySignerId == actor.Id &&
                      db.Set<RolePermission>().Any(grant => grant.Role == role && grant.PermissionCode == "payments.view") &&
                      session.CompanySignedAt == null && session.Status == SigningStatus.Signing &&
                      payment.Status == PaymentStatus.Signing && evidence.ExpiresAt > now && evidence.DocumentVersion == payment.Version &&
                      !db.Set<ChangeRequest>().Any(request => request.StatementId == payment.StatementId && request.Status == ChangeRequestStatus.Pending) &&
                      (keyword == "" || payment.Code.Contains(keyword) || payment.CustomerNameSnapshot.Contains(keyword))
                select new
                {
                    session.SigningSessionId, SessionStatus = session.Status, session.SentAt, session.CustomerSignedAt,
                    evidence.ExpiresAt, payment.Code, Title = "Bảng thanh toán " + payment.BillingPeriod,
                    DocumentType = (ContractDocumentType?)null, CustomerName = payment.CustomerNameSnapshot,
                    RequestedByName = requester.FullName, PaymentId = (Guid?)payment.StatementId
                };
            inbox = inbox.Concat(paymentInbox);
        }
        var total = await inbox.CountAsync(ct);
        var rows = await inbox.OrderByDescending(row => row.SentAt).ThenBy(row => row.SigningSessionId)
            .Skip((query.Page - 1) * query.Size).Take(query.Size).ToListAsync(ct);
        var items = rows.Select(row => new SigningInboxItem(
            row.SigningSessionId, row.Code, row.Title,
            row.PaymentId.HasValue ? "payment" : row.DocumentType switch
            {
                ContractDocumentType.Appendix => "appendix", ContractDocumentType.Contract => "contract", _ => "exit"
            }, "signing", row.SessionStatus.ToString(),
            row.CustomerName, row.RequestedByName, row.SentAt, row.ExpiresAt, row.CustomerSignedAt,
            true, row.PaymentId)).ToArray();
        return new(items, total, query.Page, query.Size);
    }

    private async Task<Guid[]> LiveExtendedParentsAsync((Guid Id, DateOnly End)[] parents, DateOnly today, CancellationToken ct)
    {
        if (parents.Length == 0) return [];
        var parentIds = parents.Select(parent => parent.Id).ToArray();
        var extensions = await AppendixEffectivityQuery.Read(db)
            .Where(row => row.Contract.ParentContractId.HasValue && parentIds.Contains(row.Contract.ParentContractId.Value) &&
                row.Details.NewContractEndDate.HasValue && row.Details.EffectiveFrom <= today && row.Signed)
            .Select(row => new
            {
                ParentId = row.Contract.ParentContractId!.Value, row.Contract.ContractId, row.Contract.ContractCode,
                row.Details.EffectiveFrom, row.Details.ApplicableUntil, row.Details.OriginalEndDate, row.Details.NewContractEndDate
            }).ToListAsync(ct);
        var byParent = extensions.ToLookup(row => row.ParentId, row => new AppendixEffect(
            row.ContractId, row.ContractCode, "Signed", row.EffectiveFrom, row.ApplicableUntil,
            row.OriginalEndDate, row.NewContractEndDate, [], HasSignature: true));
        return parents.Where(parent => ContractEffectivity.End(parent.End, byParent[parent.Id], today) >= today)
            .Select(parent => parent.Id).ToArray();
    }

    public async Task<string?> AssignedCodeAsync(Guid signerId, Guid sessionId, CancellationToken ct) =>
        await (from session in db.Set<SigningSession>().AsNoTracking()
               join document in db.Contracts.AsNoTracking() on session.ContractId equals document.ContractId
               where session.SigningSessionId == sessionId && session.CompanySignerId == signerId
               select document.ContractCode).SingleOrDefaultAsync(ct);

    public Task<string?> CompanyMailBodyAsync(Guid sessionId, CancellationToken ct) =>
        db.Set<MailOutbox>().AsNoTracking().Where(mail => mail.SigningSessionId == sessionId && mail.Party == "company")
            .Select(mail => (string?)mail.Body).SingleOrDefaultAsync(ct);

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
        var row = await db.Set<SigningSession>().AsNoTracking()
            .Where(s => s.ContractId == documentId && s.SigningSessionId == sessionId)
            .Select(s => new
            {
                Session = s,
                RequestedByName = db.Set<UserAccount>().Where(u => u.UserId == s.SentBy).Select(u => u.FullName).FirstOrDefault()
            }).SingleOrDefaultAsync(ct);
        if (row is null) return null;
        var session = row.Session;
        var evidence = await db.Set<SigningEvidence>().AsNoTracking().SingleOrDefaultAsync(e => e.SigningSessionId == sessionId, ct);
        if (evidence is null) return null; // Historical/demo sessions do not expose bearer signing pages.
        var deliveries = await db.Set<MailOutbox>().AsNoTracking().Where(m => m.SigningSessionId == sessionId)
            .OrderBy(m => m.Party).Select(m => new SigningMailData(m.Party, m.State, m.Attempts, m.SentAt)).ToListAsync(ct);
        return new(new(sessionId, session.Status.ToString(), session.CompanySignerId, evidence.CompanySignerName,
            session.CustomerSignerName, session.CustomerSignerEmail, session.SentAt, session.CustomerSignedAt, session.CompanySignedAt,
            session.ResultAt, evidence.ExpiresAt, session.Reason, session.SignedFileId, deliveries)
            { RequestedByName = row.RequestedByName, SourceSnapshot = evidence.Snapshot }, evidence);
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
        SigningCandidate company, SigningEvidence evidence, MailOutbox customerMail, MailOutbox companyMail, bool signApproval, CancellationToken ct)
    {
        await effectivity.ValidateSigningAsync(d.Id, ct);
        // Older sessions without evidence have no usable link and do not appear in the progress page.
        // While the document is under review, an open session is an unsigned sign-approval attempt.
        // Replace them only as part of a new request under the document lock.
        var obsolete = await db.Set<SigningSession>().Where(s => s.ContractId == d.Id &&
            (s.Status == SigningStatus.PendingSend || s.Status == SigningStatus.Signing) &&
            (signApproval || !db.Set<SigningEvidence>().Any(e => e.SigningSessionId == s.SigningSessionId))).ToListAsync(ct);
        foreach (var session in obsolete)
        {
            session.Status = SigningStatus.Cancelled;
            session.Reason = signApproval ? "Phiên ký duyệt chưa ký đã được thay bằng lần mở mới." : "Phiên ký cũ thiếu dữ liệu ký và đã được thay thế.";
            session.ResultAt = evidence.CreatedAt;
            Audit(d.Id, actor.Id, "SIGNING_CANCELLED", new { sessionId = session.SigningSessionId, reason = session.Reason });
        }
        if (obsolete.Count > 0)
        {
            var obsoleteIds = obsolete.Select(s => s.SigningSessionId).ToArray();
            await db.Set<MailOutbox>().Where(m => m.SigningSessionId != null && obsoleteIds.Contains(m.SigningSessionId.Value) && m.State != "Sent")
                .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.State, "Cancelled"), ct);
            await db.SaveChangesAsync(ct);
        }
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
        if (!signApproval)
        {
            var document = await db.Contracts.SingleAsync(c => c.ContractId == d.Id, ct);
            document.Status = ContractStatus.Signing;
            document.UpdatedAt = evidence.CreatedAt;
            await Notify(d.Id, id, company.Id, "assigned", NotificationKinds.SigningAssignedMessage(d.Code, d.Title), evidence.CreatedAt, ct);
        }
        Audit(d.Id, actor.Id, "SIGNING_REQUESTED", new { sessionId = id, evidence.DocumentVersion });
        await db.SaveChangesAsync(ct);
    }

    public async Task SignAsync(SigningDocument d, SigningSessionRecord s, string party, string canvas,
        StagedContractFile? artifact, DateTime now, CancellationToken ct)
    {
        await effectivity.ValidateSigningAsync(d.Id, ct);
        var session = await db.Set<SigningSession>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        var evidence = await db.Set<SigningEvidence>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        // The company signs first, which invites the customer; the customer's signature completes the document.
        var contract = await db.Contracts.SingleAsync(c => c.ContractId == d.Id, ct);
        if (party == "company")
        {
            session.CompanySignedAt = now;
            evidence.CompanyCanvas = canvas;
            var mail = await db.Set<MailOutbox>().SingleAsync(m => m.SigningSessionId == session.SigningSessionId && m.Party == "customer", ct);
            mail.State = "Pending";
            mail.NextAttemptAt = now;
            session.Status = SigningStatus.Signing;
            contract.Status = ContractStatus.Signing;
            contract.UpdatedAt = now;
        }
        else
        {
            if (artifact is null || session.CompanySignedAt is null) throw new BusinessException("COMPANY_SIGNATURE_REQUIRED");
            session.CustomerSignedAt = now;
            evidence.CustomerCanvas = canvas;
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
            contract.Status = ContractStatus.Signed;
            contract.UpdatedAt = now;
            if (contract.DocumentType == ContractDocumentType.CancellationAgreement)
                await lifecycle.CancelByAgreement(contract, session.CompanySignerId, now, ct);
            var priced = contract.DocumentType is ContractDocumentType.Contract or ContractDocumentType.Appendix &&
                await ContractPriceBundle.DeliverSignedAsync(db, d.Id, d.Code, session.SigningSessionId, session.CustomerSignerEmail, session.CompanySignerId, now, ct);
            await Notify(d.Id, session.SigningSessionId, d.OwnerId, "completed", NotificationKinds.SigningCompletedMessage(d.Code, d.Title, priced), now, ct);
            Audit(d.Id, session.CompanySignerId, "SIGNING_COMPLETED", new { sessionId = session.SigningSessionId, signedFileId = fileId, artifact.Fingerprint });
        }
        // Customer signature is a bearer interaction: do not falsely attribute it to an internal user.
        Audit(d.Id, party == "company" ? session.CompanySignerId : null,
            party == "company" ? "COMPANY_SIGNED" : "CUSTOMER_SIGNED", new { sessionId = session.SigningSessionId, party, channel = "bearer-whiteboard", signedAt = now });
        await db.SaveChangesAsync(ct);
    }

    public async Task DeclineAsync(SigningDocument d, SigningSessionRecord s, string reason, DateTime now, CancellationToken ct)
    {
        var session = await db.Set<SigningSession>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        session.Status = SigningStatus.Declined;
        session.Reason = reason;
        session.ResultAt = now;
        var document = await db.Contracts.SingleAsync(c => c.ContractId == d.Id, ct);
        document.Status = ContractStatus.Approved;
        document.UpdatedAt = now;
        foreach (var mail in await db.Set<MailOutbox>().Where(m => m.SigningSessionId == session.SigningSessionId && m.State != "Sent").ToListAsync(ct))
            mail.State = "Cancelled";
        await Notify(d.Id, session.SigningSessionId, d.OwnerId, "declined", NotificationKinds.SigningDeclinedMessage(d.Code, d.Title, reason), now, ct);
        // Customer actions are bearer-link interactions: never attribute them to an internal user.
        Audit(d.Id, null, "CUSTOMER_DECLINED", new { sessionId = session.SigningSessionId, party = "customer", channel = "bearer-whiteboard", reason, declinedAt = now });
        await db.SaveChangesAsync(ct);
    }

    public async Task CancelAsync(SigningDocument d, SigningSessionRecord s, Actor actor, string reason, DateTime now, CancellationToken ct)
    {
        var session = await db.Set<SigningSession>().SingleAsync(x => x.SigningSessionId == s.Summary.Id, ct);
        session.Status = SigningStatus.Cancelled;
        session.Reason = reason;
        session.ResultAt = now;
        var document = await db.Contracts.SingleAsync(c => c.ContractId == d.Id, ct);
        document.Status = ContractStatus.Approved;
        document.UpdatedAt = now;
        foreach (var mail in await db.Set<MailOutbox>().Where(m => m.SigningSessionId == session.SigningSessionId && m.State != "Sent").ToListAsync(ct))
            mail.State = "Cancelled";
        Audit(d.Id, actor.Id, "SIGNING_CANCELLED", new { sessionId = session.SigningSessionId, reason });
        await db.SaveChangesAsync(ct);
    }

    public async Task RetryAsync(SigningSessionRecord session, CancellationToken ct)
    {
        // Once the company has signed, the customer's invitation may be sent again until the customer signs.
        var resendCustomer = session.Summary.CompanySignedAt is not null && session.Summary.CustomerSignedAt is null;
        foreach (var mail in await db.Set<MailOutbox>().Where(m => m.SigningSessionId == session.Summary.Id &&
            (m.State == "Failed" || resendCustomer && m.Party == "customer" && m.State == "Sent")).ToListAsync(ct))
        {
            mail.State = "Pending";
            mail.Attempts = 0;
            mail.NextAttemptAt = clock.GetUtcNow().UtcDateTime;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> DueMailAsync(DateTime now, CancellationToken ct) =>
        await db.Set<MailOutbox>().AsNoTracking().Where(m => m.Purpose == "SigningInvitation" && m.RecordType == DocumentRecordType.Contract && (m.State == "Pending" || m.State == "Failed") && m.Attempts < 5 && m.NextAttemptAt <= now)
            .OrderBy(m => m.NextAttemptAt).Select(m => m.Id).Take(10).ToListAsync(ct);

    public async Task DeliverAsync(Guid mailId, Func<string, string, CancellationToken, Task> send, DateTime now, CancellationToken ct)
    {
        var initial = await (from mail in db.Set<MailOutbox>().AsNoTracking()
                             join session in db.Set<SigningSession>().AsNoTracking() on mail.SigningSessionId equals session.SigningSessionId
                             join c in db.Contracts.AsNoTracking() on session.ContractId equals c.ContractId
                             where mail.Id == mailId select new { c.ContractCode }).SingleOrDefaultAsync(ct);
        if (initial is null) return;
        await LockedAsync<object?>(null, initial.ContractCode, async document =>
        {
            var mail = await db.Set<MailOutbox>().SingleAsync(m => m.Id == mailId, ct);
            if (mail.State is not ("Pending" or "Failed") || mail.Attempts >= 5 || mail.NextAttemptAt > now) return null;
            var session = await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == mail.SigningSessionId, ct);
            var evidenceIsCurrent = session.Status is SigningStatus.PendingSend or SigningStatus.Signing &&
                document.Status is "Signing" or "UnderReview" && await db.Set<SigningEvidence>().AnyAsync(e =>
                    e.SigningSessionId == mail.SigningSessionId && e.ExpiresAt > now && e.DocumentVersion == document.Version, ct);
            if (!evidenceIsCurrent)
            {
                mail.State = "Cancelled";
                await db.SaveChangesAsync(ct);
                return null;
            }
            if (mail.Party == "customer" && session.CompanySignedAt is null) return null;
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
                Audit(document.Id, null, "SIGNING_INVITATION_SENT", new { sessionId = session.SigningSessionId, party = mail.Party, channel = "email", mail.Attempts, sentAt = now });
                if (mail.Party == "customer")
                    await Notify(document.Id, session.SigningSessionId, document.OwnerId, "invited", NotificationKinds.SigningInvitedMessage(document.Code, document.Title), now, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch
            {
                mail.State = "Failed";
                mail.NextAttemptAt = now.AddMinutes(Math.Min(60, Math.Pow(2, mail.Attempts)));
                Audit(document.Id, null, "SIGNING_INVITATION_FAILED", new { sessionId = session.SigningSessionId, party = mail.Party, channel = "email", mail.Attempts, nextAttemptAt = mail.NextAttemptAt });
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

    private async Task Notify(Guid documentId, Guid sessionId, Guid recipient, string stage, string content, DateTime now, CancellationToken ct)
    {
        var source = $"signing:{sessionId:D}:{stage}";
        if (await db.Notifications.AnyAsync(n => n.SourceEventKey == source && n.RecipientId == recipient, ct)) return;
        db.Notifications.Add(new Notification
        {
            NotificationId = Guid.NewGuid(), RecipientId = recipient, RecordType = RecordType.Contract,
            RecordId = documentId, Content = content, IsRead = false, SendStatus = SendStatus.Pending,
            SourceEventKey = source, CreatedAt = now
        });
    }
}
