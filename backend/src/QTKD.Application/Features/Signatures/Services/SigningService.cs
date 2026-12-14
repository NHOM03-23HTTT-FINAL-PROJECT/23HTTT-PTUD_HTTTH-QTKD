using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Signatures;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Signatures;

public sealed class SigningService(ISigningRepository repository, IContractFileStorage files,
    SigningOptions options, TimeProvider clock)
{
    public async Task<SigningInboxPage> Inbox(Actor actor, SigningInboxQuery query, CancellationToken ct)
    {
        if (query.Page is < 1 or > 100000 || query.Size is < 1 or > 100 || query.Keyword?.Length > 200)
            throw new BusinessException("VALIDATION", 422);
        await RequireInboxSigner(actor, ct);
        return await repository.InboxAsync(actor, query, clock.GetUtcNow().UtcDateTime, ct);
    }

    public async Task<SigningInboxLink> InboxLink(Actor actor, Guid id, CancellationToken ct)
    {
        await RequireInboxSigner(actor, ct);
        var code = await repository.AssignedCodeAsync(actor.Id, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return await repository.LockedAsync(actor, code, async document =>
        {
            // Recheck eligibility after locking; a CanSign grant can be revoked between requests.
            await RequireInboxSigner(actor, ct);
            var session = await Session(document, id, ct);
            if (session.Summary.CompanySignerId != actor.Id) throw new BusinessException("NOT_FOUND", 404);
            RequireSigning(document);
            RequireOpen(session);
            if (document.Version != session.Evidence.DocumentVersion) throw new BusinessException("VERSION_MISMATCH");
            if (session.Summary.CustomerSignedAt is null) throw new BusinessException("CUSTOMER_SIGNATURE_REQUIRED");
            if (session.Summary.CompanySignedAt is not null) throw new BusinessException("SIGNING_CLOSED");
            var body = await repository.CompanyMailBodyAsync(id, ct) ?? throw new BusinessException("SIGNING_LINK_INVALID", 404);
            return new SigningInboxLink(PinnedCompanyLink(body, session.Evidence.CompanyTokenHash));
        }, ct, requireLive: true);
    }

    private async Task RequireInboxSigner(Actor actor, CancellationToken ct)
    {
        if (!actor.CanViewContracts || await repository.SignerAsync(actor.Id, ct) is null)
            throw new BusinessException("FORBIDDEN", 403);
    }

    private string PinnedCompanyLink(string body, string expectedHash)
    {
        if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var configured) ||
            configured.Scheme is not ("https" or "http") || configured.UserInfo.Length != 0)
            throw new BusinessException("SIGNING_NOT_CONFIGURED", 503);
        var prefix = options.PublicBaseUrl.TrimEnd('/') + "/api/v1/signing/public/";
        foreach (var line in body.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!line.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var token = line[prefix.Length..];
            if (token.Length != 64 || token.Any(c => !Uri.IsHexDigit(c)) || Hash(token) != expectedHash) continue;
            if (!Uri.TryCreate(line, UriKind.Absolute, out var link) || link.UserInfo.Length != 0 ||
                !string.Equals(link.GetLeftPart(UriPartial.Authority), configured.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)) continue;
            return line;
        }
        throw new BusinessException("SIGNING_LINK_INVALID", 404);
    }

    public Task<IReadOnlyList<SigningCandidate>> Candidates(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            return repository.CandidatesAsync(ct);
        }, ct);

    public Task<IReadOnlyList<SigningSummary>> List(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, d => VisibleSessions(actor, d, ct), ct);

    public Task<SigningProgress> Progress(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            var sessions = await VisibleSessionData(actor, document, ct);
            var progress = new SigningProgress(document.Title, document.Status, document.MayViewDocument, sessions.Select(ToSummary).ToArray());
            if (!document.MayViewDocument) return progress;
            var snapshot = JsonNode.Parse(sessions.FirstOrDefault()?.SourceSnapshot ?? document.Snapshot);
            var attachments = new List<SigningAttachment>();
            if (snapshot?["attachments"] is JsonArray rows)
                foreach (var row in rows.OfType<JsonObject>())
                    if (Guid.TryParse(row["AttachmentId"]?.ToString(), out var id) && row["FileName"] is JsonValue name)
                        attachments.Add(new SigningAttachment(id, name.ToString()));
            return progress with { Attachments = attachments, ParentCode = snapshot?["parentCode"]?.ToString() };
        }, ct);

    private async Task<IReadOnlyList<SigningSummary>> VisibleSessions(Actor actor, SigningDocument document, CancellationToken ct) =>
        (await VisibleSessionData(actor, document, ct)).Select(ToSummary).ToArray();

    private async Task<SigningSessionData[]> VisibleSessionData(Actor actor, SigningDocument document, CancellationToken ct) =>
        (await repository.SessionsAsync(document.Id, ct))
            .Where(session => document.MayViewDocument || session.CompanySignerId == actor.Id).ToArray();

    public async Task<(FileMetadata File, Stream Content)> DownloadSigned(Actor actor, string code, Guid id, CancellationToken ct)
    {
        var file = await repository.LockedAsync(actor, code, async document =>
        {
            var session = (await Session(document, id, ct)).Summary;
            if ((!document.MayViewDocument && session.CompanySignerId != actor.Id) ||
                session.Status != "Succeeded" || session.SignedFileId is not Guid fileId)
                throw new BusinessException("NOT_FOUND", 404);
            return await repository.SignedFileAsync(document.Id, fileId, ct)
                ?? throw new BusinessException("NOT_FOUND", 404);
        }, ct);
        return (file, files.Open(file));
    }

    public Task<SigningFormOptions> FormOptions(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            if (!document.MayViewDocument) throw new BusinessException("FORBIDDEN", 403);
            var defaults = CustomerDefaults(document);
            var candidates = await repository.CandidatesAsync(ct);
            var approver = await repository.DefaultSignerAsync(document.Id, ct);
            return new SigningFormOptions(document.Code, document.Title, document.Status, document.Version,
                PublicSnapshot(document.Snapshot), defaults, candidates, options.CompanyIdentity,
                candidates.Any(signer => signer.Id == approver) ? approver : null);
        }, ct);

    public Task<SigningSummary> Start(Actor actor, string code, StartSigningRequest request, string key, CancellationToken ct)
    {
        SigningValidator.Start(request);
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(char.IsControl))
            throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 400);
        RequireConfigured();
        var sessionId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{actor.Id}:{code}:{key}"))[..16]);
        return repository.LockedAsync(actor, code, document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            return StartCore(document, actor, request, sessionId, ct);
        }, ct, requireLive: true);
    }

    /// <summary>
    /// Opens signing for both parties once the board has approved a contract: the board member who approved signs for
    /// the company and the customer's contact on record signs for the customer. Failures leave the contract Approved
    /// and tell its owner, who can still start signing by hand.
    /// </summary>
    public async Task<SigningSummary?> AutoStart(string code, Guid roundId, CancellationToken ct)
    {
        try
        {
            RequireConfigured();
            var sessionId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"auto:{code}:{roundId}"))[..16]);
            return await repository.LockedAsync(null, code, async document =>
            {
                if (await repository.SessionAsync(document.Id, sessionId, ct) is { } existing) return ToSummary(existing.Summary);
                var customer = CustomerDefaults(document);
                var request = new StartSigningRequest
                {
                    BaseVersion = document.Version,
                    CompanySignerId = await repository.DefaultSignerAsync(document.Id, ct) ?? throw new BusinessException("SIGNER_UNAVAILABLE", 409),
                    CustomerSignerName = customer.Name, CustomerSignerTitle = customer.Title, CustomerSignerEmail = customer.Email
                };
                SigningValidator.Start(request);
                return await StartCore(document, new Actor(document.OwnerId, "SalesStaff", Guid.Empty, ""), request, sessionId, ct);
            }, ct, requireLive: true);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            var reason = error is BusinessException business ? AutoStartReason(business.Code) : "Lỗi hệ thống khi mở phiên ký.";
            await repository.NotifyOwnerAsync(code, $"Hợp đồng {code} đã được duyệt nhưng chưa tự gửi ký được: {reason} Hãy gửi ký thủ công.", ct);
            return null;
        }
    }

    private static string AutoStartReason(string code) => code switch
    {
        "VALIDATION" => "thiếu tên, chức danh hoặc email hợp lệ của người ký phía khách hàng.",
        "SIGNER_UNAVAILABLE" => "thành viên Ban Giám đốc vừa duyệt không có quyền ký.",
        "SIGNING_NOT_CONFIGURED" => "hệ thống chưa cấu hình ký điện tử.",
        "SIGNING_ALREADY_EXISTS" => "hợp đồng đã có phiên ký khác.",
        "SIGNING_REQUIRES_APPROVED" => "hợp đồng không còn ở trạng thái Đã duyệt.",
        _ => $"mã lỗi {code}."
    };

    private void RequireConfigured()
    {
        if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme is not ("https" or "http") || options.LinkLifetimeHours is < 1 or > 8760)
            throw new BusinessException("SIGNING_NOT_CONFIGURED", 503);
    }

    private static SigningCustomerContact CustomerDefaults(SigningDocument document)
    {
        var snapshot = JsonNode.Parse(document.Snapshot)!.AsObject();
        var contact = snapshot["customerContact"];
        var customer = snapshot["document"]?["CustomerSnapshot"]?.GetValue<string>();
        var original = string.IsNullOrWhiteSpace(customer) ? null : JsonNode.Parse(customer);
        static string Text(JsonNode? node) => node?.GetValue<string>() ?? "";
        return new SigningCustomerContact(
            Text(original?["representative"] ?? original?["Representative"] ?? contact?["Name"]),
            Text(original?["contactTitle"] ?? original?["ContactTitle"] ?? contact?["Title"]),
            Text(original?["email"] ?? original?["Email"] ?? contact?["Email"]));
    }

    private async Task<SigningSummary> StartCore(SigningDocument document, Actor actor, StartSigningRequest request, Guid sessionId, CancellationToken ct)
    {
        var fingerprint = Hash(JsonSerializer.Serialize(request));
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
    }

    public Task<SigningSummary> Cancel(Actor actor, string code, Guid id, SigningReasonRequest request, CancellationToken ct)
    {
        var reason = SigningValidator.Reason(request.Reason);
        return repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            var session = await Session(document, id, ct);
            if (session.Summary.Status == "Cancelled") return ToSummary(session.Summary);
            if (document.Status is not ("Signing" or "Approved"))
                throw new BusinessException("SIGNING_CLOSED", 409, new { status = document.Status });
            if (session.Summary.Status is not ("PendingSend" or "Signing")) throw new BusinessException("SIGNING_CLOSED");
            await repository.CancelAsync(document, session, actor, reason, clock.GetUtcNow().UtcDateTime, ct);
            return ToSummary((await Session(document, id, ct)).Summary);
        }, ct, requireLive: true);
    }

    public Task<SigningSummary> Retry(Actor actor, string code, Guid id, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            RequireSigning(document);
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
            open && !signed && document.Status == "Signing" && document.Version == session.Evidence.DocumentVersion &&
                (party == "customer" || summary.CustomerSignedAt is not null && await repository.SignerAsync(summary.CompanySignerId, ct) is not null),
            PublicSnapshot(session.Evidence.Snapshot), session.Evidence.ExpiresAt);
    }, ct);

    public Task<PublicSigningView> Sign(string token, SignCanvasRequest request, CancellationToken ct)
    {
        var canvas = SigningValidator.Canvas(request.Canvas);
        return Public(token, async (document, session, party) =>
        {
            if ((party == "customer" ? session.Summary.CustomerSignedAt : session.Summary.CompanySignedAt) is not null)
                return View(document, session, party);
            RequireSigning(document);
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

    /// <summary>Only the customer may decline, before signing; the document returns to Approved for the owner.</summary>
    public Task<PublicSigningView> Decline(string token, SigningReasonRequest request, CancellationToken ct)
    {
        var reason = SigningValidator.Reason(request.Reason);
        return Public(token, async (document, session, party) =>
        {
            if (party != "customer") throw new BusinessException("FORBIDDEN", 403);
            if (session.Summary.Status == "Declined") return View(document, session, party);
            RequireSigning(document);
            RequireOpen(session);
            if (session.Summary.CustomerSignedAt is not null) throw new BusinessException("SIGNING_CLOSED");
            await repository.DeclineAsync(document, session, reason, clock.GetUtcNow().UtcDateTime, ct);
            return View(document, await Session(document, session.Summary.Id, ct), party);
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
    private static void RequireSigning(SigningDocument d)
    {
        if (d.Status != "Signing") throw new BusinessException("SIGNING_CLOSED", 409, new { status = d.Status });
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
        s.ExpiresAt, s.Reason, s.SignedFileId, s.Deliveries.Select(m => new SigningMailState(m.Party, m.State, m.Attempts, m.SentAt)).ToArray())
        { RequestedByName = s.RequestedByName };

    private static string Artifact(SigningDocument document, SigningSessionRecord session, string companyCanvas, DateTime now)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        static string Signature(string? canvas, string name, DateTime? at) =>
            $"<div><img alt=\"Chữ ký {E(name)}\" src=\"{E(canvas)}\"><br><small>{at:O}</small></div>";
        var body = SigningDocumentHtml.Render(session.Evidence.Snapshot,
            Signature(companyCanvas, session.Summary.CompanySignerName, now),
            Signature(session.Evidence.CustomerCanvas, session.Summary.CustomerSignerName, session.Summary.CustomerSignedAt));
        return $"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><title>{E(document.Code)} – Bằng chứng ký mô phỏng</title>" +
            $"<style>body{{margin:0;padding:24px;background:#eef2f7}}.evidence{{max-width:880px;margin:0 auto 16px;font:14px/1.5 system-ui,sans-serif;color:#475569}}.doc{{max-width:880px;margin:0 auto}}{SigningDocumentHtml.Styles}</style>" +
            $"<p class=\"evidence\">Bằng chứng ký mô phỏng trên bảng trắng; không phải chữ ký số có chứng thư. Phiên {session.Summary.Id}; phiên bản {session.Evidence.DocumentVersion}.</p>{body}</html>";
    }
}
