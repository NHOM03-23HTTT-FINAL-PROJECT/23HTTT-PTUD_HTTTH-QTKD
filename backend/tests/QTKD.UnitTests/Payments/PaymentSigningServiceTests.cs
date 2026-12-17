using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentSigningServiceTests
{
    [Fact]
    public async Task Only_assigned_director_sees_approved_preview_and_delivery_uses_current_public_url()
    {
        var repository = new SigningStore();
        var options = new SigningOptions { PublicBaseUrl = "https://old.example.test" };
        var service = new PaymentSigningService(repository, null!, options, TimeProvider.System, NullLogger<PaymentSigningService>.Instance, new TestPdfRenderer());
        var director = new Actor(repository.Signer.Id, "BoardChair", Guid.NewGuid(), repository.Signer.Name);
        var other = new Actor(Guid.NewGuid(), "BoardChair", director.DepartmentId, "Người khác");
        var id = repository.Statement.StatementId;
        var session = repository.Session.SigningSessionId;

        var denied = await Assert.ThrowsAsync<BusinessException>(() => service.CompanyPreview(other, id, session, default));
        Assert.Equal(403, denied.Status);
        var preview = await service.CompanyPreview(director, id, session, default);
        Assert.Equal(repository.Document.Total, preview.Document.Total);
        Assert.Equal(10m, Assert.Single(preview.LineTaxes));

        await service.CompanySign(director, id, session, default);
        var token = repository.Invitation!.Body;
        repository.Invitation.Body = $"Vui lòng mở liên kết:\n{PaymentPublicLinks.Invitation(options, session, token)}\n";
        options.PublicBaseUrl = "https://new.example.test/gateway";
        var expectedUrl = $"https://new.example.test/gateway/{PaymentPublicLinks.CustomerPath(session, token)}";
        (string Recipient, string Subject, string Plain, string Html)? email = null;
        await service.Deliver(session, (recipient, subject, plain, html, _) =>
        {
            email = (recipient, subject, plain, html);
            return Task.CompletedTask;
        }, default);

        Assert.NotNull(email);
        var sent = email.Value;
        Assert.Equal(repository.Session.CustomerSignerEmail, sent.Recipient);
        Assert.Contains(repository.Document.Code, sent.Subject);
        Assert.Contains(expectedUrl, sent.Plain.Split('\n'));
        Assert.Contains($"href=\"{expectedUrl}\"", sent.Html);
        Assert.DoesNotContain(expectedUrl + "</p>", sent.Html);
        Assert.Contains(repository.Document.Contract, sent.Html);
        Assert.Contains("Hạn mở liên kết", System.Net.WebUtility.HtmlDecode(sent.Html));
        Assert.Contains("Tổng tiền thanh toán", System.Net.WebUtility.HtmlDecode(sent.Html));
        Assert.DoesNotContain("old.example.test", sent.Html);

        Assert.Equal("Sent", repository.Invitation.State);
        Assert.Empty(repository.Invitation.Body);
        var customerPreview = await service.Review(session, token, default);
        Assert.Equal(preview.Document.Total, customerPreview.Document.Total);
        Assert.Equal(preview.Document.Version, customerPreview.Document.Version);
        Assert.Equal("BG-DEMO", customerPreview.PriceListCode);

        var sender = new Actor(repository.Session.SentBy, "Accountant", Guid.NewGuid(), "Kế toán");
        await service.RetryInvitation(sender, id, session, default);
        var newToken = repository.Invitation.Body;
        Assert.NotEqual(token, newToken);
        await service.Deliver(session, (_, _, plain, _, _) =>
        {
            Assert.Contains(PaymentPublicLinks.Invitation(options, session, newToken), plain.Split('\n'));
            return Task.CompletedTask;
        }, default);
        await Assert.ThrowsAsync<BusinessException>(() => service.Review(session, token, default));
        Assert.Equal(repository.Document.Code, (await service.Review(session, newToken, default)).Document.Code);
    }

    [Fact]
    public async Task Completing_an_existing_signing_session_saves_the_approved_snapshot_alongside_the_file()
    {
        var repository = new SigningStore();
        var options = new SigningOptions { PublicBaseUrl = "https://sign.example.test" };
        var service = new PaymentSigningService(repository, new SigningStorage(), options, TimeProvider.System, NullLogger<PaymentSigningService>.Instance, new TestPdfRenderer());
        var director = new Actor(repository.Signer.Id, "BoardChair", Guid.NewGuid(), repository.Signer.Name);
        var id = repository.Statement.StatementId;
        var session = repository.Session.SigningSessionId;
        var plainSnapshot = repository.Evidence.Snapshot;
        var fingerprint = repository.Evidence.RequestFingerprint;

        await service.CompanySign(director, id, session, default);
        var token = repository.Invitation!.Body;
        await service.Deliver(session, (_, _, _, _, _) => Task.CompletedTask, default);
        var completed = await service.Callback(session, new(token, "Signed", null), default);
        var replay = await service.Callback(session, new(token, "Signed", null), default);

        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.Equal(Assert.Single(repository.Attachments).AttachmentId, completed.SignedFileId);
        Assert.Equal(completed, replay);
        Assert.Equal(fingerprint, repository.Evidence.RequestFingerprint);

        using var original = JsonDocument.Parse(plainSnapshot);
        using var saved = JsonDocument.Parse(repository.Evidence.Snapshot);
        using var approved = JsonDocument.Parse(repository.ApprovedSnapshot);
        Assert.True(JsonElement.DeepEquals(approved.RootElement, saved.RootElement.GetProperty("statement")));
        foreach (var property in original.RootElement.EnumerateObject())
            Assert.True(JsonElement.DeepEquals(property.Value, saved.RootElement.GetProperty(property.Name)), property.Name);
    }

    [Theory]
    [InlineData(UserRole.BoardMember)]
    [InlineData(UserRole.BoardChair)]
    public async Task Only_the_final_board_signer_can_open_and_use_the_whiteboard(UserRole role)
    {
        var repository = new SigningStore();
        repository.WorkflowVersion = 3;
        repository.FinalRepresentative = new(repository.Signer, role);
        var options = new SigningOptions { PublicBaseUrl = "https://sign.example.test" };
        var service = new PaymentSigningService(repository, null!, options, TimeProvider.System, NullLogger<PaymentSigningService>.Instance, new TestPdfRenderer());
        var assigned = new Actor(repository.Signer.Id, role.ToString(), Guid.NewGuid(), repository.Signer.Name);
        var oppositeRole = role == UserRole.BoardMember ? UserRole.BoardChair : UserRole.BoardMember;
        var intermediate = new Actor(Guid.NewGuid(), oppositeRole.ToString(), assigned.DepartmentId, "Intermediate reviewer");
        var wrongRole = new Actor(assigned.Id, oppositeRole.ToString(), assigned.DepartmentId, assigned.Name);
        var id = repository.Statement.StatementId;
        var session = repository.Session.SigningSessionId;

        foreach (var forbidden in new[] { intermediate, wrongRole })
        {
            var error = await Assert.ThrowsAsync<BusinessException>(() => service.OpenCompanyWhiteboard(forbidden, id, session, default));
            Assert.Equal(403, error.Status);
        }

        var whiteboard = await service.OpenCompanyWhiteboard(assigned, id, session, default);
        var token = new Uri(whiteboard.Url).Segments[^1];
        Assert.Contains($"/payment-signing/company/{session:D}/", whiteboard.Url);
        var preview = await service.CompanyReviewWithLink(session, token, default);
        Assert.Equal(repository.Document.Code, preview.Document.Code);
        Assert.Equal(role, preview.CompanySignerRole);

        repository.FinalRepresentative = new(new(intermediate.Id, intermediate.Name, "other@example.test"), oppositeRole);
        var mismatch = await Assert.ThrowsAsync<BusinessException>(() => service.CompanyReviewWithLink(session, token, default));
        Assert.Equal(403, mismatch.Status);
        Assert.Null(repository.Session.CompanySignedAt);

        repository.FinalRepresentative = new(repository.Signer, role);
        var signed = await service.CompanySignWithLink(session, token, default);
        Assert.NotNull(signed.CompanySignedAt);
        Assert.Equal(repository.Signer.Id, repository.Invitation!.CreatedBy);
    }

    [Fact]
    public async Task New_company_signing_requires_canvas_while_legacy_sessions_remain_supported()
    {
        var repository = new SigningStore();
        var service = new PaymentSigningService(repository, null!, new SigningOptions { PublicBaseUrl = "https://sign.example.test" },
            TimeProvider.System, NullLogger<PaymentSigningService>.Instance, new TestPdfRenderer());
        var director = new Actor(repository.Signer.Id, "BoardChair", Guid.NewGuid(), repository.Signer.Name);
        repository.Evidence.Snapshot = repository.Evidence.Snapshot[..^1] + ",\"customerSignerTitle\":null}";
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CompanySign(director,
            repository.Statement.StatementId, repository.Session.SigningSessionId, default));
        Assert.Equal("INVALID_SIGNATURE_CANVAS", error.Code);
        Assert.Null(repository.Session.CompanySignedAt);
        Assert.Null(repository.Invitation);
        var link = await service.OpenCompanyWhiteboard(director, repository.Statement.StatementId, repository.Session.SigningSessionId, default);
        var canvas = "data:image/png;base64,iVBORw0KGgoAAAAAAAAAAAAAAAAAAAAA";
        await service.CompanySignWithLink(repository.Session.SigningSessionId, new Uri(link.Url).Segments[^1], default, canvas);
        Assert.Equal(canvas, repository.Evidence.CompanyCanvas);
        Assert.NotNull(repository.Session.CompanySignedAt);
    }

    [Fact]
    public async Task Customer_canvas_is_saved_with_both_images_and_replay_keeps_the_original_file()
    {
        var repository = new SigningStore();
        var storage = new SigningStorage();
        var service = new PaymentSigningService(repository, storage, new SigningOptions { PublicBaseUrl = "https://sign.example.test" },
            TimeProvider.System, NullLogger<PaymentSigningService>.Instance, new TestPdfRenderer());
        var director = new Actor(repository.Signer.Id, "BoardChair", Guid.NewGuid(), repository.Signer.Name);
        var session = repository.Session.SigningSessionId;
        var company = "data:image/png;base64,iVBORw0KGgoAAAAAAAAAAAAAAAAAAAAA";
        var customer = "data:image/png;base64,iVBORw0KGgoAAAAAAAAAAAAAAAAAAAAB";
        await service.CompanySign(director, repository.Statement.StatementId, session, default);
        repository.Evidence.CompanyCanvas = company;
        var token = repository.Invitation!.Body;
        await service.Deliver(session, (_, _, _, _, _) => Task.CompletedTask, default);
        var original = repository.Evidence.Snapshot;
        repository.Evidence.Snapshot = original[..^1] + ",\"customerSignerTitle\":\"Giám đốc khách hàng\"}";

        var missing = await Assert.ThrowsAsync<BusinessException>(() => service.Callback(session, new(token, "Signed", null), default));
        Assert.Equal("INVALID_SIGNATURE_CANVAS", missing.Code);
        storage.Fail = true;
        await Assert.ThrowsAsync<IOException>(() => service.Callback(session, new(token, "Signed", null, customer), default));
        Assert.Equal(PaymentStatus.Signing, repository.Statement.Status);
        Assert.Null(repository.Evidence.CustomerCanvas);
        Assert.Null(repository.Session.SignedFileId);
        Assert.Empty(repository.Attachments);
        storage.Fail = false;
        var completed = await service.Callback(session, new(token, "Signed", null, customer), default);
        var replay = await service.Callback(session, new(token, "Signed", null, company), default);
        Assert.Equal(completed, replay);
        Assert.Single(repository.Attachments);
        Assert.Equal(customer, repository.Evidence.CustomerCanvas);
        Assert.Contains($"src=\"{company}\"", storage.Html);
        Assert.Contains($"src=\"{customer}\"", storage.Html);
        Assert.Contains("Giám đốc khách hàng", System.Net.WebUtility.HtmlDecode(storage.Html));
        Assert.Equal("BTT-DEMO-da-ky.pdf", repository.Attachments[0].FileName);
        Assert.Equal("application/pdf", repository.Attachments[0].ContentType);
    }

    private sealed class TestPdfRenderer : IPaymentPdfRenderer
    {
        public byte[] Render(string html) => Encoding.UTF8.GetBytes("%PDF-test\n" + html);
    }

    private sealed class SigningStorage : IContractFileStorage
    {
        public bool Fail { get; set; }
        public string Html { get; private set; } = "";
        public async Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            if (Fail) throw new IOException("Storage unavailable");
            using var reader = new StreamReader(content, leaveOpen: true);
            Html = await reader.ReadToEndAsync(ct);
            return new StagedContractFile { Name = filename, Size = length, StorageKey = "test-signed-file" };
        }

        public void Discard(StagedContractFile file) => throw new NotSupportedException();
        public Stream Open(FileMetadata file) => throw new NotSupportedException();
    }

    private sealed class SigningStore : IPaymentWorkflowRepository
    {
        public PaymentSigner Signer { get; } = new(Guid.NewGuid(), "Giám đốc Demo", "director@example.test");
        public PaymentStatement Statement { get; } = new() { StatementId = Guid.NewGuid(), Code = "BTT-DEMO", Status = PaymentStatus.Signing };
        public PaymentSigningDocument Document { get; }
        public string ApprovedSnapshot { get; }
        public SigningSession Session { get; }
        public SigningEvidence Evidence { get; }
        public MailOutbox? Invitation { get; private set; }
        public List<Attachment> Attachments { get; } = [];
        public int WorkflowVersion { get; set; } = 1;
        public PaymentCompanyRepresentative? FinalRepresentative { get; set; }

        public SigningStore()
        {
            var line = new PaymentLine(Guid.NewGuid(), "Lưu kho", null, "ngày", 2, 50, 100, 10);
            Document = new(Guid.NewGuid(), 1, Statement.StatementId, Statement.Code, "HD-DEMO", "2026-12", "Khách hàng",
                "0000000000", "Địa chỉ Demo", "Người ký Demo", Guid.NewGuid(), 2, Guid.NewGuid(), 3, 100, 10, 110, [line]);
            ApprovedSnapshot = JsonSerializer.Serialize(new
            {
                statementId = Statement.StatementId, contractId = Guid.NewGuid(), billingPeriod = Document.Period,
                priceListId = Document.PriceListId, volumePeriodId = Document.VolumePeriodId,
                customerNameSnapshot = Document.Customer, taxCodeSnapshot = Document.TaxCode, addressSnapshot = Document.Address,
                representativeSnapshot = Document.Representative, subtotal = Document.Subtotal, taxAmount = Document.Tax, totalAmount = Document.Total,
                lines = new[] { new { lineId = line.Id, volumeLineId = Guid.NewGuid(), priceListLineId = Guid.NewGuid(),
                    quantity = line.Quantity, unitPrice = line.UnitPrice, amount = line.Amount, isMandatory = true } }
            });
            Session = new() { SigningSessionId = Guid.NewGuid(), CompanySignerId = Signer.Id, StatementId = Statement.StatementId,
                Status = SigningStatus.Signing, CustomerSignerName = "Người ký Demo", CustomerSignerEmail = "customer@example.test" };
            var snapshot = JsonSerializer.Serialize(Document);
            Evidence = new() { SigningSessionId = Session.SigningSessionId, Snapshot = snapshot, CompanySignerName = Signer.Name,
                ExpiresAt = DateTime.UtcNow.AddHours(1), RequestFingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot))) };
        }

        public Task<T> WithLock<T>(Guid statement, Func<PaymentStatement, Task<T>> work, CancellationToken ct) => work(Statement);
        public Task<PaymentSigner?> Director(CancellationToken ct) => Task.FromResult<PaymentSigner?>(Signer);
        public Task<PaymentSigningSource> SigningSource(Guid statement, CancellationToken ct) =>
            Task.FromResult(new PaymentSigningSource(Document, Session.CustomerSignerEmail, true, false, ApprovedSnapshot, "BG-DEMO")
            {
                WorkflowVersion = WorkflowVersion,
                FinalRepresentative = FinalRepresentative
            });
        public Task<PaymentSigningRun?> SigningRun(Guid statement, Guid? session, CancellationToken ct) =>
            Task.FromResult<PaymentSigningRun?>(new(Session, Evidence, Invitation));
        public Task<Guid?> StatementForSession(Guid session, CancellationToken ct) => Task.FromResult<Guid?>(Statement.StatementId);
        public void Add(MailOutbox mail) => Invitation = mail;
        public void Audit(Guid statement, Guid? actor, string action, DateTime at, string? before, string? after, string? note = null, object? details = null) { }

        public Task<PaymentLookupPage<PaymentHeader>> List(Actor actor, PaymentFilter filter, CancellationToken ct) => throw new NotSupportedException();
        public Task<PaymentLookupDetail> Detail(Actor actor, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PaymentRoundDetail> Round(Actor actor, Guid id, Guid round, CancellationToken ct) => throw new NotSupportedException();
        public Task<FileMetadata> File(Actor actor, Guid id, Guid file, CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> ManagedApprovalDepartment(Guid actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PaymentHeader>> AssignmentQueue(string department, CancellationToken ct) => throw new NotSupportedException();
        public Task<ApprovalRound?> RunningRound(Guid statement, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ApprovalStep>> Steps(Guid round, CancellationToken ct) => throw new NotSupportedException();
        public Task<PaymentHeader> Header(Guid statement, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PaymentStep>> DescribeSteps(Guid round, bool includeComments, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Assignee>> Candidates(string department, Guid creator, Guid submitter, Guid? candidate, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasPermission(Guid user, string permission, CancellationToken ct) => Task.FromResult(permission == "payments.view");
        public Task<IReadOnlyList<Guid>> DueInvitations(DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ExpiredSessions(DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public void Add(SigningSession session, SigningEvidence evidence) => throw new NotSupportedException();
        public void Add(Attachment file) => Attachments.Add(file);
        public void Notify(Guid statement, Guid recipient, string eventKey, string message, DateTime at) { }
    }
}
