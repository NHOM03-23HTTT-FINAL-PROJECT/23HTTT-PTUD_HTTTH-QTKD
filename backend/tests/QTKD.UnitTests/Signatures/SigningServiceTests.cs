using System.Security.Cryptography;
using System.Text;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Signatures;
using Xunit;

namespace QTKD.UnitTests.Signatures;

public sealed class SigningServiceTests
{
    private readonly Actor actor = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Owner");
    private readonly FakeRepository repository = new();
    private readonly FakeStorage storage = new();
    private readonly FakeApprovals approvals = new();
    private SigningService Service() => new(repository, storage, new SigningOptions { PublicBaseUrl = "https://sign.example.test" }, TimeProvider.System, approvals, new HtmlBytesRenderer());
    private static string Token(char c) => new(c, 64);
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static SignCanvasRequest Canvas() => new() { Canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAAB" };

    public SigningServiceTests() => repository.Document = repository.Document with { OwnerId = actor.Id };

    [Fact]
    public async Task Form_defaults_to_the_approving_director_only_if_still_eligible()
    {
        repository.DefaultSigner = repository.Company.Id;
        Assert.Equal(repository.Company.Id, (await Service().FormOptions(actor, "HD-1", default)).DefaultCompanySignerId);
        repository.DefaultSigner = Guid.NewGuid();
        Assert.Null((await Service().FormOptions(actor, "HD-1", default)).DefaultCompanySignerId);
    }

    [Theory]
    [InlineData("Signing")]
    [InlineData("Approved")]
    public async Task Owner_can_cancel_expired_open_session_in_current_and_legacy_document_states(string status)
    {
        repository.Document = repository.Document with { Status = status };
        repository.Session!.Evidence.ExpiresAt = DateTime.UtcNow.AddDays(-1);
        var result = await Service().Cancel(actor, "HD-1", repository.Session.Summary.Id,
            new() { Reason = "Phiên cũ đã hết hạn." }, default);
        Assert.Equal("Cancelled", result.Status);
        Assert.Equal("Approved", repository.Document.Status);
    }

    [Fact]
    public async Task Signing_only_access_is_scoped_to_the_assigned_session_and_its_signed_file()
    {
        repository.Document = repository.Document with { MayViewDocument = false };
        var assigned = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Selected");
        var other = new Actor(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "Other");
        var session = repository.Session!;
        var file = new FileMetadata(Guid.NewGuid(), "signed.html", 6, "text/html", "private-key");
        repository.Session = session with { Summary = session.Summary with { Status = "Succeeded", SignedFileId = file.Id } };
        repository.SignedFile = file;
        var progress = await Service().Progress(assigned, "HD-1", default);
        Assert.False(progress.MayViewDocument);
        Assert.Empty(progress.Attachments);
        Assert.Equal(session.Summary.Id, Assert.Single(progress.Sessions).Id);
        Assert.Empty((await Service().Progress(other, "HD-1", default)).Sessions);
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(
            () => Service().DownloadSigned(other, "HD-1", session.Summary.Id, default))).Status);
        var downloaded = await Service().DownloadSigned(assigned, "HD-1", session.Summary.Id, default);
        using var content = downloaded.Content;
        Assert.Equal(file.Id, downloaded.File.Id);
    }

    [Fact]
    public async Task Only_the_chief_accountant_downloads_the_signed_document_of_a_price_list()
    {
        var session = repository.Session!;
        var file = new FileMetadata(Guid.NewGuid(), "signed.html", 6, "text/html", "private-key");
        repository.Session = session with { Summary = session.Summary with { Status = "Succeeded", SignedFileId = file.Id } };
        repository.SignedFile = file;
        var chief = new Actor(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Chief");
        var staff = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Staff");
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(
            () => Service().DownloadSignedWithPrice(staff, "BG-1", default))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(
            () => Service().DownloadSignedWithPrice(chief, "BG-2", default))).Status);
        var downloaded = await Service().DownloadSignedWithPrice(chief, "BG-1", default);
        using var content = downloaded.Content;
        Assert.Equal(file.Id, downloaded.File.Id);
        Assert.Equal("signed.pdf", downloaded.File.Name);
        Assert.Equal("application/pdf", downloaded.File.ContentType);
    }

    [Fact]
    public async Task Progress_returns_document_attachment_metadata_without_storage_paths()
    {
        var attachmentId = Guid.NewGuid();
        repository.Document = repository.Document with
        {
            Snapshot = System.Text.Json.JsonSerializer.Serialize(new
            {
                parentCode = "HD-GOC",
                attachments = new[] { new { AttachmentId = attachmentId, FileName = "approved.pdf", FilePath = "private-storage-key" } }
            })
        };

        var progress = await Service().Progress(actor, "HD-1", default);

        Assert.Equal("HD-GOC", progress.ParentCode);
        Assert.Equal(new SigningAttachment(attachmentId, "approved.pdf"), Assert.Single(progress.Attachments));
        Assert.DoesNotContain("private-storage-key", System.Text.Json.JsonSerializer.Serialize(progress));
    }

    [Fact]
    public async Task Form_options_return_customer_defaults_and_remove_storage_keys()
    {
        repository.DefaultSigner = repository.Company.Id;
        repository.Document = repository.Document with { Snapshot = "{\"customerContact\":{\"Name\":\"Customer representative\",\"Title\":\"Director\",\"Email\":\"customer@example.test\"},\"attachments\":[{\"FileName\":\"approved.pdf\",\"FilePath\":\"private-storage-key\"}]}" };
        var form = await Service().FormOptions(actor, "HD-1", default);
        Assert.Equal("Customer representative", form.CustomerSigner.Name);
        Assert.Equal("Director", form.CustomerSigner.Title);
        Assert.Equal("customer@example.test", form.CustomerSigner.Email);
        Assert.Single(form.CompanySigners);
        Assert.DoesNotContain("private-storage-key", form.Snapshot);
        Assert.Contains("approved.pdf", form.Snapshot);
    }

    [Fact]
    public void Sending_requires_customer_representative_title()
    {
        var error = Assert.Throws<BusinessException>(() => SigningValidator.Start(new StartSigningRequest
        {
            BaseVersion = 1, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test"
        }));
        Assert.Equal("VALIDATION", error.Code);
    }

    [Fact]
    public async Task Start_signs_with_the_approving_director_who_signs_first()
    {
        repository.Session = null;
        repository.DefaultSigner = repository.Company.Id;
        repository.Document = repository.Document with { Status = "Approved" };
        await Service().Start(actor, "HD-1", new StartSigningRequest
        {
            BaseVersion = 1, CustomerSignerName = "Đại diện KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "customer@example.test"
        }, "send-1", default);
        Assert.Equal("Blocked", repository.CustomerMail!.State);
        Assert.Equal("Pending", repository.CompanyMail!.State);
        Assert.Equal(repository.Company.Id, repository.Session!.Summary.CompanySignerId);
        Assert.NotEqual(repository.Session!.Evidence.CompanyTokenHash, repository.Session.Evidence.CustomerTokenHash);
        Assert.Contains("approved", repository.Session.Evidence.Snapshot);
        Assert.Contains("signingParties", repository.Session.Evidence.Snapshot);
        Assert.True(repository.RequireLive);
        Assert.DoesNotContain(repository.Session.Evidence.CustomerTokenHash, repository.CustomerMail.Body);
    }

    [Fact]
    public async Task Start_is_idempotent_but_rejects_same_key_changed_payload()
    {
        repository.Session = null;
        repository.DefaultSigner = repository.Company.Id;
        repository.Document = repository.Document with { Status = "Approved" };
        var request = new StartSigningRequest { BaseVersion = 1, CustomerSignerName = "KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "c@example.test" };
        var first = await Service().Start(actor, "HD-1", request, "same-key", default);
        var repeat = await Service().Start(actor, "HD-1", request, "same-key", default);
        Assert.Equal(first.Id, repeat.Id);
        Assert.Equal(1, repository.Creates);
        request.CustomerSignerEmail = "other@example.test";
        var conflict = await Assert.ThrowsAsync<BusinessException>(() => Service().Start(actor, "HD-1", request, "same-key", default));
        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.Code);
    }

    private void UnderReviewWithCustomer(string email) => repository.Document = repository.Document with
    {
        Status = "UnderReview",
        Snapshot = $"{{\"customerContact\":{{\"Name\":\"Đại diện KH\",\"Title\":\"Giám đốc\",\"Email\":\"{email}\"}}}}"
    };

    [Fact]
    public async Task Sign_approval_opens_a_company_first_session_without_changing_the_document()
    {
        repository.Session = null;
        UnderReviewWithCustomer("customer@example.test");
        var round = Guid.NewGuid();

        var link = await Service().OpenSignApproval("HD-1", round, Guid.NewGuid(), repository.Company.Id, "k1", default);

        Assert.StartsWith("https://sign.example.test/api/v1/signing/public/", link);
        Assert.Equal(("UnderReview", 1, true), (repository.Document.Status, repository.Creates, repository.SignApproval));
        Assert.Equal(("Blocked", "Blocked"), (repository.CustomerMail!.State, repository.CompanyMail!.State));
        Assert.Contains("signApproval", repository.Session!.Evidence.Snapshot);
        Assert.Contains(round.ToString(), repository.Session.Evidence.Snapshot);
        Assert.True(repository.RequireLive);
        repository.Document = repository.Document with { Status = "Approved" };
        Assert.Equal("STEP_NOT_READY", (await Assert.ThrowsAsync<BusinessException>(() =>
            Service().OpenSignApproval("HD-1", round, Guid.NewGuid(), repository.Company.Id, "k2", default))).Code);
    }

    [Fact]
    public async Task Sign_approval_opens_even_when_the_customer_contact_has_no_title()
    {
        repository.Session = null;
        repository.Document = repository.Document with
        {
            Status = "UnderReview",
            Snapshot = "{\"customerContact\":{\"Name\":\"Đại diện KH\",\"Title\":null,\"Email\":\"customer@example.test\"}}"
        };

        await Service().OpenSignApproval("HD-1", Guid.NewGuid(), Guid.NewGuid(), repository.Company.Id, "k1", default);

        var parties = System.Text.Json.Nodes.JsonNode.Parse(repository.Session!.Evidence.Snapshot)!["signingParties"]!["customer"]!;
        Assert.Equal("Người đại diện", (string?)parties["title"]);
    }

    [Fact]
    public async Task Board_signature_records_the_approval_before_inviting_the_customer()
    {
        repository.Session = null;
        UnderReviewWithCustomer("customer@example.test");
        var (round, step) = (Guid.NewGuid(), Guid.NewGuid());
        var link = await Service().OpenSignApproval("HD-1", round, step, repository.Company.Id, "k1", default);
        repository.CompanyToken = link[^64..];
        Assert.True((await Service().PublicView(repository.CompanyToken, default)).CanSign);

        await Service().Sign(repository.CompanyToken, Canvas(), default);

        Assert.Equal((round, step, repository.Company.Id), Assert.Single(approvals.Calls));
        Assert.Equal(("Signing", 1), (repository.Document.Status, repository.Signs));
        Assert.Null(storage.Artifact);
    }

    [Fact]
    public async Task Refused_approval_leaves_the_board_signature_unrecorded()
    {
        repository.Session = null;
        UnderReviewWithCustomer("customer@example.test");
        var link = await Service().OpenSignApproval("HD-1", Guid.NewGuid(), Guid.NewGuid(), repository.Company.Id, "k1", default);
        repository.CompanyToken = link[^64..];
        approvals.Fail = true;

        await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(repository.CompanyToken, Canvas(), default));

        Assert.Equal(("UnderReview", 0), (repository.Document.Status, repository.Signs));
    }

    [Fact]
    public async Task Only_customer_can_decline_with_reason_before_signing_and_replay_is_idempotent()
    {
        Assert.Equal("VALIDATION", (await Assert.ThrowsAsync<BusinessException>(() => Service().Decline(Token('A'), new() { Reason = "  " }, default))).Code);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => Service().Decline(Token('B'), new() { Reason = "Sai giá" }, default))).Status);
        Assert.Equal(0, repository.Declines);

        var declined = await Service().Decline(Token('A'), new() { Reason = "Sai giá" }, default);
        Assert.Equal(("Declined", "Approved", 1), (declined.Status, repository.Document.Status, repository.Declines));
        Assert.Equal("Sai giá", repository.Session!.Summary.Reason);
        Assert.False(declined.CanSign);

        var replay = await Service().Decline(Token('A'), new() { Reason = "Khác" }, default);
        Assert.Equal(("Declined", 1), (replay.Status, repository.Declines));
        Assert.Equal("SIGNING_CLOSED", (await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default))).Code);
    }

    [Fact]
    public async Task Customer_signature_stores_the_signed_document_as_a_pdf()
    {
        CompanySigned();
        await Service().Sign(Token('A'), Canvas(), default);
        Assert.EndsWith("-signed.pdf", storage.Name);
    }

    [Fact]
    public async Task Customer_cannot_decline_after_signing()
    {
        CompanySigned();
        await Service().Sign(Token('A'), Canvas(), default);
        Assert.Equal("SIGNING_CLOSED", (await Assert.ThrowsAsync<BusinessException>(() => Service().Decline(Token('A'), new() { Reason = "Đổi ý" }, default))).Code);
        Assert.Equal(0, repository.Declines);
    }

    [Fact]
    public async Task Customer_cannot_sign_before_company()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal("COMPANY_SIGNATURE_REQUIRED", error.Code);
        Assert.Equal(0, repository.Signs);
        Assert.Null(storage.Artifact);
    }

    [Fact]
    public async Task Expired_link_or_ended_parent_prevents_interaction()
    {
        repository.Session!.Evidence.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        var expired = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal("SIGNING_LINK_EXPIRED", expired.Code);
        repository.Session.Evidence.ExpiresAt = DateTime.UtcNow.AddDays(1);
        repository.ParentEnded = true;
        var ended = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", ended.Code);
        Assert.Equal(0, repository.Signs);
    }

    [Fact]
    public async Task Customer_completion_stages_artifact_before_changing_status_and_replay_does_not_sign_twice()
    {
        CompanySigned();
        await Service().Sign(Token('A'), Canvas(), default);
        Assert.Equal("Succeeded", repository.Session!.Summary.Status);
        Assert.Contains("Bằng chứng ký mô phỏng", storage.Artifact);
        Assert.Contains(repository.Document.Code, storage.Artifact);
        repository.Document = repository.Document with { Status = "Signed" };
        await Service().Sign(Token('A'), Canvas(), default);
        Assert.Equal(1, repository.Signs);
    }

    private void CompanySigned()
    {
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { CompanySignedAt = DateTime.UtcNow } };
        repository.Session.Evidence.CompanyCanvas = Canvas().Canvas;
    }

    [Fact]
    public async Task Artifact_failure_does_not_mark_customer_signed()
    {
        CompanySigned();
        storage.Fail = true;
        await Assert.ThrowsAsync<IOException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal(0, repository.Signs);
        Assert.Null(repository.Session!.Summary.CustomerSignedAt);
    }

    [Theory]
    [InlineData("Succeeded", 1, "SIGNING_CLOSED")]
    [InlineData("Cancelled", 1, "SIGNING_CLOSED")]
    [InlineData("Declined", 1, "SIGNING_CLOSED")]
    [InlineData("Signing", -1, "SIGNING_LINK_EXPIRED")]
    public async Task Ended_or_expired_session_cannot_resend_its_invitation(string status, int daysLeft, string code)
    {
        repository.Document = repository.Document with { Status = "Signing", OwnerId = actor.Id };
        repository.Session = repository.Session! with { Summary = repository.Session.Summary with { Status = status },
            Evidence = new SigningEvidence { ExpiresAt = DateTime.UtcNow.AddDays(daysLeft), Snapshot = repository.Document.Snapshot } };
        var refused = await Assert.ThrowsAsync<BusinessException>(() => Service().Retry(actor, repository.Document.Code, repository.Session.Summary.Id, default));
        Assert.Equal(code, refused.Code);
    }

    [Fact]
    public async Task Company_signer_resends_the_customer_invitation_only_after_signing()
    {
        repository.Document = repository.Document with { Status = "Signing" };
        var session = repository.Session!.Summary;
        var companySigner = new Actor(session.CompanySignerId, "BoardChair", Guid.NewGuid(), "Signer");
        Task<SigningSummary> Retry(Actor by) => Service().Retry(by, repository.Document.Code, session.Id, default);

        Assert.Equal("NOT_OWNER", (await Assert.ThrowsAsync<BusinessException>(() => Retry(companySigner))).Code);
        repository.Session = repository.Session with { Summary = session with { CompanySignedAt = DateTime.UtcNow } };
        await Retry(companySigner);
        Assert.Equal("NOT_OWNER", (await Assert.ThrowsAsync<BusinessException>(() => Retry(new Actor(Guid.NewGuid(), companySigner.Role, companySigner.DepartmentId, companySigner.Name)))).Code);
        Assert.Equal(1, repository.Retries);
    }

    [Fact]
    public async Task Non_owner_cannot_send_and_changed_version_cannot_be_signed()
    {
        repository.Document = repository.Document with { OwnerId = Guid.NewGuid() };
        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().Start(actor, "HD-1", new StartSigningRequest
        {
            BaseVersion = 1, CustomerSignerName = "KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "c@example.test"
        }, "key", default));
        Assert.Equal("NOT_OWNER", forbidden.Code);
        repository.Document = repository.Document with { Version = 2 };
        var changed = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal("VERSION_MISMATCH", changed.Code);
    }

    [Fact]
    public async Task Inbox_validates_paging_and_requires_current_eligible_signer()
    {
        var signer = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Signer");
        var invalid = await Assert.ThrowsAsync<BusinessException>(() => Service().Inbox(signer, new() { Size = 101 }, default));
        Assert.Equal("VALIDATION", invalid.Code);
        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().Inbox(actor, new(), default));
        Assert.Equal("FORBIDDEN", forbidden.Code);
        var page = await Service().Inbox(signer, new(), default);
        Assert.True(Assert.Single(page.Items).CanSign);
    }

    [Fact]
    public async Task Inbox_link_is_exact_assignee_only_and_does_not_wait_for_the_customer()
    {
        var signer = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Signer");
        repository.CompanyMail = new() { Body = $"Invitation\nhttps://sign.example.test/api/v1/signing/public/{Token('B')}\nDo not share" };
        var link = await Service().InboxLink(signer, repository.Session!.Summary.Id, default);
        Assert.Equal($"https://sign.example.test/api/v1/signing/public/{Token('B')}", link.Url);
        // Another currently eligible signer still cannot retrieve a session assigned to someone else.
        repository.OtherEligible = Guid.NewGuid();
        var other = new Actor(repository.OtherEligible.Value, "BoardChair", Guid.NewGuid(), "Other signer");
        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(other, repository.Session.Summary.Id, default));
        Assert.Equal("NOT_FOUND", forbidden.Code);
    }

    [Theory]
    [InlineData("https://attacker.test/api/v1/signing/public/", 'B')]
    [InlineData("https://sign.example.test/api/v1/signing/public/", 'A')]
    public async Task Inbox_link_never_returns_other_origin_or_customer_token(string prefix, char token)
    {
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { CustomerSignedAt = DateTime.UtcNow } };
        repository.CompanyMail = new() { Body = prefix + Token(token) };
        var signer = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Signer");
        var invalid = await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default));
        Assert.Equal("SIGNING_LINK_INVALID", invalid.Code);
    }

    [Theory]
    [InlineData("Succeeded")]
    [InlineData("Failed")]
    [InlineData("Cancelled")]
    public async Task Closed_session_cannot_return_company_link(string status)
    {
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { Status = status, CustomerSignedAt = DateTime.UtcNow } };
        var signer = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Signer");
        var closed = await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default));
        Assert.Equal("SIGNING_CLOSED", closed.Code);
    }

    [Fact]
    public async Task Inbox_link_rechecks_version_expiry_live_document_and_signer_grant()
    {
        var signer = new Actor(repository.Company.Id, "BoardMember", Guid.NewGuid(), "Signer");
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { CustomerSignedAt = DateTime.UtcNow } };
        repository.Document = repository.Document with { Version = 2 };
        Assert.Equal("VERSION_MISMATCH", (await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default))).Code);
        repository.Document = repository.Document with { Version = 1 };
        repository.Session.Evidence.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        Assert.Equal("SIGNING_LINK_EXPIRED", (await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default))).Code);
        repository.Session.Evidence.ExpiresAt = DateTime.UtcNow.AddDays(1);
        repository.ParentEnded = true;
        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", (await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default))).Code);
        repository.ParentEnded = false;
        repository.Eligible = false;
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<BusinessException>(() => Service().InboxLink(signer, repository.Session.Summary.Id, default))).Code);
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public string? Artifact;
        public string? Name;
        public bool Fail;
        public async Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            if (Fail) throw new IOException("DISK_FAILED");
            using var reader = new StreamReader(content);
            Artifact = await reader.ReadToEndAsync(ct);
            Name = filename;
            return new() { Name = filename, Size = length, StorageKey = Guid.NewGuid().ToString("N") };
        }
        public void Discard(StagedContractFile file) { }
        public Stream Open(FileMetadata file) => new MemoryStream();
    }

    private sealed class HtmlBytesRenderer : ISigningPdfRenderer
    {
        public byte[] Render(string html) => Encoding.UTF8.GetBytes(html);
    }

    private sealed class FakeApprovals : IBoardSignApproval
    {
        public bool Fail;
        public List<(Guid Round, Guid Step, Guid Signer)> Calls { get; } = [];
        public Task Approve(Guid documentId, Guid roundId, Guid stepId, int version, Guid signerId, string key, CancellationToken ct)
        {
            if (Fail) throw new BusinessException("STEP_NOT_READY");
            Calls.Add((roundId, stepId, signerId));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRepository : ISigningRepository
    {
        public SigningDocument Document = new(Guid.NewGuid(), "HD-1", "Hợp đồng", "Signing", 1, Guid.NewGuid(), null, "{\"approved\":true}");
        public SigningCandidate Company = new(Guid.NewGuid(), "Giám đốc", "director@example.test");
        public SigningSessionRecord? Session;
        public MailOutbox? CustomerMail, CompanyMail;
        public bool RequireLive, ParentEnded, SignApproval;
        public string? CompanyToken;
        public bool Eligible = true;
        public Guid? OtherEligible;
        public Guid? DefaultSigner;
        public FileMetadata? SignedFile;
        public int Signs, Creates, Declines;
        public FakeRepository()
        {
            var id = Guid.NewGuid();
            Session = new(new(id, "Signing", Company.Id, Company.Name, "Khách hàng", "c@example.test", DateTime.UtcNow,
                null, null, null, DateTime.UtcNow.AddDays(1), null, null, []), new SigningEvidence
            {
                SigningSessionId = id, DocumentVersion = 1, CustomerTokenHash = Hash(Token('A')), CompanyTokenHash = Hash(Token('B')),
                ExpiresAt = DateTime.UtcNow.AddDays(1), Snapshot = Document.Snapshot
            });
        }
        public Task<T> LockedAsync<T>(Actor? actor, string code, Func<SigningDocument, Task<T>> action, CancellationToken ct, bool requireLive = false)
        {
            RequireLive = requireLive;
            if (requireLive && ParentEnded) throw new BusinessException("CONTRACT_LIFECYCLE_ENDED");
            return action(Document);
        }
        public Task<IReadOnlyList<SigningCandidate>> CandidatesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SigningCandidate>>([Company]);
        public Task<Guid?> DefaultSignerAsync(Guid documentId, CancellationToken ct) => Task.FromResult(DefaultSigner);
        public Task<(string Code, Guid SessionId)?> SignedWithPriceAsync(string priceCode, CancellationToken ct) =>
            Task.FromResult<(string, Guid)?>(priceCode == "BG-1" && Session is not null ? (Document.Code, Session.Summary.Id) : null);
        public Task<FileMetadata?> SignedFileAsync(Guid documentId, Guid fileId, CancellationToken ct) =>
            Task.FromResult(SignedFile?.Id == fileId && Document.Id == documentId ? SignedFile : null);
        public Task<IReadOnlyList<SigningSessionData>> SessionsAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<SigningSessionData>>(Session is null ? [] : [Session.Summary]);
        public Task<SigningCandidate?> SignerAsync(Guid id, CancellationToken ct) => Task.FromResult<SigningCandidate?>(Eligible && (id == Company.Id || id == OtherEligible) ? Company : null);
        public Task<SigningInboxPage> InboxAsync(Actor a, SigningInboxQuery q, DateTime n, CancellationToken ct) => Task.FromResult(new SigningInboxPage(
            [new(Session!.Summary.Id, Document.Code, Document.Title, "contract", "signing", Session.Summary.Status, "Customer", "Owner", Session.Summary.SentAt, Session.Evidence.ExpiresAt, Session.Summary.CustomerSignedAt, true)], 1, q.Page, q.Size));
        public Task<string?> AssignedCodeAsync(Guid signer, Guid id, CancellationToken ct) => Task.FromResult(Session?.Summary.Id == id && Session.Summary.CompanySignerId == signer ? Document.Code : null);
        public Task<string?> CompanyMailBodyAsync(Guid id, CancellationToken ct) => Task.FromResult(CompanyMail?.Body);
        public Task<SigningSessionRecord?> SessionAsync(Guid d, Guid id, CancellationToken ct) => Task.FromResult(Session?.Summary.Id == id ? Session : null);
        public Task<(string Code, Guid SessionId)?> ResolveTokenAsync(string hash, CancellationToken ct) => Task.FromResult<(string, Guid)?>((Document.Code, Session!.Summary.Id));
        public Task CreateAsync(SigningDocument d, Actor a, Guid id, StartSigningRequest r, SigningCandidate c, SigningEvidence e, MailOutbox cm, MailOutbox bm, bool signApproval, CancellationToken ct)
        {
            Creates++; CustomerMail = cm; CompanyMail = bm; SignApproval = signApproval;
            if (!signApproval) Document = Document with { Status = "Signing" };
            Session = new(new(id, "PendingSend", c.Id, c.Name, r.CustomerSignerName, r.CustomerSignerEmail, DateTime.UtcNow,
                null, null, null, e.ExpiresAt, null, null, []), e);
            return Task.CompletedTask;
        }
        public Task SignAsync(SigningDocument d, SigningSessionRecord s, string party, string canvas, StagedContractFile? artifact, DateTime now, CancellationToken ct)
        {
            Signs++;
            Session = s with { Summary = party == "company" ? s.Summary with { Status = "Signing", CompanySignedAt = now } : s.Summary with { Status = "Succeeded", CustomerSignedAt = now } };
            if (party == "company") Document = Document with { Status = "Signing" };
            return Task.CompletedTask;
        }
        public Task DeclineAsync(SigningDocument d, SigningSessionRecord s, string r, DateTime n, CancellationToken ct)
        {
            Declines++;
            Document = Document with { Status = "Approved" };
            Session = s with { Summary = s.Summary with { Status = "Declined", Reason = r, ResultAt = n } };
            return Task.CompletedTask;
        }
        public Task CancelAsync(SigningDocument d, SigningSessionRecord s, Actor a, string r, DateTime n, CancellationToken ct)
        {
            Document = Document with { Status = "Approved" };
            Session = s with { Summary = s.Summary with { Status = "Cancelled", Reason = r, ResultAt = n } };
            return Task.CompletedTask;
        }
        public int Retries;
        public Task RetryAsync(SigningSessionRecord session, CancellationToken ct) { Retries++; return Task.CompletedTask; }
        public Task<IReadOnlyList<Guid>> DueMailAsync(DateTime now, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task DeliverAsync(Guid id, Func<string, string, CancellationToken, Task> send, DateTime now, CancellationToken ct) => Task.CompletedTask;
    }
}
