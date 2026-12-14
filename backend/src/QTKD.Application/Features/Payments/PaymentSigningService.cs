using System.Net;
using MailAddress = System.Net.Mail.MailAddress;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
    SigningOptions options, TimeProvider clock, ILogger<PaymentSigningService> log)
{
    public async Task<PaymentSigningOptions> Options(Actor actor, Guid id, CancellationToken ct)
    {
        var header = await repository.Header(id, ct);
        await RequireAccounting(actor, header.CreatedById, ct);
        if (header.Status != PaymentStatus.Approved) throw new BusinessException("PAYMENT_NOT_APPROVED");
        var source = await repository.SigningSource(id, ct);
        RequireCurrent(source);
        var companySigner = (await RequireCompanyRepresentative(source, ct)).Signer;
        return new(id, header.Code, header.Status.ToString(), companySigner.Id, companySigner.Name,
            source.Document.Representative, source.CustomerEmail);
    }

    public Task<PaymentSigningStatus> Start(Actor actor, Guid id, Guid requestId, StartPaymentSigning request, CancellationToken ct)
    {
        if (requestId == Guid.Empty) throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 422);
        // Derive a globally unique identifier from both the resource and the caller's retry key.
        var key = Hash($"{id:D}:{requestId:D}");
        var sessionId = new Guid(Convert.FromHexString(key)[..16]);
        return repository.WithLock(id, async statement =>
        {
            await RequireAccounting(actor, statement.CreatedBy, ct);
            var prior = await repository.SigningRun(id, sessionId, ct);
            if (prior is not null)
            {
                if (prior.Session.SentBy != actor.Id ||
                    request.CustomerName is not null && prior.Session.CustomerSignerName != request.CustomerName.Trim() ||
                    request.CustomerEmail is not null && !string.Equals(prior.Session.CustomerSignerEmail, request.CustomerEmail.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new BusinessException("IDEMPOTENCY_KEY_REUSED");
                return Status(prior.Session);
            }

            if (statement.Status == PaymentStatus.Signing)
            {
                var current = await repository.SigningRun(id, null, ct);
                throw new BusinessException("PAYMENT_SIGNING_IN_PROGRESS", details: current is null ? null : Status(current.Session));
            }
            if (statement.Status != PaymentStatus.Approved) throw new BusinessException("PAYMENT_NOT_APPROVED");
            var source = await repository.SigningSource(id, ct);
            RequireCurrent(source);
            var last = await repository.SigningRun(id, null, ct);
            if (last?.Session.Status == SigningStatus.Declined && last.Evidence.DocumentVersion == source.Document.Version &&
                last.Evidence.RequestFingerprint == Hash(JsonSerializer.Serialize(source.Document)))
                throw new BusinessException("PAYMENT_SIGNING_NEEDS_REVISION");
            var companySigner = (await RequireCompanyRepresentative(source, ct)).Signer;
            var name = (request.CustomerName ?? source.Document.Representative).Trim();
            var email = (request.CustomerEmail ?? source.CustomerEmail)?.Trim();
            if (name.Length is 0 or > 200 || name.Any(char.IsControl) || email is null || email.Length > 254 ||
                !MailAddress.TryCreate(email, out var parsed) || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
                throw new BusinessException("PAYMENT_CUSTOMER_SIGNER_REQUIRED", 422);
            var now = Now();
            var session = new SigningSession
            {
                SigningSessionId = sessionId, RecordType = DocumentRecordType.PaymentStatement, StatementId = id,
                ProviderSessionId = sessionId.ToString("D"), CompanySignerId = companySigner.Id, CustomerSignerName = name,
                CustomerSignerEmail = email, Status = SigningStatus.Signing, SentBy = actor.Id, SentAt = now
            };
            var snapshot = JsonSerializer.Serialize(source.Document);
            repository.Add(session, new SigningEvidence
            {
                SigningSessionId = sessionId, DocumentVersion = source.Document.Version, Snapshot = snapshot,
                RequestFingerprint = Hash(snapshot), CompanySignerName = companySigner.Name, CompanySignerEmail = companySigner.Email,
                CustomerTokenHash = Hash(NewToken()), CompanyTokenHash = Hash(NewToken()), CreatedAt = now,
                ExpiresAt = now.AddHours(Math.Clamp(options.LinkLifetimeHours, 1, 720))
            });
            statement.Status = PaymentStatus.Signing;
            repository.Audit(id, actor.Id, "PAYMENT_SIGNING_STARTED", now, "Approved", "Signing",
                details: new { SessionId = sessionId, source.Document.RoundId, source.Document.Version });
            repository.Notify(id, companySigner.Id, $"payment:signing:{sessionId:D}:director", "Bạn có bảng thanh toán chờ ký đại diện công ty.", now);
            return Status(session);
        }, ct);
    }

    public Task<PaymentSigningStatus> CompanySign(Actor actor, Guid id, Guid sessionId, CancellationToken ct) =>
        repository.WithLock(id, async statement =>
        {
            var run = await RequireRun(id, sessionId, ct);
            if (run.Session.CompanySignerId != actor.Id)
                throw new BusinessException("FORBIDDEN", 403);
            var source = await repository.SigningSource(id, ct);
            var representative = await ResolveCompanyRepresentative(source, ct);
            if (representative is null || representative.Signer.Id != actor.Id || actor.Role != representative.Role.ToString())
                throw new BusinessException("FORBIDDEN", 403);
            if (run.Session.CompanySignedAt.HasValue && run.Session.Status is SigningStatus.Signing or SigningStatus.Succeeded)
                return Status(run.Session);
            RequireRunning(statement, run);
            RequireSnapshot(source, run);
            if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var baseUrl) ||
                baseUrl.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(baseUrl.UserInfo) ||
                !string.IsNullOrEmpty(baseUrl.Query) || !string.IsNullOrEmpty(baseUrl.Fragment))
                throw new BusinessException("SIGNING_PUBLIC_URL_NOT_CONFIGURED", 503);
            var now = Now();
            var token = NewToken();
            run.Evidence.CustomerTokenHash = Hash(token);
            run.Session.CompanySignedAt = now;
            repository.Add(new MailOutbox
            {
                Id = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, PaymentStatementId = id,
                SigningSessionId = sessionId, Recipient = run.Session.CustomerSignerEmail, State = "Pending",
                Subject = "QTKD – Mời ký bảng thanh toán (mô phỏng)", CreatedBy = actor.Id, CreatedAt = now, NextAttemptAt = now,
                Body = $"Vui lòng mở liên kết riêng để xem và ký bảng thanh toán {statement.Code}:\n" +
                    $"{options.PublicBaseUrl.TrimEnd('/')}/api/v1/payment-signing/public/{sessionId:D}/{token}\n"
            });
            repository.Audit(id, actor.Id, "PAYMENT_COMPANY_SIGNED", now, "WaitingCompany", "WaitingCustomer",
                details: new { SessionId = sessionId });
            return Status(run.Session);
        }, ct);

    public Task<PaymentSigningStatus> RetryInvitation(Actor actor, Guid id, Guid sessionId, CancellationToken ct) =>
        repository.WithLock(id, async statement =>
        {
            await RequireAccounting(actor, statement.CreatedBy, ct);
            var run = await RequireRun(id, sessionId, ct);
            RequireRunning(statement, run);
            await RequireSnapshot(id, run, ct);
            var mail = run.Invitation ?? throw new BusinessException("PAYMENT_COMPANY_SIGNATURE_REQUIRED");
            if (mail.State == "Failed")
            {
                mail.State = "Pending";
                mail.Attempts = 0;
                mail.NextAttemptAt = Now();
                repository.Audit(id, actor.Id, "PAYMENT_INVITATION_RETRIED", mail.NextAttemptAt, "Failed", "Pending",
                    details: new { SessionId = sessionId });
            }
            return Status(run.Session);
        }, ct);

    public async Task<PaymentSigningDocument> Review(Guid sessionId, string token, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        var run = await RequireRun(id, sessionId, ct);
        RequireToken(run, token);
        if (run.Session.Status != SigningStatus.Signing || run.Evidence.ExpiresAt <= Now() ||
            run.Session.CompanySignedAt is null || run.Invitation?.State != "Sent")
            throw new BusinessException("PAYMENT_SIGNING_UNAVAILABLE", 409);
        await RequireSnapshot(id, run, ct);
        return JsonSerializer.Deserialize<PaymentSigningDocument>(run.Evidence.Snapshot)!;
    }

    public async Task<PaymentSigningStatus> Callback(Guid sessionId, PaymentSigningCallback result, CancellationToken ct)
    {
        var id = await FindStatement(sessionId, ct);
        var reason = result.Reason?.Trim();
        if (result.Result is not ("Signed" or "Declined" or "Failed") || reason?.Length > 400 ||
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
                await RequireSnapshot(id, run, ct);
                if (expected != SigningStatus.Succeeded)
                {
                    End(statement, run, expected, reason!, now);
                    return Status(run.Session);
                }

                var document = JsonSerializer.Deserialize<PaymentSigningDocument>(run.Evidence.Snapshot)!;
                var content = Encoding.UTF8.GetBytes(PaymentSigningHtml.Render(document, run.Session, run.Evidence.CompanySignerName, now));
                await using var stream = new MemoryStream(content);
                staged = await storage.StageAsync(stream, $"{document.Code}-da-ky.html", content.Length, ct);
                var file = new Attachment
                {
                    AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, StatementId = id,
                    FilePath = staged.StorageKey, FileName = staged.Name, FileSize = staged.Size, ContentType = "text/html",
                    UploadedBy = run.Session.SentBy, UploadedAt = now
                };
                repository.Add(file);
                run.Session.SignedFileId = file.AttachmentId;
                run.Session.CustomerSignedAt = now;
                run.Session.ResultAt = now;
                run.Session.Status = SigningStatus.Succeeded;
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

    public async Task Deliver(Guid sessionId, Func<string, string?, string, CancellationToken, Task> send, CancellationToken ct)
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
                await send(mail.Recipient, mail.Subject, mail.Body, ct);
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

    private async Task RequireAccounting(Actor actor, Guid? createdBy, CancellationToken ct)
    {
        if (actor.Role is not ("Accountant" or "AccountingManager") ||
            (actor.Role == "AccountingManager" && createdBy != actor.Id) ||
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

    private async Task<Guid> FindStatement(Guid session, CancellationToken ct) =>
        await repository.StatementForSession(session, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    private async Task<PaymentSigningRun> RequireRun(Guid id, Guid session, CancellationToken ct) =>
        await repository.SigningRun(id, session, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    private async Task RequireSnapshot(Guid id, PaymentSigningRun run, CancellationToken ct)
    {
        RequireSnapshot(await repository.SigningSource(id, ct), run);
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

    private static void RequireToken(PaymentSigningRun run, string? token)
    {
        if (token is null || token.Length != 64 || !CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Hash(token)), Encoding.ASCII.GetBytes(run.Evidence.CustomerTokenHash)))
            throw new BusinessException("NOT_FOUND", 404);
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static PaymentSigningStatus Status(SigningSession run) => new(run.SigningSessionId, run.Status.ToString(),
        run.CompanySignedAt, run.CustomerSignedAt, run.ResultAt, run.SignedFileId);
}
