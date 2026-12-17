using System.Globalization;
using MailAddress = System.Net.Mail.MailAddress;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;

namespace QTKD.Application.Features.Payments;

public sealed class PaymentSigningService(IPaymentWorkflowRepository repository, IContractFileStorage storage,
    SigningOptions options, TimeProvider clock, ILogger<PaymentSigningService> log, IPaymentPdfRenderer? pdf = null)
{
    public const int MaxDeclineReasonLength = 400;

    public async Task<PaymentSigningOptions> Options(Actor actor, Guid id, CancellationToken ct)
    {
        var header = await repository.Header(id, ct);
        await RequireCreator(actor, header.CreatedById, ct);
        if (header.Status != PaymentStatus.Approved) throw new BusinessException("PAYMENT_NOT_APPROVED");
        PaymentPublicLinks.RequireBase(options);
        var source = await repository.SigningSource(id, ct);
        RequireCurrent(source);
        var companySigner = source.BoardSignature?.Signer ?? (await RequireCompanyRepresentative(source, ct)).Signer;
        return new(id, header.Code, header.Status.ToString(), companySigner.Id, companySigner.Name,
            source.Document.Representative, source.CustomerEmail, source.BoardSignature?.SignedAt);
    }

    public Task<PaymentSigningStatus> Start(Actor actor, Guid id, Guid requestId, StartPaymentSigning request, CancellationToken ct)
    {
        if (requestId == Guid.Empty) throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 422);
        // Derive a globally unique identifier from both the resource and the caller's retry key.
        var key = Hash($"{id:D}:{requestId:D}");
        var sessionId = new Guid(Convert.FromHexString(key)[..16]);
        return repository.WithLock(id, async statement =>
        {
            await RequireCreator(actor, statement.CreatedBy, ct);
            var latest = await repository.SigningRun(id, null, ct);
            var prior = await repository.SigningRun(id, sessionId, ct);
            if (prior is null && latest is not null &&
                JsonNode.Parse(latest.Evidence.Snapshot)?["invitationRequestId"]?.GetValue<string>() == requestId.ToString("D"))
                prior = latest;
            if (prior is not null)
            {
                if (prior.Session.SentBy != actor.Id ||
                    request.CustomerName is not null && prior.Session.CustomerSignerName != request.CustomerName.Trim() ||
                    request.CustomerEmail is not null && !string.Equals(prior.Session.CustomerSignerEmail, request.CustomerEmail.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    SnapshotTitle(prior.Evidence) != request.CustomerTitle?.Trim())
                    throw new BusinessException("IDEMPOTENCY_KEY_REUSED");
                return Status(prior.Session);
            }

            if (statement.Status == PaymentStatus.Signing)
            {
                var current = await repository.SigningRun(id, null, ct);
                throw new BusinessException("PAYMENT_SIGNING_IN_PROGRESS", details: current is null ? null : Status(current.Session));
            }
            if (statement.Status != PaymentStatus.Approved) throw new BusinessException("PAYMENT_NOT_APPROVED");
            PaymentPublicLinks.RequireBase(options);
            var source = await repository.SigningSource(id, ct);
            RequireCurrent(source);
            var last = latest;
            if (last?.Session.Status == SigningStatus.Declined && last.Evidence.DocumentVersion == source.Document.Version &&
                last.Evidence.RequestFingerprint == Hash(JsonSerializer.Serialize(source.Document)))
                throw new BusinessException("PAYMENT_SIGNING_NEEDS_REVISION");
            var boardSignature = source.BoardSignature;
            var companySigner = boardSignature?.Signer ?? (await RequireCompanyRepresentative(source, ct)).Signer;
            var name = (request.CustomerName ?? source.Document.Representative).Trim();
            var email = (request.CustomerEmail ?? source.CustomerEmail)?.Trim();
            if (name.Length is 0 or > 200 || name.Any(char.IsControl) || email is null || email.Length > 254 ||
                !MailAddress.TryCreate(email, out var parsed) || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
                throw new BusinessException("PAYMENT_CUSTOMER_SIGNER_REQUIRED", 422);
            var title = request.CustomerTitle?.Trim();
            if (title?.Length > 200 || title?.Any(char.IsControl) == true)
                throw new BusinessException("VALIDATION", 422);
            var now = Now();
            var customerToken = NewToken();
            SigningSession session;
            var snapshot = JsonSerializer.Serialize(source.Document);
            if (last is not null && last.Session.Status == SigningStatus.PendingSend &&
                last.Session.CompanySignedAt is not null &&
                JsonNode.Parse(last.Evidence.Snapshot)?["signApproval"]?.Deserialize<SignApproval>() is { } approval &&
                approval.RoundId == source.Document.RoundId && approval.Version == source.Document.Version)
            {
                RequireSnapshot(source, last);
                session = last.Session;
                sessionId = session.SigningSessionId;
                if (session.CompanySignerId != companySigner.Id || string.IsNullOrEmpty(last.Evidence.CompanyCanvas))
                    throw new BusinessException("PAYMENT_COMPANY_SIGNATURE_REQUIRED");
                session.CustomerSignerName = name;
                session.CustomerSignerEmail = email;
                session.SentBy = actor.Id;
                var pinned = JsonNode.Parse(last.Evidence.Snapshot)!.AsObject();
                pinned["customerSignerTitle"] = title;
                pinned["invitationRequestId"] = requestId.ToString("D");
                last.Evidence.Snapshot = pinned.ToJsonString();
                last.Evidence.CustomerTokenHash = Hash(customerToken);
                last.Evidence.ExpiresAt = now.AddHours(Math.Clamp(options.LinkLifetimeHours, 1, 720));
            }
            else
            {
                // Existing approved rounds without sign-approval evidence retain their original invitation path.
                session = CompanyFirstSigning.CreateSession(sessionId, DocumentRecordType.PaymentStatement, id,
                    companySigner.Id, name, email, actor.Id, now);
                var (evidence, _, _) = CompanyFirstSigning.CreateEvidence(sessionId, source.Document.Version,
                    WithSignerMetadata(snapshot, title, source.CompanySignerRole), Hash(snapshot), companySigner.Name,
                    companySigner.Email, now, now.AddHours(Math.Clamp(options.LinkLifetimeHours, 1, 720)));
                evidence.CustomerTokenHash = Hash(customerToken);
                if (boardSignature is not null)
                    CompanyFirstSigning.SignCompany(session, evidence, boardSignature.Canvas, boardSignature.SignedAt);
                repository.Add(session, evidence);
            }
            session.Status = SigningStatus.Signing;
            statement.Status = PaymentStatus.Signing;
            repository.Audit(id, actor.Id, "PAYMENT_SIGNING_STARTED", now, "Approved", "Signing",
                details: new { SessionId = sessionId, source.Document.RoundId, source.Document.Version });
            if (boardSignature is null)
                repository.Notify(id, companySigner.Id, $"payment:signing:{sessionId:D}:director", "Bạn có bảng thanh toán chờ ký đại diện công ty.", now);
            else
                QueueCustomerInvitation(session, customerToken, actor.Id, now);
            return Status(session);
        }, ct);
    }

    public Task<PaymentSigningStatus> CompanySign(Actor actor, Guid id, Guid sessionId, CancellationToken ct, string? canvas = null) =>
        CompleteCompanySign(id, sessionId, run => RequireCompanySigner(actor, run, ct), ct, canvas);

    public async Task<PaymentSigningStatus> CompanySignWithLink(Guid sessionId, string token, CancellationToken ct, string? canvas = null) =>
        await CompleteCompanySign(await FindStatement(sessionId, ct), sessionId, run => RequireCompanyLink(run, token, ct), ct, canvas);

    private Task<PaymentSigningStatus> CompleteCompanySign(Guid id, Guid sessionId, Func<PaymentSigningRun, Task<PaymentSigningSource>> authorize, CancellationToken ct, string? canvas = null) =>
        repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            var source = await authorize(run);
            if (run.Session.CompanySignedAt.HasValue && run.Session.Status is SigningStatus.Signing or SigningStatus.Succeeded)
                return Status(run.Session);
            RequireRunning(statement, run);
            RequireSnapshot(source, run);
            if (canvas is null && JsonNode.Parse(run.Evidence.Snapshot)!.AsObject().ContainsKey("customerSignerTitle"))
                throw new BusinessException("INVALID_SIGNATURE_CANVAS", 400);
            PaymentPublicLinks.RequireBase(options);
            var now = Now();
            var token = NewToken();
            run.Evidence.CustomerTokenHash = Hash(token);
            if (canvas is not null) CompanyFirstSigning.SignCompany(run.Session, run.Evidence, canvas, now);
            else run.Session.CompanySignedAt = now; // Compatibility with legacy provider callbacks.
            QueueCustomerInvitation(run.Session, token, run.Session.CompanySignerId, now);
            repository.Audit(id, run.Session.CompanySignerId, "PAYMENT_COMPANY_SIGNED", now, "WaitingCompany", "WaitingCustomer",
                details: new { SessionId = sessionId });
            return Status(run.Session);
        }, ct);

    private void QueueCustomerInvitation(SigningSession session, string token, Guid actor, DateTime now) =>
        repository.Add(new MailOutbox
        {
            Id = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, PaymentStatementId = session.StatementId,
            SigningSessionId = session.SigningSessionId, Recipient = session.CustomerSignerEmail, State = "Pending",
            Subject = "QTKD – Mời ký bảng thanh toán (mô phỏng)", CreatedBy = actor, CreatedAt = now, NextAttemptAt = now,
            Body = token
        });

    public Task<PaymentSigningPreview> CompanyPreview(Actor actor, Guid id, Guid sessionId, CancellationToken ct) =>
        ReviewCompany(id, sessionId, run => RequireCompanySigner(actor, run, ct), ct);

    public async Task<PaymentSigningPreview> CompanyReviewWithLink(Guid sessionId, string token, CancellationToken ct) =>
        await ReviewCompany(await FindStatement(sessionId, ct), sessionId, run => RequireCompanyLink(run, token, ct), ct);

    private Task<PaymentSigningPreview> ReviewCompany(Guid id, Guid sessionId, Func<PaymentSigningRun, Task<PaymentSigningSource>> authorize, CancellationToken ct) =>
        repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            var source = await authorize(run);
            RequireAwaitingCompany(statement, run, source);
            return Preview(run, source);
        }, ct);

    public Task<SigningInboxLink> OpenCompanyWhiteboard(Actor actor, Guid id, Guid sessionId, CancellationToken ct) =>
        repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            var source = await RequireCompanySigner(actor, run, ct);
            RequireAwaitingCompany(statement, run, source);
            var expiration = Math.Min(Now().AddMinutes(10).Ticks, run.Evidence.ExpiresAt.Ticks);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + expiration.ToString("X16", CultureInfo.InvariantCulture);
            var url = PaymentPublicLinks.Company(options, sessionId, token);
            run.Evidence.CompanyTokenHash = Hash(token);
            return new SigningInboxLink(url);
        }, ct);

    public Task<PaymentSigningStatus> RetryInvitation(Actor actor, Guid id, Guid sessionId, CancellationToken ct) =>
        repository.WithLock(id, async statement =>
        {
            await RequireCreator(actor, statement.CreatedBy, ct);
            var run = await RequireRun(id, sessionId, ct);
            RequireRunning(statement, run);
            await RequireSnapshot(id, run, ct);
            var mail = run.Invitation ?? throw new BusinessException("PAYMENT_COMPANY_SIGNATURE_REQUIRED");
            if (mail.State is "Failed" or "Sent")
            {
                var previousState = mail.State;
                var token = NewToken();
                run.Evidence.CustomerTokenHash = Hash(token);
                mail.Body = token;
                mail.State = "Pending";
                mail.SentAt = null;
                mail.Attempts = 0;
                mail.NextAttemptAt = Now();
                repository.Audit(id, actor.Id, "PAYMENT_INVITATION_RETRIED", mail.NextAttemptAt, previousState, "Pending",
                    details: new { SessionId = sessionId });
            }
            return Status(run.Session);
        }, ct);

    public async Task<PaymentSigningPreview> Review(Guid sessionId, string token, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        var run = await RequireRun(id, sessionId, ct);
        RequireToken(run, token);
        if (run.Session.Status != SigningStatus.Signing || run.Evidence.ExpiresAt <= Now() ||
            run.Session.CompanySignedAt is null || run.Invitation?.State != "Sent")
            throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE", 409);
        var source = await RequireSnapshot(id, run, ct);
        return Preview(run, source);
    }

    public async Task<PaymentSigningStatus> Callback(Guid sessionId, PaymentSigningCallback result, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        var reason = result.Reason?.Trim();
        if (result.Result is not ("Signed" or "Declined" or "Failed") || reason?.Length > MaxDeclineReasonLength ||
            result.Result != "Signed" && string.IsNullOrWhiteSpace(reason))
            throw new BusinessException("INVALID_SIGNING_RESULT", 422);

        StagedContractFile? staged = null;
        try
        {
            return await repository.WithLock(id, async statement =>
            {
                var run = await RequireRun(id, sessionId, ct);
                RequireToken(run, result.Token);
                var expected = result.Result switch
                {
                    "Signed" => SigningStatus.Succeeded,
                    "Declined" => SigningStatus.Declined,
                    _ => SigningStatus.Failed
                };
                if (run.Session.Status == expected) return Status(run.Session);
                if (run.Session.Status != SigningStatus.Signing || statement.Status != PaymentStatus.Signing)
                {
                    log.LogInformation("Ignored late payment signing result for session {SessionId}", sessionId);
                    throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE", 409);
                }
                if (run.Session.CompanySignedAt is null || run.Invitation?.State != "Sent")
                    throw new BusinessException("PAYMENT_COMPANY_SIGNATURE_REQUIRED");
                var now = Now();
                if (run.Evidence.ExpiresAt <= now)
                {
                    End(statement, run, SigningStatus.Failed, "Phiên ký hết hạn.", now);
                    return Status(run.Session);
                }
                var source = await RequireSnapshot(id, run, ct);
                if (expected != SigningStatus.Succeeded)
                {
                    End(statement, run, expected, reason!, now);
                    return Status(run.Session);
                }

                // Keep legacy callbacks working; newly created sessions must persist a drawn signature.
                if (result.Canvas is null && JsonNode.Parse(run.Evidence.Snapshot)!.AsObject().ContainsKey("customerSignerTitle"))
                    throw new BusinessException("INVALID_SIGNATURE_CANVAS", 400);
                var customerCanvas = result.Canvas is null ? null : SigningValidator.Canvas(result.Canvas);
                var document = JsonSerializer.Deserialize<PaymentSigningDocument>(run.Evidence.Snapshot)!;
                // Keep the signed presentation and pin the exact approved data read by issuance.
                var signedSnapshot = JsonNode.Parse(run.Evidence.Snapshot)!.AsObject();
                if (string.IsNullOrWhiteSpace(source.ApprovedSnapshot)) throw new BusinessException("PAYMENT_APPROVAL_REQUIRED");
                signedSnapshot["statement"] = JsonNode.Parse(source.ApprovedSnapshot);
                var content = (pdf ?? throw new BusinessException("PDF_RENDERER_UNAVAILABLE", 503)).Render(PaymentSigningHtml.Render(document, run.Session,
                    run.Evidence.CompanySignerName, now, source.PriceListCode, SnapshotRole(run.Evidence) ?? source.CompanySignerRole, run.Evidence.CompanyCanvas,
                    customerCanvas, SnapshotTitle(run.Evidence)));
                await using var stream = new MemoryStream(content);
                staged = await storage.StageAsync(stream, $"{document.Code}-da-ky.pdf", content.Length, ct);
                var file = new Attachment
                {
                    AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, StatementId = id,
                    FilePath = staged.StorageKey, FileName = staged.Name, FileSize = staged.Size, ContentType = "application/pdf",
                    UploadedBy = run.Session.SentBy, UploadedAt = now
                };
                repository.Add(file);
                run.Evidence.Snapshot = signedSnapshot.ToJsonString();
                CompanyFirstSigning.SignCustomer(run.Session, run.Evidence, customerCanvas, file.AttachmentId, now);
                statement.Status = PaymentStatus.Signed;
                repository.Audit(id, null, "PAYMENT_SIGNING_COMPLETED", now, "Signing", "Signed",
                    details: new { SessionId = sessionId, FileId = file.AttachmentId });
                repository.Notify(id, run.Session.SentBy, $"payment:signing:{sessionId:D}:signed",
                    "Bảng thanh toán đã ký đủ và chờ phát hành.", now);
                return Status(run.Session);
            }, ct);
        }
        catch
        {
            if (staged is not null)
            {
                // If the database committed but the connection dropped before confirming it, preserve the file.
                // A unique, inaccessible storage key is safer than deleting a possibly committed attachment.
                log.LogWarning("Could not confirm payment signed-file commit for session {SessionId}", sessionId);
            }
            throw;
        }
    }

    public async Task Deliver(Guid sessionId, Func<string, string, string, string, CancellationToken, Task> send, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        await repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            var mail = run.Invitation;
            var now = Now();
            if (mail is null || mail.State is not ("Pending" or "Failed") || mail.Attempts >= 5 || mail.NextAttemptAt > now) return false;
            if (run.Session.Status != SigningStatus.Signing || statement.Status != PaymentStatus.Signing)
            {
                mail.State = "Cancelled";
                return false;
            }
            if (run.Evidence.ExpiresAt <= now)
            {
                End(statement, run, SigningStatus.Failed, "Phiên ký hết hạn.", now);
                return false;
            }
            try { await RequireSnapshot(id, run, ct); }
            catch (BusinessException)
            {
                mail.NextAttemptAt = now.AddMinutes(2);
                return false;
            }
            mail.Attempts++;
            try
            {
                // Older pending emails stored the complete message with a link on its final line.
                var lastLine = mail.Body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
                var token = Uri.TryCreate(lastLine, UriKind.Absolute, out var previousUrl) ? previousUrl.Segments[^1] : lastLine;
                if (previousUrl?.AbsolutePath.Contains("/ky/bang-thanh-toan/") == true)
                {
                    var link = PaymentPublicLinks.ReadCustomerPath(token!);
                    if (link.SessionId != sessionId) throw new BusinessException("NOT_FOUND", 404);
                    token = link.Token;
                }
                RequireToken(run, token);
                var url = PaymentPublicLinks.Invitation(options, sessionId, token!);
                var subject = $"QTKD – Mời ký bảng thanh toán {statement.Code}";
                var document = JsonSerializer.Deserialize<PaymentSigningDocument>(run.Evidence.Snapshot)!;
                var content = PaymentCustomerEmail.Render(run.Session.CustomerSignerName,
                    "Vui lòng xem bảng thanh toán đã được duyệt và xác nhận ký.",
                    document.Code, document.Customer, document.Contract, document.Period, document.Total,
                    run.Evidence.ExpiresAt, url, "Xem và ký bảng thanh toán");
                await send(mail.Recipient, subject, content.Text, content.Html, ct);
                mail.State = "Sent";
                mail.SentAt = now;
                mail.Body = "";
                repository.Audit(id, null, "PAYMENT_INVITATION_SENT", now, null, "Sent", details: new { SessionId = sessionId });
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                mail.State = "Failed";
                mail.NextAttemptAt = now.AddMinutes(Math.Pow(2, mail.Attempts));
                repository.Audit(id, null, "PAYMENT_INVITATION_FAILED", now, null, "Failed", details: new { SessionId = sessionId, mail.Attempts });
                log.LogWarning("Payment signing invitation {SessionId} failed with {ErrorType}", sessionId, ex.GetType().Name);
            }
            return true;
        }, ct);
    }

    public async Task Expire(Guid sessionId, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        await repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            var now = Now();
            if (run.Session.Status == SigningStatus.Signing && statement.Status == PaymentStatus.Signing && run.Evidence.ExpiresAt <= now)
                End(statement, run, SigningStatus.Failed, "Phiên ký hết hạn.", now);
            return true;
        }, ct);
    }

    private void End(PaymentStatement statement, PaymentSigningRun run, SigningStatus status, string reason, DateTime now)
    {
        var id = run.Session.SigningSessionId;
        run.Session.Status = status;
        run.Session.ResultAt = now;
        run.Session.Reason = reason;
        statement.Status = PaymentStatus.Approved;
        if (run.Invitation is { State: "Pending" or "Failed" } mail)
        {
            mail.State = "Cancelled";
            mail.Body = "";
        }
        repository.Audit(statement.StatementId, null, "PAYMENT_SIGNING_ENDED", now, "Signing", "Approved", reason,
            new { SessionId = id, Result = status.ToString() });
        foreach (var recipient in new[] { run.Session.SentBy, run.Session.CompanySignerId }.Distinct())
            repository.Notify(statement.StatementId, recipient, $"payment:signing:{id:D}:{recipient:D}:ended",
                "Phiên ký bảng thanh toán đã kết thúc. Vui lòng kiểm tra lý do.", now);
    }

    private async Task RequireCreator(Actor actor, Guid? createdBy, CancellationToken ct)
    {
        if (actor.Role is not ("Accountant" or "AccountingManager") ||
            createdBy != actor.Id ||
            !await repository.HasPermission(actor.Id, "payments.view", ct))
            throw new BusinessException("FORBIDDEN", 403);
    }

    private async Task<PaymentCompanyRepresentative> RequireCompanyRepresentative(PaymentSigningSource source, CancellationToken ct) =>
        await ResolveCompanyRepresentative(source, ct) ?? throw new BusinessException(
            source.WorkflowVersion < PaymentApprovalRoute.DirectBoardRoutingMinVersion
                ? "PAYMENT_DIRECTOR_REQUIRED" : "PAYMENT_COMPANY_REPRESENTATIVE_REQUIRED", 422);

    private async Task<PaymentCompanyRepresentative?> ResolveCompanyRepresentative(PaymentSigningSource source, CancellationToken ct)
    {
        if (source.WorkflowVersion >= PaymentApprovalRoute.DirectBoardRoutingMinVersion)
            return source.FinalRepresentative;

        var director = await repository.Director(ct);
        return director is null ? null : new PaymentCompanyRepresentative(director, UserRole.BoardChair);
    }

    private async Task<PaymentSigningSource> RequireCompanySigner(Actor actor, PaymentSigningRun run, CancellationToken ct)
    {
        if (run.Session.CompanySignerId != actor.Id)
            throw new BusinessException("FORBIDDEN", 403);

        var (source, representative) = await RequireSessionRepresentative(run, ct);
        if (actor.Role != representative.Role.ToString())
            throw new BusinessException("FORBIDDEN", 403);
        return source;
    }

    private async Task<PaymentSigningSource> RequireCompanyLink(PaymentSigningRun run, string token, CancellationToken ct)
    {
        RequireTokenHash(token, run.Evidence.CompanyTokenHash);
        if (!long.TryParse(token.AsSpan(48), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var expiration) ||
            expiration <= Now().Ticks)
            throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE");

        var (source, _) = await RequireSessionRepresentative(run, ct);
        return source;
    }

    private async Task<(PaymentSigningSource Source, PaymentCompanyRepresentative Representative)> RequireSessionRepresentative(
        PaymentSigningRun run, CancellationToken ct)
    {
        if (run.Session.StatementId is not Guid statementId ||
            !await repository.HasPermission(run.Session.CompanySignerId, "payments.view", ct))
            throw new BusinessException("FORBIDDEN", 403);

        var source = await repository.SigningSource(statementId, ct);
        var representative = await ResolveCompanyRepresentative(source, ct);
        if (representative is null || representative.Signer.Id != run.Session.CompanySignerId)
            throw new BusinessException("FORBIDDEN", 403);

        return (source, representative);
    }

    private void RequireAwaitingCompany(PaymentStatement statement, PaymentSigningRun run, PaymentSigningSource source)
    {
        RequireRunning(statement, run);
        if (run.Session.CompanySignedAt.HasValue) throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE");
        RequireSnapshot(source, run);
    }

    private static PaymentSigningPreview Preview(PaymentSigningRun run, PaymentSigningSource source) =>
        new(JsonSerializer.Deserialize<PaymentSigningDocument>(run.Evidence.Snapshot)!, run.Evidence.CompanySignerName,
            run.Session.CustomerSignerName, run.Session.CompanySignedAt, run.Evidence.ExpiresAt, source.PriceListCode, SnapshotRole(run.Evidence) ?? source.CompanySignerRole,
            run.Evidence.CompanyCanvas, SnapshotTitle(run.Evidence));

    private static string WithSignerMetadata(string snapshot, string? title, UserRole? companyRole)
    {
        var value = JsonNode.Parse(snapshot)!.AsObject();
        value["customerSignerTitle"] = title;
        value["companySignerRole"] = companyRole?.ToString();
        return value.ToJsonString();
    }

    private static string? SnapshotTitle(SigningEvidence evidence) =>
        JsonNode.Parse(evidence.Snapshot)?["customerSignerTitle"]?.GetValue<string>();

    private static UserRole? SnapshotRole(SigningEvidence evidence) =>
        Enum.TryParse<UserRole>(JsonNode.Parse(evidence.Snapshot)?["companySignerRole"]?.GetValue<string>(), out var role) ? role : null;

    private async Task<Guid> FindStatement(Guid session, CancellationToken ct) =>
        await repository.StatementForSession(session, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    private async Task<PaymentSigningRun> RequireRun(Guid id, Guid session, CancellationToken ct) =>
        await repository.SigningRun(id, session, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    private async Task<PaymentSigningSource> RequireSnapshot(Guid id, PaymentSigningRun run, CancellationToken ct)
    {
        var source = await repository.SigningSource(id, ct);
        RequireSnapshot(source, run);
        return source;
    }

    private static void RequireSnapshot(PaymentSigningSource source, PaymentSigningRun run)
    {
        RequireCurrent(source);
        if (run.Evidence.RequestFingerprint != Hash(JsonSerializer.Serialize(source.Document)))
            throw new BusinessException("PAYMENT_SIGNING_VERSION_CHANGED");
    }

    private static void RequireCurrent(PaymentSigningSource source)
    {
        if (source.HasPendingRequest) throw new BusinessException("PAYMENT_SIGNING_PAUSED");
        if (!source.SourcesCurrent) throw new BusinessException("PAYMENT_SOURCE_CHANGED");
    }

    private void RequireRunning(PaymentStatement statement, PaymentSigningRun run)
    {
        if (run.Session.Status != SigningStatus.Signing || statement.Status != PaymentStatus.Signing || run.Evidence.ExpiresAt <= Now())
            throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE");
    }

    private static void RequireToken(PaymentSigningRun run, string? token) => RequireTokenHash(token, run.Evidence.CustomerTokenHash);

    private static void RequireTokenHash(string? token, string expectedHash)
    {
        if (token is null || token.Length != 64 || !CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(token)), Encoding.ASCII.GetBytes(expectedHash)))
            throw new BusinessException("NOT_FOUND", 404);
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    internal static bool MatchesLegacySignedSnapshot(SigningEvidence evidence, Guid roundId, PaymentStatementRecord record)
    {
        if (!string.Equals(Hash(evidence.Snapshot), evidence.RequestFingerprint, StringComparison.Ordinal)) return false;
        PaymentSigningDocument? signed;
        try { signed = JsonSerializer.Deserialize<PaymentSigningDocument>(evidence.Snapshot); }
        catch (JsonException) { return false; }

        var statement = record.Statement;
        if (signed?.Lines is null || signed.RoundId != roundId || signed.PaymentId != statement.StatementId ||
            signed.Version != statement.Version || signed.Code != statement.Code || signed.Contract != record.ContractCode ||
            signed.Period != statement.BillingPeriod || signed.PriceListId != statement.PriceListId ||
            signed.PriceVersion != record.PriceListVersionNo || signed.VolumePeriodId != statement.VolumePeriodId ||
            signed.VolumeRevision != statement.VolumeRevision || signed.Customer != statement.CustomerNameSnapshot ||
            signed.TaxCode != statement.TaxCodeSnapshot || signed.Address != statement.AddressSnapshot ||
            signed.Representative != statement.RepresentativeSnapshot || signed.Subtotal != statement.Subtotal ||
            signed.Tax != statement.TaxAmount || signed.Total != statement.TotalAmount ||
            signed.Lines.Count != record.Lines.Count || signed.Lines.Select(line => line.Id).Distinct().Count() != signed.Lines.Count)
            return false;

        var current = record.Lines.ToDictionary(line => line.Line.LineId);
        return signed.Lines.All(line => current.TryGetValue(line.Id, out var stored) &&
            line.Quantity == stored.Line.Quantity && line.UnitPrice == stored.Line.UnitPrice &&
            line.Amount == stored.Line.Amount && line.TaxRate == stored.TaxRate);
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static PaymentSigningStatus Status(SigningSession run) => new(run.SigningSessionId, run.Status.ToString(),
        run.CompanySignedAt, run.CustomerSignedAt, run.ResultAt, run.SignedFileId);
}
