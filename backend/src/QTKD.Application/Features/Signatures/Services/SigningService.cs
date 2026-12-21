using QTKD.Application.Common;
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
    SigningOptions options, TimeProvider clock, IBoardSignApproval? approvals = null, ISigningPdfRenderer? pdf = null)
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
            RequireCompanyTurn(document, session);
            RequireOpen(session);
            if (document.Version != session.Evidence.DocumentVersion) throw new BusinessException("VERSION_MISMATCH");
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
        return AsPdf(file);
    }

    /// <summary>Files signed before PDF export are served as a PDF derivative; the stored bytes stay untouched.</summary>
    private (FileMetadata File, Stream Content) AsPdf(FileMetadata file)
    {
        if (!file.ContentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase)) return (file, files.Open(file));
        using var stored = files.Open(file);
        using var reader = new StreamReader(stored, Encoding.UTF8);
        var bytes = (pdf ?? throw new BusinessException("PDF_RENDERER_UNAVAILABLE", 503)).Render(reader.ReadToEnd());
        return (new FileMetadata(file.Id, Path.ChangeExtension(file.Name, ".pdf"), bytes.LongLength, "application/pdf", file.StorageKey),
            new MemoryStream(bytes, writable: false));
    }

    /// <summary>The signed contract or appendix that carries the price list, for the chief accountant who received it.</summary>
    public async Task<(FileMetadata File, Stream Content)> DownloadSignedWithPrice(Actor actor, string priceCode, CancellationToken ct)
    {
        if (actor.Role != "AccountingManager") throw new BusinessException("FORBIDDEN", 403);
        var signed = await repository.SignedWithPriceAsync(priceCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return await DownloadSigned(actor, signed.Code, signed.SessionId, ct);
    }

    public Task<SigningFormOptions> FormOptions(Actor actor, string code, CancellationToken ct) =>
        repository.LockedAsync(actor, code, async document =>
        {
            if (!document.MayViewDocument) throw new BusinessException("FORBIDDEN", 403);
            var defaults = CustomerDefaults(document);
            var candidates = await repository.CandidatesAsync(ct);
            var approver = await repository.DefaultSignerAsync(document.Id, ct);
            return new SigningFormOptions(document.Code, document.Title, document.Status, document.Version,
                PublicSnapshot(document.Snapshot), defaults, candidates.Where(signer => signer.Id == approver).ToArray(), options.CompanyIdentity,
                candidates.Any(signer => signer.Id == approver) ? approver : null);
        }, ct);

    public Task<SigningSummary> Start(Actor actor, string code, StartSigningRequest request, string key, CancellationToken ct)
    {
        SigningValidator.Start(request);
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(char.IsControl))
            throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 400);
        RequireConfigured();
        var sessionId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"{actor.Id}:{code}:{key}"))[..16]);
        return repository.LockedAsync(actor, code, async document =>
        {
            ContractRules.RequireOwner(actor, document.OwnerId);
            // The Board member who signed off the last step signs for the company again.
            var signer = await repository.DefaultSignerAsync(document.Id, ct) ?? throw new BusinessException("SIGNER_UNAVAILABLE", 409);
            return (await StartCore(document, actor, request, signer, sessionId, null, ct)).Summary;
        }, ct, requireLive: true);
    }

    /// <summary>
    /// Opens the session of the Board's final step: the Board member signs for the company first, which also
    /// completes the approval; the customer is invited afterwards. Each call replaces an unsigned earlier session.
    /// </summary>
    public async Task<string> OpenSignApproval(string code, Guid roundId, Guid stepId, Guid signerId, string key, CancellationToken ct)
    {
        RequireConfigured();
        var sessionId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"approval:{code}:{roundId}:{key}"))[..16]);
        return await repository.LockedAsync(null, code, async document =>
        {
            if (await repository.SessionAsync(document.Id, sessionId, ct) is { } existing)
                return PinnedCompanyLink(await repository.CompanyMailBodyAsync(sessionId, ct) ?? "", existing.Evidence.CompanyTokenHash);
            if (document.Status != "UnderReview") throw new BusinessException("STEP_NOT_READY", 409);
            var customer = CustomerDefaults(document);
            var request = new StartSigningRequest
            {
                BaseVersion = document.Version,
                CustomerSignerName = customer.Name, CustomerSignerEmail = customer.Email,
                // The Board cannot fill in the customer's details, so a missing title must not stop its approval.
                CustomerSignerTitle = string.IsNullOrWhiteSpace(customer.Title) ? "Người đại diện" : customer.Title
            };
            SigningValidator.Start(request);
            var approval = new SignApproval(roundId, stepId, document.Version);
            return (await StartCore(document, new Actor(signerId, "", Guid.Empty, ""), request, signerId, sessionId, approval, ct)).CompanyLink;
        }, ct, requireLive: true);
    }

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

    private async Task<(SigningSummary Summary, string CompanyLink)> StartCore(SigningDocument document, Actor actor, StartSigningRequest request,
        Guid companySignerId, Guid sessionId, SignApproval? approval, CancellationToken ct)
    {
        var fingerprint = Hash(JsonSerializer.Serialize(request));
        var existing = await repository.SessionAsync(document.Id, sessionId, ct);
        if (existing is not null)
        {
            if (existing.Evidence.RequestFingerprint != fingerprint)
                throw new BusinessException("IDEMPOTENCY_CONFLICT");
            return (ToSummary(existing.Summary), "");
        }
        if (approval is null) RequireApproved(document);
        ContractRules.RequireVersion(document.Version, request.BaseVersion);
        // An unsigned sign-approval session of an earlier attempt is replaced by the repository.
        if ((await repository.SessionsAsync(document.Id, ct)).Any(s => s.Status is "Succeeded" || approval is null && s.Status is "PendingSend" or "Signing"))
            throw new BusinessException("SIGNING_ALREADY_EXISTS");
        var company = await repository.SignerAsync(companySignerId, ct)
            ?? throw new BusinessException("SIGNER_UNAVAILABLE", 409);
        var now = clock.GetUtcNow().UtcDateTime;
        var pinned = JsonNode.Parse(document.Snapshot)!.AsObject();
        pinned["signingParties"] = JsonSerializer.SerializeToNode(new
        {
            customer = new { name = request.CustomerSignerName.Trim(), title = request.CustomerSignerTitle.Trim(), email = request.CustomerSignerEmail.Trim() },
            company = new { signerId = company.Id, name = company.Name, email = company.Email, identity = options.CompanyIdentity }
        });
        if (approval is not null) pinned["signApproval"] = JsonSerializer.SerializeToNode(approval);
        var (evidence, customerToken, companyToken) = CompanyFirstSigning.CreateEvidence(sessionId, document.Version,
            pinned.ToJsonString(), fingerprint, company.Name, company.Email, now, now.AddHours(options.LinkLifetimeHours));
        MailOutbox Mail(string party, string email, string token, string state) => new()
        {
            Id = Guid.NewGuid(), RecordType = DocumentRecordType.Contract, ContractId = document.Id, SigningSessionId = sessionId,
            Purpose = "SigningInvitation", SourceId = sessionId, CreatedBy = actor.Id, CreatedAt = now, Party = party, Recipient = email,
            Body = $"QTKD – Mời ký mô phỏng {document.Code}: {document.Title}\n" +
                $"Mở liên kết riêng để xem hồ sơ và ký trên bảng trắng:\n{options.PublicBaseUrl.TrimEnd('/')}/api/v1/signing/public/{token}\n" +
                $"Liên kết hết hạn lúc {evidence.ExpiresAt:O}. Không chia sẻ liên kết này.",
            State = state, NextAttemptAt = now
        };
        // The company signs first; the customer is invited once it has. The Board opens its own link in the app.
        await repository.CreateAsync(document, actor, sessionId, request, company, evidence,
            Mail("customer", request.CustomerSignerEmail.Trim(), customerToken, "Blocked"),
            Mail("company", company.Email, companyToken, approval is null ? "Pending" : "Blocked"), approval is not null, ct);
        return (ToSummary((await repository.SessionAsync(document.Id, sessionId, ct))!.Summary),
            $"{options.PublicBaseUrl.TrimEnd('/')}/api/v1/signing/public/{companyToken}");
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
            var session = await Session(document, id, ct);
            // Besides the owner, whoever signed for the company may invite the customer again.
            if (actor.Id != session.Summary.CompanySignerId || session.Summary.CompanySignedAt is null)
                ContractRules.RequireOwner(actor, document.OwnerId);
            RequireSigning(document);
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
            open && !signed && document.Version == session.Evidence.DocumentVersion &&
                (party == "customer"
                    ? document.Status == "Signing" && summary.CompanySignedAt is not null
                    : document.Status == CompanyTurnStatus(session) && await repository.SignerAsync(summary.CompanySignerId, ct) is not null),
            PublicSnapshot(session.Evidence.Snapshot), session.Evidence.ExpiresAt);
    }, ct);

    public Task<PublicSigningView> Sign(string token, SignCanvasRequest request, CancellationToken ct)
    {
        var canvas = SigningValidator.Canvas(request.Canvas);
        return Public(token, async (document, session, party) =>
        {
            if ((party == "customer" ? session.Summary.CustomerSignedAt : session.Summary.CompanySignedAt) is not null)
                return View(document, session, party);
            if (party == "company") RequireCompanyTurn(document, session);
            else RequireSigning(document);
            RequireOpen(session);
            if (document.Version != session.Evidence.DocumentVersion) throw new BusinessException("VERSION_MISMATCH");
            if (party == "customer" && session.Summary.CompanySignedAt is null)
                throw new BusinessException("COMPANY_SIGNATURE_REQUIRED");
            if (party == "company" && await repository.SignerAsync(session.Summary.CompanySignerId, ct) is null)
                throw new BusinessException("SIGNER_UNAVAILABLE");
            var now = clock.GetUtcNow().UtcDateTime;
            // Signing the Board's last step is its approval: both commit together or not at all.
            if (party == "company" && ApprovalOf(session) is { } approval)
                await (approvals ?? throw new BusinessException("SIGNING_NOT_CONFIGURED", 503)).Approve(document.Id, approval.RoundId,
                    approval.StepId, approval.Version, session.Summary.CompanySignerId, $"sign:{session.Summary.Id}", ct);
            StagedContractFile? artifact = null;
            try
            {
                if (party == "customer")
                {
                    var bytes = (pdf ?? throw new BusinessException("PDF_RENDERER_UNAVAILABLE", 503))
                        .Render(Artifact(document, session, canvas, now));
                    using var stream = new MemoryStream(bytes);
                    artifact = await files.StageAsync(stream, $"{document.Code}-{session.Summary.Id:N}-signed.pdf", bytes.Length, ct);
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
    private static SignApproval? ApprovalOf(SigningSessionRecord session) =>
        JsonNode.Parse(session.Evidence.Snapshot)?["signApproval"]?.Deserialize<SignApproval>();
    /// <summary>A sign-approval session is signed by the company while the document is still under review.</summary>
    private static string CompanyTurnStatus(SigningSessionRecord session) => ApprovalOf(session) is null ? "Signing" : "UnderReview";
    private static void RequireCompanyTurn(SigningDocument d, SigningSessionRecord session)
    {
        if (d.Status != CompanyTurnStatus(session)) throw new BusinessException("SIGNING_CLOSED", 409, new { status = d.Status });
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

    private static string Artifact(SigningDocument document, SigningSessionRecord session, string customerCanvas, DateTime now)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        static string Signature(string? canvas, string name, DateTime? at, bool seal = false) =>
            (seal ? "<div style=\"position:relative\">" : "<div>") +
            $"<img alt=\"Chữ ký {E(name)}\" src=\"{E(canvas)}\"><br><small>{at:O}</small>" +
            (seal ? $"<img alt=\"Dấu công ty\" src=\"{CompanySeal.DataUri}\" style=\"position:absolute;left:50%;top:50%;width:160px;height:160px;max-width:none;max-height:none;margin:-95px 0 0 -130px;opacity:.85;pointer-events:none\">" : "") +
            "</div>";
        var body = SigningDocumentHtml.Render(session.Evidence.Snapshot,
            Signature(session.Evidence.CompanyCanvas, session.Summary.CompanySignerName, session.Summary.CompanySignedAt, seal: true),
            Signature(customerCanvas, session.Summary.CustomerSignerName, now));
        return $"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><title>{E(document.Code)} – Bằng chứng ký mô phỏng</title>" +
            $"<style>body{{margin:0;padding:24px;background:#eef2f7}}.evidence{{max-width:880px;margin:0 auto 16px;font:14px/1.5 system-ui,sans-serif;color:#475569}}.doc{{max-width:880px;margin:0 auto}}{SigningDocumentHtml.Styles}</style>" +
            $"<p class=\"evidence\">Bằng chứng ký mô phỏng trên bảng trắng; không phải chữ ký số có chứng thư. Phiên {session.Summary.Id}; phiên bản {session.Evidence.DocumentVersion}.</p>{body}</html>";
    }
}
