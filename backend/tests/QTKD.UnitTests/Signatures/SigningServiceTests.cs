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
    private SigningService Service() => new(repository, storage, new SigningOptions { PublicBaseUrl = "https://sign.example.test" }, TimeProvider.System);
    private static string Token(char c) => new(c, 64);
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    private static SignCanvasRequest Canvas() => new() { Canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAAB" };

    public SigningServiceTests() => repository.Document = repository.Document with { OwnerId = actor.Id };

    [Fact]
    public async Task Form_options_return_customer_defaults_and_remove_storage_keys()
    {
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
            BaseVersion = 1, CompanySignerId = repository.Company.Id, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test"
        }));
        Assert.Equal("VALIDATION", error.Code);
    }

    [Fact]
    public async Task Start_pins_snapshot_and_only_customer_mail_is_ready()
    {
        repository.Session = null;
        await Service().Start(actor, "HD-1", new StartSigningRequest
        {
            BaseVersion = 1, CompanySignerId = repository.Company.Id, CustomerSignerName = "Đại diện KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "customer@example.test"
        }, "send-1", default);
        Assert.Equal("Pending", repository.CustomerMail!.State);
        Assert.Equal("Blocked", repository.CompanyMail!.State);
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
        var request = new StartSigningRequest { BaseVersion = 1, CompanySignerId = repository.Company.Id, CustomerSignerName = "KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "c@example.test" };
        var first = await Service().Start(actor, "HD-1", request, "same-key", default);
        var repeat = await Service().Start(actor, "HD-1", request, "same-key", default);
        Assert.Equal(first.Id, repeat.Id);
        Assert.Equal(1, repository.Creates);
        request.CustomerSignerEmail = "other@example.test";
        var conflict = await Assert.ThrowsAsync<BusinessException>(() => Service().Start(actor, "HD-1", request, "same-key", default));
        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.Code);
    }

    [Fact]
    public async Task Company_cannot_sign_before_customer()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('B'), Canvas(), default));
        Assert.Equal("CUSTOMER_SIGNATURE_REQUIRED", error.Code);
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
    public async Task Company_completion_stages_artifact_before_changing_status_and_replay_does_not_sign_twice()
    {
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { CustomerSignedAt = DateTime.UtcNow } };
        repository.Session.Evidence.CustomerCanvas = Canvas().Canvas;
        await Service().Sign(Token('B'), Canvas(), default);
        Assert.Equal("Succeeded", repository.Session.Summary.Status);
        Assert.Contains("Bằng chứng ký mô phỏng", storage.Artifact);
        Assert.Contains(repository.Document.Code, storage.Artifact);
        repository.Document = repository.Document with { Status = "Signed" };
        await Service().Sign(Token('B'), Canvas(), default);
        Assert.Equal(1, repository.Signs);
    }

    [Fact]
    public async Task Artifact_failure_does_not_mark_company_signed()
    {
        repository.Session = repository.Session! with { Summary = repository.Session!.Summary with { CustomerSignedAt = DateTime.UtcNow } };
        storage.Fail = true;
        await Assert.ThrowsAsync<IOException>(() => Service().Sign(Token('B'), Canvas(), default));
        Assert.Equal(0, repository.Signs);
        Assert.Null(repository.Session.Summary.CompanySignedAt);
    }

    [Fact]
    public async Task Non_owner_cannot_send_and_changed_version_cannot_be_signed()
    {
        repository.Document = repository.Document with { OwnerId = Guid.NewGuid() };
        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().Start(actor, "HD-1", new StartSigningRequest
        {
            BaseVersion = 1, CompanySignerId = repository.Company.Id, CustomerSignerName = "KH", CustomerSignerTitle = "Giám đốc", CustomerSignerEmail = "c@example.test"
        }, "key", default));
        Assert.Equal("NOT_OWNER", forbidden.Code);
        repository.Document = repository.Document with { Version = 2 };
        var changed = await Assert.ThrowsAsync<BusinessException>(() => Service().Sign(Token('A'), Canvas(), default));
        Assert.Equal("VERSION_MISMATCH", changed.Code);
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public string? Artifact;
        public bool Fail;
        public async Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            if (Fail) throw new IOException("DISK_FAILED");
            using var reader = new StreamReader(content);
            Artifact = await reader.ReadToEndAsync(ct);
            return new() { Name = filename, Size = length, StorageKey = Guid.NewGuid().ToString("N") };
        }
        public void Discard(StagedContractFile file) { }
        public Stream Open(FileMetadata file) => throw new NotSupportedException();
    }

    private sealed class FakeRepository : ISigningRepository
    {
        public SigningDocument Document = new(Guid.NewGuid(), "HD-1", "Hợp đồng", "Approved", 1, Guid.NewGuid(), null, "{\"approved\":true}");
        public SigningCandidate Company = new(Guid.NewGuid(), "Giám đốc", "director@example.test");
        public SigningSessionRecord? Session;
        public MailOutbox? CustomerMail, CompanyMail;
        public bool RequireLive, ParentEnded;
        public int Signs, Creates;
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
        public Task<IReadOnlyList<SigningSessionData>> SessionsAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<SigningSessionData>>(Session is null ? [] : [Session.Summary]);
        public Task<SigningCandidate?> SignerAsync(Guid id, CancellationToken ct) => Task.FromResult<SigningCandidate?>(Company);
        public Task<SigningSessionRecord?> SessionAsync(Guid d, Guid id, CancellationToken ct) => Task.FromResult(Session?.Summary.Id == id ? Session : null);
        public Task<(string Code, Guid SessionId)?> ResolveTokenAsync(string hash, CancellationToken ct) => Task.FromResult<(string, Guid)?>((Document.Code, Session!.Summary.Id));
        public Task CreateAsync(SigningDocument d, Actor a, Guid id, StartSigningRequest r, SigningCandidate c, SigningEvidence e, MailOutbox cm, MailOutbox bm, CancellationToken ct)
        {
            Creates++; CustomerMail = cm; CompanyMail = bm;
            Session = new(new(id, "PendingSend", c.Id, c.Name, r.CustomerSignerName, r.CustomerSignerEmail, DateTime.UtcNow,
                null, null, null, e.ExpiresAt, null, null, []), e);
            return Task.CompletedTask;
        }
        public Task SignAsync(SigningDocument d, SigningSessionRecord s, string party, string canvas, StagedContractFile? artifact, DateTime now, CancellationToken ct)
        {
            Signs++;
            Session = s with { Summary = party == "company" ? s.Summary with { Status = "Succeeded", CompanySignedAt = now } : s.Summary with { CustomerSignedAt = now } };
            return Task.CompletedTask;
        }
        public Task CancelAsync(SigningDocument d, SigningSessionRecord s, Actor a, string r, DateTime n, CancellationToken ct) => Task.CompletedTask;
        public Task RetryAsync(SigningSessionRecord session, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<Guid>> DueMailAsync(DateTime now, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task DeliverAsync(Guid id, Func<string, string, CancellationToken, Task> send, DateTime now, CancellationToken ct) => Task.CompletedTask;
    }
}
