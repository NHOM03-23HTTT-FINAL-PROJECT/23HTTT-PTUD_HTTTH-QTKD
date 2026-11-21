using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Signatures;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Signatures;

public sealed class SigningService(ISigningRepository repository, IContractFileStorage files,
    SigningOptions options, TimeProvider clock)
{
    public Task<IReadOnlyList<SigningCandidate>> Candidates(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, _ => repository.CandidatesAsync(ct), ct);

    public Task<IReadOnlyList<SigningSummary>> List(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync<IReadOnlyList<SigningSummary>>(actor, code, async d =>
            (await repository.SessionsAsync(d.Id, ct)).Select(ToSummary).ToArray(), ct);

    public Task<SigningFormOptions> FormOptions(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            var snapshot = JsonNode.Parse(document.Snapshot)!.AsObject();
            var contact = snapshot["customerContact"];
            var customer = snapshot["document"]?["CustomerSnapshot"]?.GetValue<string>();
            var original = string.IsNullOrWhiteSpace(customer) ? null : JsonNode.Parse(customer);
            static string Text(JsonNode? node) => node?.GetValue<string>() ?? "";
            var defaults = new SigningCustomerContact(
                Text(original?["representative"] ?? original?["Representative"] ?? contact?["Name"]),
                Text(original?["contactTitle"] ?? original?["ContactTitle"] ?? contact?["Title"]),
                Text(original?["email"] ?? original?["Email"] ?? contact?["Email"]));
            return new SigningFormOptions(document.Code, document.Title, document.Status, document.Version,
                PublicSnapshot(document.Snapshot), defaults, await repository.CandidatesAsync(ct), options.CompanyIdentity);
        }, ct);

    public Task<SigningSummary> Start(Actor actor, string code, StartSigningRequest request, string key, CancellationToken ct)
    {
        SigningValidator.Start(request);
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(char.IsControl))
            throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 400);
        if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme is not ("https" or "http") || options.LinkLifetimeHours is < 1 or > 8760)
            throw new BusinessException("SIGNING_NOT_CONFIGURED", 503);
        var sessionId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{actor.Id}:{code}:{key}"))[..16]);
        var fingerprint = Hash(JsonSerializer.Serialize(request));
        return repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            var existing = await repository.SessionAsync(document.Id, sessionId, ct);
            if (existing is not null)
            {
                if (existing.Evidence.RequestFingerprint != fingerprint)
                    throw new BusinessException("IDEMPOTENCY_CONFLICT");
                return ToSummary(existing.Summary);
            }
            RequireApproved(document);
            ContractRules.RequireVersion(document.Version, request.BaseVersion);
            if ((await repository.SessionsAsync(document.Id, ct)).Any(s => s.Status is "PendingSend" or "Signing" or "Succeeded"))
                throw new BusinessException("SIGNING_ALREADY_EXISTS");
            var company = await repository.SignerAsync(request.CompanySignerId, ct)
                ?? throw new BusinessException("SIGNER_UNAVAILABLE", 409);
            var now = clock.GetUtcNow().UtcDateTime;
            var customerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var companyToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var pinned = JsonNode.Parse(document.Snapshot)!.AsObject();
            pinned["signingParties"] = JsonSerializer.SerializeToNode(new
            {
                customer = new { name = request.CustomerSignerName.Trim(), title = request.CustomerSignerTitle.Trim(), email = request.CustomerSignerEmail.Trim() },
                company = new { signerId = company.Id, name = company.Name, email = company.Email, identity = options.CompanyIdentity }
            });
            var evidence = new SigningEvidence
            {
                SigningSessionId = sessionId, DocumentVersion = document.Version, Snapshot = pinned.ToJsonString(),
                RequestFingerprint = fingerprint, CustomerTokenHash = Hash(customerToken), CompanyTokenHash = Hash(companyToken),
                CompanySignerName = company.Name, CompanySignerEmail = company.Email,
                CreatedAt = now, ExpiresAt = now.AddHours(options.LinkLifetimeHours)
            };
            MailOutbox Mail(string party, string email, string token, string state) => new()
            {
                Id = Guid.NewGuid(), RecordType = DocumentRecordType.Contract, ContractId = document.Id, SigningSessionId = sessionId,
                Purpose = "SigningInvitation", SourceId = sessionId, CreatedBy = actor.Id, CreatedAt = now, Party = party, Recipient = email,
                Body = $"QTKD – Mời ký mô phỏng {document.Code}: {document.Title}\n" +
                    $"Mở liên kết riêng để xem hồ sơ và ký trên bảng trắng:\n{options.PublicBaseUrl.TrimEnd('/')}/api/v1/signing/public/{token}\n" +
                    $"Liên kết hết hạn lúc {evidence.ExpiresAt:O}. Không chia sẻ liên kết này.",
                State = state, NextAttemptAt = now
            };
            await repository.CreateAsync(document, actor, sessionId, request, company, evidence,
                Mail("customer", request.CustomerSignerEmail.Trim(), customerToken, "Pending"),
                Mail("company", company.Email, companyToken, "Blocked"), ct);
            return ToSummary((await repository.SessionAsync(document.Id, sessionId, ct))!.Summary);
        }, ct, requireLive: true);
    }

    public Task<SigningSummary> Cancel(Actor actor, string code, Guid id, SigningReasonRequest request, CancellationToken ct)
    {
        var reason = SigningValidator.Reason(request.Reason);
        return repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            var session = await Session(document, id, ct);
            if (session.Summary.Status == "Cancelled") return ToSummary(session.Summary);
            RequireApproved(document);
            if (session.Summary.Status is not ("PendingSend" or "Signing")) throw new BusinessException("SIGNING_CLOSED");
            await repository.CancelAsync(document, session, actor, reason, clock.GetUtcNow().UtcDateTime, ct);
            return ToSummary((await Session(document, id, ct)).Summary);
        }, ct, requireLive: true);
    }

    public Task<SigningSummary> Retry(Actor actor, string code, Guid id, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            RequireApproved(document);
            var session = await Session(document, id, ct);
            RequireOpen(session);
            await repository.RetryAsync(session, ct);
            return ToSummary((await Session(document, id, ct)).Summary);
        }, ct, requireLive: true);

    public Task<PublicSigningView> PublicView(string token, CancellationToken ct) => Public(token, async (document, session, party) =>
    {
        var summary = session.Summary;
        var signed = party == "customer" ? summary.CustomerSignedAt is not null : summary.CompanySignedAt is not null;
        var open = summary.Status is "PendingSend" or "Signing";
        return new PublicSigningView(summary.Id, document.Code, document.Title, party,
            party == "customer" ? summary.CustomerSignerName : summary.CompanySignerName, summary.Status, signed,
            open && !signed && document.Status == "Approved" && (party == "customer" || summary.CustomerSignedAt is not null),
            PublicSnapshot(session.Evidence.Snapshot), session.Evidence.ExpiresAt);
    }, ct);

    public Task<PublicSigningView> Sign(string token, SignCanvasRequest request, CancellationToken ct)
    {
        var canvas = SigningValidator.Canvas(request.Canvas);
        return Public(token, async (document, session, party) =>
        {
            if ((party == "customer" ? session.Summary.CustomerSignedAt : session.Summary.CompanySignedAt) is not null)
                return View(document, session, party);
            RequireApproved(document);
            RequireOpen(session);
            if (document.Version != session.Evidence.DocumentVersion) throw new BusinessException("VERSION_MISMATCH");
            if (party == "company" && session.Summary.CustomerSignedAt is null)
                throw new BusinessException("CUSTOMER_SIGNATURE_REQUIRED");
            if (party == "company" && await repository.SignerAsync(session.Summary.CompanySignerId, ct) is null)
                throw new BusinessException("SIGNER_UNAVAILABLE");
            var now = clock.GetUtcNow().UtcDateTime;
            StagedContractFile? artifact = null;
            try
            {
                if (party == "company")
                {
                    var html = Artifact(document, session, canvas, now);
                    var bytes = Encoding.UTF8.GetBytes(html);
                    using var stream = new MemoryStream(bytes);
                    artifact = await files.StageAsync(stream, $"{document.Code}-{session.Summary.Id:N}-signed.html", bytes.Length, ct);
                }
                await repository.SignAsync(document, session, party, canvas, artifact, now, ct);
                return View(document, await Session(document, session.Summary.Id, ct), party);
            }
            catch
            {
                if (artifact is not null) files.Discard(artifact);
                throw;
            }
        }, ct);
    }

    private async Task<T> Public<T>(string token, Func<SigningDocument, SigningSessionRecord, string, Task<T>> action, CancellationToken ct)
    {
        if (token.Length != 64 || token.Any(c => !Uri.IsHexDigit(c))) throw new BusinessException("SIGNING_LINK_INVALID", 404);
        var hash = Hash(token);
        var resolved = await repository.ResolveTokenAsync(hash, ct) ?? throw new BusinessException("SIGNING_LINK_INVALID", 404);
        return await repository.LockedAsync(null, resolved.Code, async document =>
        {
            var session = await Session(document, resolved.SessionId, ct);
            if (session.Evidence.ExpiresAt <= clock.GetUtcNow().UtcDateTime) throw new BusinessException("SIGNING_LINK_EXPIRED", 410);
            var party = session.Evidence.CustomerTokenHash == hash ? "customer" : session.Evidence.CompanyTokenHash == hash ? "company" : null;
            if (party is null) throw new BusinessException("SIGNING_LINK_INVALID", 404);
            return await action(document, session, party);
        }, ct, requireLive: true);
    }

    private static PublicSigningView View(SigningDocument d, SigningSessionRecord s, string party) => new(s.Summary.Id,
        d.Code, d.Title, party, party == "customer" ? s.Summary.CustomerSignerName : s.Summary.CompanySignerName,
        s.Summary.Status, true, false, PublicSnapshot(s.Evidence.Snapshot), s.Evidence.ExpiresAt);
    private async Task<SigningSessionRecord> Session(SigningDocument d, Guid id, CancellationToken ct) =>
        await repository.SessionAsync(d.Id, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
    private static void RequireApproved(SigningDocument d)
    {
        if (d.Status != "Approved") throw new BusinessException("SIGNING_REQUIRES_APPROVED", 409, new { status = d.Status });
    }
    private void RequireOpen(SigningSessionRecord session)
    {
        if (session.Summary.Status is not ("PendingSend" or "Signing")) throw new BusinessException("SIGNING_CLOSED");
        if (session.Evidence.ExpiresAt <= clock.GetUtcNow().UtcDateTime) throw new BusinessException("SIGNING_LINK_EXPIRED", 410);
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static string PublicSnapshot(string snapshot)
    {
        var data = JsonNode.Parse(snapshot)!.AsObject();
        if (data["attachments"] is JsonArray attachments)
            foreach (var attachment in attachments.OfType<JsonObject>()) attachment.Remove("FilePath");
        return data.ToJsonString();
    }

    private static SigningSummary ToSummary(SigningSessionData s) => new(s.Id, s.Status, s.CompanySignerId, s.CompanySignerName,
        s.CustomerSignerName, s.CustomerSignerEmail, s.SentAt, s.CustomerSignedAt, s.CompanySignedAt, s.ResultAt,
        s.ExpiresAt, s.Reason, s.SignedFileId, s.Deliveries.Select(m => new SigningMailState(m.Party, m.State, m.Attempts, m.SentAt)).ToArray());

    private static string Artifact(SigningDocument document, SigningSessionRecord session, string companyCanvas, DateTime now)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        return $"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><title>{E(document.Code)} – Bằng chứng ký mô phỏng</title>" +
            $"<h1>{E(document.Code)} – {E(document.Title)}</h1><p>Bằng chứng ký mô phỏng trên bảng trắng; không phải chữ ký số có chứng thư.</p>" +
            $"<p>Phiên {session.Summary.Id}; phiên bản {session.Evidence.DocumentVersion}</p><h2>Nội dung đã gửi ký</h2>{SigningDocumentHtml.RenderSnapshot(session.Evidence.Snapshot)}" +
            $"<h2>Khách hàng: {E(session.Summary.CustomerSignerName)}</h2><p>{session.Summary.CustomerSignedAt:O}</p><img alt=\"Chữ ký khách hàng\" src=\"{session.Evidence.CustomerCanvas}\">" +
            $"<h2>Doanh nghiệp: {E(session.Summary.CompanySignerName)}</h2><p>{now:O}</p><img alt=\"Chữ ký doanh nghiệp\" src=\"{companyCanvas}\"></html>";
    }
}
