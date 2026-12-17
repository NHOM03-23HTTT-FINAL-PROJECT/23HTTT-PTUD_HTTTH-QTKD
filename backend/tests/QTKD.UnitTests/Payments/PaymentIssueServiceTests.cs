using System.Text;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;
using Xunit;

namespace QTKD.UnitTests.Payments;

/// <summary>SYS-PAY-09 (Phát hành bảng thanh toán) unit tests covering signature/evidence verification, snapshot matching, immutable file pinning, post-commit SMTP delivery and adjustment links.</summary>
public sealed class PaymentIssueServiceTests
{
    private const string Code = "BTT-2026-001";
    private readonly Actor creator = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Bùi Thu Hà");
    private readonly Actor otherAccountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Trần Minh Khoa");
    private readonly Actor accountingManager = new(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Đỗ Lan Hương");
    private readonly Actor boardReviewer = new(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "Lê Quốc Tuấn");
    private readonly Actor boardManager = new(Guid.NewGuid(), "BoardChair", Guid.NewGuid(), "Nguyễn Hoàng Long");
    private readonly PaymentApprovalServiceTests.FakeApprovalRepository repository;
    private readonly FakeFileStorage storage = new();
    private readonly FakeMailSender mail = new();
    private readonly Guid sessionId = Guid.NewGuid();
    private readonly FileMetadata signedFile;

    public PaymentIssueServiceTests()
    {
        repository = new PaymentApprovalServiceTests.FakeApprovalRepository(creator, otherAccountant, accountingManager, boardReviewer, boardManager);
        repository.Statement.Status = PaymentStatus.Signed;

        var validSnapshot = BuildValidSnapshotJson(repository.Statement, repository.StatementLines);

        var roundId = Guid.NewGuid();
        repository.Rounds.Add(new ApprovalRound
        {
            RoundId = roundId,
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RecordVersion = 1,
            RoundNo = 1,
            SubmittedBy = creator.Id,
            SubmittedAt = new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc),
            EndedAt = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc),
            Result = ApprovalResult.Completed,
            RecordSnapshot = validSnapshot,
        });

        signedFile = new FileMetadata(Guid.NewGuid(), "BTT-2026-001-signed.pdf", 29, "application/pdf", "payments/signed-001.pdf");
        storage.Files[signedFile.StorageKey] = Encoding.UTF8.GetBytes("%PDF-1.7-SIGNED-BTT-2026-001");
        repository.Attachments[signedFile.Id] = signedFile;

        repository.LatestSigning = new PaymentSigningRecord(
            new SigningSession
            {
                SigningSessionId = sessionId,
                RecordType = DocumentRecordType.PaymentStatement,
                StatementId = repository.Statement.StatementId,
                ProviderSessionId = "PROV-001",
                Status = SigningStatus.Succeeded,
                CompanySignerId = boardManager.Id,
                CompanySignedAt = new DateTime(2026, 12, 8, 11, 0, 0, DateTimeKind.Utc),
                CustomerSignerName = "Nguyễn Văn Hải",
                CustomerSignerEmail = "hai.nguyen@saobien.example.vn",
                CustomerSignedAt = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc),
                SignedFileId = signedFile.Id,
                SentBy = creator.Id,
                SentAt = new DateTime(2026, 12, 8, 10, 30, 0, DateTimeKind.Utc),
                ResultAt = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc),
            },
            boardManager.Name,
            "long.nguyen@abc.example.vn",
            new SigningEvidence
            {
                SigningSessionId = sessionId,
                DocumentVersion = 1,
                Snapshot = validSnapshot,
                CompanySignerName = boardManager.Name,
                CompanySignerEmail = "long.nguyen@abc.example.vn",
            },
            signedFile);
    }

    private static string BuildValidSnapshotJson(PaymentStatement s, IReadOnlyList<PaymentStatementLine> lines, decimal? overrideTotal = null) =>
        JsonSerializer.Serialize(new
        {
            statementId = s.StatementId,
            contractId = s.ContractId,
            billingPeriod = s.BillingPeriod,
            priceListId = s.PriceListId,
            volumePeriodId = s.VolumePeriodId,
            customerNameSnapshot = s.CustomerNameSnapshot,
            taxCodeSnapshot = s.TaxCodeSnapshot,
            addressSnapshot = s.AddressSnapshot,
            representativeSnapshot = s.RepresentativeSnapshot,
            subtotal = s.Subtotal,
            taxAmount = s.TaxAmount,
            totalAmount = overrideTotal ?? s.TotalAmount,
            lines = lines.Select(l => new
            {
                lineId = l.LineId,
                volumeLineId = l.VolumeLineId,
                priceListLineId = l.PriceListLineId,
                quantity = l.Quantity,
                unitPrice = l.UnitPrice,
                amount = l.Amount,
                isMandatory = l.IsMandatory,
            }).ToList(),
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Legacy_signed_evidence_can_issue_only_if_it_matches_the_approved_amounts(bool changeAmount)
    {
        var record = (await repository.FindAsync(Code, false, CancellationToken.None))!;
        var s = record.Statement;
        var document = new PaymentSigningDocument(repository.Rounds.Single().RoundId, s.Version, s.StatementId, s.Code,
            record.ContractCode, s.BillingPeriod, s.CustomerNameSnapshot, s.TaxCodeSnapshot, s.AddressSnapshot,
            s.RepresentativeSnapshot, s.PriceListId, record.PriceListVersionNo, s.VolumePeriodId, s.VolumeRevision,
            s.Subtotal, s.TaxAmount, s.TotalAmount + (changeAmount ? 1 : 0),
            record.Lines.Select(line => new PaymentLine(line.Line.LineId, line.ServiceName, line.AreaCode, line.Unit,
                line.Line.Quantity, line.Line.UnitPrice, line.Line.Amount, line.TaxRate)).ToArray());
        var evidence = repository.LatestSigning!.Evidence!;
        evidence.Snapshot = JsonSerializer.Serialize(document);
        evidence.RequestFingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(evidence.Snapshot)));

        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.Equal(!changeAmount, preview.CanIssue);
        Assert.Equal(!changeAmount, preview.MatchesApprovedVersion);
        Assert.Equal(signedFile.Id, preview.SignedFileId);
    }

    private string CurrentFileSha => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(storage.Files[signedFile.StorageKey]));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Legacy_html_download_exports_pdf_without_replacing_original_file_or_issued_hash(bool issued)
    {
        var html = Encoding.UTF8.GetBytes("<!doctype html><html><body><h1>Bảng thanh toán cũ</h1></body></html>");
        storage.Files[signedFile.StorageKey] = html;
        if (issued)
        {
            repository.Statement.Status = PaymentStatus.Issued;
            repository.Statement.IssuedFileId = signedFile.Id;
            repository.Statement.IssuedFileSha256 = CurrentFileSha;
        }
        var hash = repository.Statement.IssuedFileSha256;
        var renderer = new LegacyPdfRenderer();
        var clock = new FixedClock();
        var service = new PaymentIssueService(repository, new PaymentService(repository, clock), clock, storage, mail, renderer);
        var (file, content) = await service.DownloadSignedOrIssuedFile(Code, default, signedFile.Id);
        await using (content)
        {
            using var output = new MemoryStream();
            await content.CopyToAsync(output);
            Assert.True(output.ToArray().AsSpan().StartsWith("%PDF-"u8));
            Assert.Equal(file.Size, output.Length);
        }
        Assert.Equal(Encoding.UTF8.GetString(html), renderer.Html);
        Assert.EndsWith(".pdf", file.Name);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal(html, storage.Files[signedFile.StorageKey]);
        Assert.Equal(hash, repository.Statement.IssuedFileSha256);
        Assert.Equal(signedFile.Id, file.Id);
    }

    private sealed class LegacyPdfRenderer : IPaymentPdfRenderer
    {
        public string? Html { get; private set; }
        public byte[] Render(string html)
        {
            Html = html;
            return Encoding.UTF8.GetBytes("%PDF-test legacy export");
        }
    }

    private PaymentIssueService Service()
    {
        var clock = new FixedClock();
        return new PaymentIssueService(repository, new PaymentService(repository, clock), clock, storage, mail);
    }

    [Fact]
    public async Task Issue_valid_signed_statement_locks_statement_pins_file_sends_customer_email_and_supports_download()
    {
        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.True(preview.CanIssue);
        Assert.True(preview.HasValidEvidence);
        Assert.True(preview.MatchesApprovedVersion);
        Assert.NotNull(preview.SignedFileSha256);
        Assert.Equal(2, preview.Signatures.Count);
        Assert.All(preview.Signatures, s => Assert.True(s.Valid));

        var outcome = await Service().Issue(
            creator,
            Code,
            new PaymentIssueRequest(1, sessionId, signedFile.Id, preview.SignedFileSha256),
            "idem-issue-1",
            CancellationToken.None);

        Assert.Equal("Issued", outcome.Statement.Status);
        Assert.True(repository.Statement.IsLocked);
        Assert.Equal(creator.Id, repository.Statement.IssuedBy);
        Assert.Equal(signedFile.Id, repository.Statement.IssuedFileId);
        Assert.Equal(preview.SignedFileSha256, repository.Statement.IssuedFileSha256);
        Assert.NotNull(repository.Statement.IssuedAt);
        Assert.Equal("Sent", outcome.Delivery!.State);
        Assert.Equal("hai.nguyen@saobien.example.vn", Assert.Single(mail.Sent).Recipient);
        Assert.Null(Assert.Single(repository.Outboxes).SigningSessionId);

        var (file, stream) = await Service().DownloadSignedOrIssuedFile(Code, CancellationToken.None);
        using (stream)
        {
            Assert.Equal("BTT-2026-001-signed.pdf", file.Name);
            Assert.True(stream.Length > 0);
        }
    }

    [Fact]
    public async Task Issue_blocks_missing_SigningEvidence_E5_BTT_2026_007_and_creates_no_outbox()
    {
        // BTT-2026-007: Session succeeded and file is readable, but SigningEvidence is missing!
        repository.LatestSigning = repository.LatestSigning! with { Evidence = null };

        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(preview.CanIssue);
        Assert.False(preview.HasValidEvidence);
        Assert.False(preview.MatchesApprovedVersion);
        Assert.Contains(preview.Blockers, b => b.Code == "SIGNING_EVIDENCE_MISSING");

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-007", CancellationToken.None));

        Assert.Equal("SIGNING_EVIDENCE_MISSING", ex.Code);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.False(repository.Statement.IsLocked);
        Assert.Empty(repository.Outboxes);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Issue_blocks_mismatched_snapshot_even_when_DocumentVersion_matches_E5_BTT_2026_008()
    {
        // BTT-2026-008: Evidence has same DocumentVersion == 1, but Snapshot figures differ from ApprovedRound.RecordSnapshot!
        repository.LatestSigning!.Evidence!.Snapshot = BuildValidSnapshotJson(
            repository.Statement,
            repository.StatementLines,
            overrideTotal: repository.Statement.TotalAmount + 500_000m);

        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(preview.CanIssue);
        Assert.True(preview.HasValidEvidence);
        Assert.False(preview.MatchesApprovedVersion);
        Assert.Contains(preview.Blockers, b => b.Code == "SIGNED_VERSION_MISMATCH");

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-008", CancellationToken.None));

        Assert.Equal("SIGNED_VERSION_MISMATCH", ex.Code);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.Empty(repository.Outboxes);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Issue_blocks_when_signed_file_changes_after_preview_BTT_2026_009()
    {
        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.True(preview.CanIssue);

        // BTT-2026-009: Session stays the same, but signed file is swapped to replacementFile after preview
        var replacementFile = new FileMetadata(Guid.NewGuid(), "BTT-2026-001-replaced.pdf", 32, "application/pdf", "payments/replaced-001.pdf");
        storage.Files[replacementFile.StorageKey] = Encoding.UTF8.GetBytes("%PDF-1.7-REPLACED-AFTER-PREVIEW");
        repository.Attachments[replacementFile.Id] = replacementFile;
        repository.LatestSigning!.Session.SignedFileId = replacementFile.Id;
        repository.LatestSigning = repository.LatestSigning with { SignedFile = replacementFile };

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(
                creator,
                Code,
                new PaymentIssueRequest(1, sessionId, preview.SignedFileId!.Value, preview.SignedFileSha256),
                "idem-009",
                CancellationToken.None));

        Assert.Equal("SIGNED_FILE_CHANGED", ex.Code);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.Empty(repository.Outboxes);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Download_and_RetryDelivery_always_use_pinned_issued_file_even_if_session_file_changes_BTT_2026_003()
    {
        mail.FailNext = true;
        var originalBytes = storage.Files[signedFile.StorageKey];
        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);

        var issued = await Service().Issue(
            creator,
            Code,
            new PaymentIssueRequest(1, sessionId, signedFile.Id, preview.SignedFileSha256),
            "idem-003",
            CancellationToken.None);
        Assert.Equal("Issued", issued.Statement.Status);
        Assert.Equal("Failed", issued.Delivery!.State);

        // BTT-2026-003: After issuance, mutate LatestSigning to point to a different replacement file
        var replacementFile = new FileMetadata(Guid.NewGuid(), "BTT-2026-001-mutated.pdf", 31, "application/pdf", "payments/mutated-001.pdf");
        storage.Files[replacementFile.StorageKey] = Encoding.UTF8.GetBytes("%PDF-1.7-MUTATED-SESSION-FILE!!");
        repository.Attachments[replacementFile.Id] = replacementFile;
        repository.LatestSigning!.Session.SignedFileId = replacementFile.Id;
        repository.LatestSigning = repository.LatestSigning with { SignedFile = replacementFile };

        // 1. Download MUST return the original pinned file, NOT replacementFile
        var (downloadedMeta, downloadedStream) = await Service().DownloadSignedOrIssuedFile(Code, CancellationToken.None);
        using (downloadedStream)
        using (var ms = new MemoryStream())
        {
            downloadedStream.CopyTo(ms);
            Assert.Equal(signedFile.Id, downloadedMeta.Id);
            Assert.Equal("BTT-2026-001-signed.pdf", downloadedMeta.Name);
            Assert.Equal(originalBytes, ms.ToArray());
        }

        // 2. RetryDelivery MUST also attach the original pinned file bytes, NOT replacementFile
        var retried = await Service().RetryDelivery(creator, Code, "idem-003-retry", CancellationToken.None);
        Assert.Equal("Sent", retried.State);
        var sentMail = Assert.Single(mail.Sent);
        Assert.Equal("BTT-2026-001-signed.pdf", sentMail.AttachmentName);
        Assert.Equal(originalBytes, sentMail.AttachmentBytes);

        // 3. If disk content of the pinned file itself is tampered (hash mismatch), download must refuse instead of serving tampered bytes
        storage.Files[signedFile.StorageKey] = Encoding.UTF8.GetBytes("%PDF-1.7-DISK-TAMPERED-BYTES");
        var tamperEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DownloadSignedOrIssuedFile(Code, CancellationToken.None));
        Assert.Equal("SIGNED_FILE_UNAVAILABLE", tamperEx.Code);
    }

    [Fact]
    public async Task Database_failure_during_issuance_rolls_back_without_sending_SMTP_email_E6_BTT_2026_012()
    {
        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);

        // BTT-2026-012: Simulate PostgreSQL rejecting audit_log / SaveChanges inside the issuance transaction
        repository.FailNextSave = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service().Issue(
                creator,
                Code,
                new PaymentIssueRequest(1, sessionId, signedFile.Id, preview.SignedFileSha256),
                "idem-012",
                CancellationToken.None));

        // Transaction rolled back: statement stays Signed, 0 outboxes, and 0 SMTP emails sent!
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.False(repository.Statement.IsLocked);
        Assert.Empty(repository.Outboxes);
        Assert.Empty(mail.Sent);

        // Retry after DB error clears -> succeeds and sends exactly ONE email total
        var outcome = await Service().Issue(
            creator,
            Code,
            new PaymentIssueRequest(1, sessionId, signedFile.Id, preview.SignedFileSha256),
            "idem-012",
            CancellationToken.None);

        Assert.Equal("Issued", outcome.Statement.Status);
        Assert.True(repository.Statement.IsLocked);
        Assert.Single(repository.Outboxes);
        Assert.Single(mail.Sent);
    }

    [Fact]
    public async Task Issue_blocks_non_creator_E2_1_already_issued_E2_2_and_pending_change_request_E2_3()
    {
        // E2.1: Non-creator accountant forbidden
        var e21 = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(otherAccountant, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-e21", CancellationToken.None));
        Assert.Equal("NOT_RESPONSIBLE_ACCOUNTANT", e21.Code);
        Assert.Equal(403, e21.Status);

        // E2.3: Pending change request pauses issuance
        repository.PendingChangeRequest = new ChangeRequest
        {
            RequestId = Guid.NewGuid(),
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RequestType = ChangeRequestType.Revision,
            Reason = "Phát hiện sai thông tin MST",
            RequestedBy = creator.Id,
            Status = ChangeRequestStatus.Pending,
        };
        var previewPaused = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(previewPaused.CanIssue);
        Assert.Contains(previewPaused.Blockers, b => b.Code == "CHANGE_REQUEST_PENDING");

        var e23 = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-e23", CancellationToken.None));
        Assert.Equal("CHANGE_REQUEST_PENDING", e23.Code);
        repository.PendingChangeRequest = null;

        // E2.2 / E6.1: Already Issued blocks duplicate issuance with a different key
        await Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-first", CancellationToken.None);
        var e22 = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-second", CancellationToken.None));
        Assert.Equal("PAYMENT_ALREADY_ISSUED", e22.Code);
    }

    [Fact]
    public async Task Issue_blocks_unreadable_file_E3_and_invalid_signature_E5_while_keeping_Signed()
    {
        // E3: Unreadable signed file
        storage.ThrowOnOpen = true;
        var e3Preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(e3Preview.CanIssue);
        Assert.True(e3Preview.FileLoadError);
        Assert.Contains(e3Preview.Blockers, b => b.Code == "SIGNED_FILE_UNAVAILABLE");

        var e3Ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-e3", CancellationToken.None));
        Assert.Equal("SIGNED_FILE_UNAVAILABLE", e3Ex.Code);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        storage.ThrowOnOpen = false;

        // E5: Missing customer signature
        repository.LatestSigning!.Session.CustomerSignedAt = null;
        var sigPreview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(sigPreview.CanIssue);
        Assert.Contains(sigPreview.Blockers, b => b.Code == "SIGNATURE_INVALID");

        var sigEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-e5-sig", CancellationToken.None));
        Assert.Equal("SIGNATURE_INVALID", sigEx.Code);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
    }

    [Fact]
    public async Task Email_delivery_failure_keeps_Issued_and_locked_E7_APR07_and_RetryDelivery_succeeds()
    {
        mail.FailNext = true;

        var issued = await Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-e7", CancellationToken.None);

        Assert.Equal("Issued", issued.Statement.Status);
        Assert.True(repository.Statement.IsLocked);
        Assert.Equal("Failed", issued.Delivery!.State);
        Assert.Equal(1, issued.Delivery.Attempts);

        var retried = await Service().RetryDelivery(creator, Code, "idem-e7-retry", CancellationToken.None);
        Assert.Equal("Sent", retried.State);
        Assert.Equal(2, retried.Attempts);
        Assert.Single(mail.Sent);
    }

    [Fact]
    public async Task Issuing_adjustment_statement_records_PAYMENT_ADJUSTED_BY_audit_without_mutating_original_A6()
    {
        var origId = Guid.NewGuid();
        repository.Statement.OriginalStatementId = origId;
        repository.OriginalStatement = new PaymentStatementRef(origId, "BTT-2026-000", "Issued", new DateTime(2026, 11, 20, 9, 0, 0, DateTimeKind.Utc));

        var outcome = await Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-a6", CancellationToken.None);

        Assert.Equal("Issued", outcome.Statement.Status);
        Assert.Equal("BTT-2026-000", outcome.Statement.OriginalStatement!.Code);
        Assert.Contains(repository.History, h => h.Action == "PAYMENT_ISSUED" && h.After == PaymentStatus.Issued);
        Assert.Contains(repository.History, h => h.Action == "PAYMENT_ADJUSTED_BY" && h.Before == PaymentStatus.Issued && h.After == PaymentStatus.Issued);
        Assert.Contains("BTT-2026-000", Assert.Single(mail.Sent).Subject);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 9, 9, 30, 0, TimeSpan.Zero);
    }

    private sealed class FakeFileStorage : IContractFileStorage
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public bool ThrowOnOpen { get; set; }

        public Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct) =>
            throw new NotSupportedException();

        public void Discard(StagedContractFile file) { }

        public Stream Open(FileMetadata file)
        {
            if (ThrowOnOpen || !Files.TryGetValue(file.StorageKey, out var bytes))
                throw new BusinessException("FILE_OPEN_ERROR", 500);
            return new MemoryStream(bytes, writable: false);
        }
    }

    private sealed class FakeMailSender : IPriceMailSender
    {
        public bool FailNext { get; set; }
        public readonly List<(string Recipient, string Subject, string AttachmentName, byte[] AttachmentBytes)> Sent = [];

        public Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("SMTP connection refused");
            }
            Sent.Add((recipient, subject, attachmentName, attachment.ToArray()));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Issue_requires_valid_sha256_and_rejects_missing_or_malformed_hash_with_422()
    {
        foreach (var badSha in new string?[] { null, "", "   ", "abc123", new string('Z', 64) })
        {
            var ex = await Assert.ThrowsAsync<BusinessException>(() =>
                Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, badSha), $"idem-bad-sha-{badSha?.Length ?? -1}", CancellationToken.None));
            Assert.Equal("VALIDATION", ex.Code);
            Assert.Equal(422, ex.Status);
        }
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);
        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Issue_normalizes_sha256_for_idempotency_replay_and_rejects_conflicting_payload()
    {
        var lowerSha = CurrentFileSha.ToLowerInvariant();
        var upperPaddedSha = $"  {CurrentFileSha.ToUpperInvariant()}  ";

        var first = await Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, lowerSha), "idem-norm-1", CancellationToken.None);
        var replay = await Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, upperPaddedSha), "idem-norm-1", CancellationToken.None);

        Assert.False(first.Replayed);
        Assert.True(replay.Replayed);
        Assert.Single(mail.Sent);

        var differentSha = new string('0', 64);
        var conflict = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, differentSha), "idem-norm-1", CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.Code);
        Assert.Equal(409, conflict.Status);
    }

    [Fact]
    public async Task Historical_issued_statement_without_pinned_evidence_returns_409_on_download_or_retry_but_preview_loads()
    {
        repository.Statement.Status = PaymentStatus.Issued;
        repository.Statement.IsLocked = true;
        repository.Statement.IssuedAt = new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc);
        repository.Statement.IssuedFileId = null;
        repository.Statement.IssuedFileSha256 = null;

        // Preview / Get still loads 200 with ISSUED_FILE_EVIDENCE_MISSING blocker (no fallback to LatestSigning.SignedFile).
        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.False(preview.CanIssue);
        Assert.Contains(preview.Blockers, b => b.Code == "ISSUED_FILE_EVIDENCE_MISSING");

        var dlEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DownloadSignedOrIssuedFile(Code, CancellationToken.None));
        Assert.Equal("ISSUED_FILE_EVIDENCE_MISSING", dlEx.Code);
        Assert.Equal(409, dlEx.Status);
    }

    [Fact]
    public async Task Issued_statement_with_null_pinned_columns_does_not_fallback_to_outbox()
    {
        repository.Statement.Status = PaymentStatus.Issued;
        repository.Statement.IsLocked = true;
        repository.Statement.IssuedAt = new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc);
        repository.Statement.IssuedFileId = null;
        repository.Statement.IssuedFileSha256 = null;
        repository.AddIssueOutbox(new MailOutbox
        {
            Id = Guid.NewGuid(),
            RecordType = DocumentRecordType.PaymentStatement,
            PaymentStatementId = repository.Statement.StatementId,
            Purpose = "PaymentIssued",
            Channel = "Email",
            Party = "customer",
            Recipient = "hai.nguyen@saobien.example.vn",
            SourceId = signedFile.Id,
            Payload = JsonSerializer.Serialize(new { signedFileSha256 = CurrentFileSha }),
            State = "Failed",
            Attempts = 1,
            CreatedBy = creator.Id,
            CreatedAt = new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc),
        });

        var preview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.Contains(preview.Blockers, b => b.Code == "ISSUED_FILE_EVIDENCE_MISSING");

        var dlEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DownloadSignedOrIssuedFile(Code, CancellationToken.None));
        Assert.Equal("ISSUED_FILE_EVIDENCE_MISSING", dlEx.Code);

        var retryEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().RetryDelivery(creator, Code, "idem-no-fallback", CancellationToken.None));
        Assert.Equal("ISSUED_FILE_EVIDENCE_MISSING", retryEx.Code);
    }

    [Fact]
    public async Task Issued_statement_without_signing_session_reports_missing_evidence_or_returns_pinned_file()
    {
        repository.Statement.Status = PaymentStatus.Issued;
        repository.Statement.IsLocked = true;
        repository.Statement.IssuedAt = new DateTime(2026, 11, 2, 2, 0, 0, DateTimeKind.Utc);
        repository.LatestSigning = null;

        // 1. Missing pinned evidence -> ISSUED_FILE_EVIDENCE_MISSING
        repository.Statement.IssuedFileId = null;
        repository.Statement.IssuedFileSha256 = null;
        var missingPreview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.Contains(missingPreview.Blockers, b => b.Code == "ISSUED_FILE_EVIDENCE_MISSING");

        // 2. Has pinned evidence -> returns file metadata & hash without SIGNING_SESSION_MISSING
        repository.Statement.IssuedFileId = signedFile.Id;
        repository.Statement.IssuedFileSha256 = CurrentFileSha;
        var validPreview = await Service().IssuePreview(creator, Code, CancellationToken.None);
        Assert.DoesNotContain(validPreview.Blockers, b => b.Code == "ISSUED_FILE_EVIDENCE_MISSING");
        Assert.DoesNotContain(validPreview.Blockers, b => b.Code == "SIGNING_SESSION_MISSING");
        Assert.Equal(signedFile.Id, validPreview.SignedFileId);
        Assert.Equal(signedFile.Name, validPreview.SignedFileName);
        Assert.Equal(CurrentFileSha, validPreview.SignedFileSha256);
    }

    private PaymentIssueService CreateChiefOwnedService(Actor chief, out PaymentApprovalServiceTests.FakeApprovalRepository chiefRepo)
    {
        chiefRepo = new PaymentApprovalServiceTests.FakeApprovalRepository(
            chief, otherAccountant, chief, boardReviewer, boardManager, createdByRole: UserRole.AccountingManager);
        chiefRepo.Statement.Status = PaymentStatus.Signed;

        var validSnapshot = BuildValidSnapshotJson(chiefRepo.Statement, chiefRepo.StatementLines);
        chiefRepo.Rounds.Add(new ApprovalRound
        {
            RoundId = Guid.NewGuid(),
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = chiefRepo.Statement.StatementId,
            RecordVersion = 1,
            RoundNo = 1,
            SubmittedBy = chief.Id,
            SubmittedAt = new DateTime(2026, 12, 8, 8, 0, 0, DateTimeKind.Utc),
            EndedAt = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc),
            Result = ApprovalResult.Completed,
            RecordSnapshot = validSnapshot,
        });
        chiefRepo.Attachments[signedFile.Id] = signedFile;
        chiefRepo.LatestSigning = new PaymentSigningRecord(
            new SigningSession
            {
                SigningSessionId = sessionId,
                RecordType = DocumentRecordType.PaymentStatement,
                StatementId = chiefRepo.Statement.StatementId,
                ProviderSessionId = "PROV-CHIEF-001",
                Status = SigningStatus.Succeeded,
                CompanySignerId = boardReviewer.Id,
                CompanySignedAt = new DateTime(2026, 12, 8, 11, 0, 0, DateTimeKind.Utc),
                CustomerSignerName = "Nguyễn Văn Hải",
                CustomerSignerEmail = "hai.nguyen@saobien.example.vn",
                CustomerSignedAt = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc),
                SignedFileId = signedFile.Id,
                SentBy = chief.Id,
                SentAt = new DateTime(2026, 12, 8, 10, 30, 0, DateTimeKind.Utc),
                ResultAt = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc),
            },
            boardReviewer.Name,
            "tuan.le@abc.example.vn",
            new SigningEvidence
            {
                SigningSessionId = sessionId,
                DocumentVersion = 1,
                Snapshot = validSnapshot,
                CompanySignerName = boardReviewer.Name,
                CompanySignerEmail = "tuan.le@abc.example.vn",
            },
            signedFile);

        var clock = new FixedClock();
        return new PaymentIssueService(chiefRepo, new PaymentService(chiefRepo, clock), clock, storage, mail);
    }

    [Fact]
    public async Task Chief_accountant_can_preview_issue_replay_idempotently_retry_and_link_adjustment_for_own_statement()
    {
        var chief = new Actor(accountingManager.Id, "AccountingManager", creator.DepartmentId, "Đỗ Lan Hương", creator.DepartmentId);
        var svc = CreateChiefOwnedService(chief, out var chiefRepo);
        Assert.Equal(UserRole.AccountingManager, chiefRepo.Statement.CreatedByRole);
        chiefRepo.OriginalStatement = new PaymentStatementRef(Guid.NewGuid(), "BTT-2026-000", "Issued", new DateTime(2026, 11, 1, 2, 0, 0, DateTimeKind.Utc));

        var preview = await svc.IssuePreview(chief, Code, CancellationToken.None);
        Assert.True(preview.CanIssue);
        Assert.DoesNotContain(preview.Blockers, b => b.Code == "NOT_RESPONSIBLE_ACCOUNTANT");

        // Fail initial SMTP to verify E7 + Chief Accountant RetryDelivery as well
        mail.FailNext = true;
        var req = new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha);
        var first = await svc.Issue(chief, Code, req, "idem-chief-01", CancellationToken.None);

        Assert.False(first.Replayed);
        Assert.Equal("Issued", first.Statement.Status);
        Assert.Equal(chief.Id, chiefRepo.Statement.IssuedBy);
        Assert.True(chiefRepo.Statement.IsLocked);
        Assert.Equal(signedFile.Id, chiefRepo.Statement.IssuedFileId);
        Assert.Equal(CurrentFileSha, chiefRepo.Statement.IssuedFileSha256);
        Assert.Equal("Failed", first.Delivery?.State);
        Assert.Equal(1, chiefRepo.History.Count(h => h.Action == "PAYMENT_ISSUED"));
        Assert.Equal(1, chiefRepo.History.Count(h => h.Action == "PAYMENT_ADJUSTED_BY"));
        Assert.Single(chiefRepo.Outboxes);
        Assert.Empty(mail.Sent);

        // Idempotent replay with same key must NOT duplicate audit, outbox, or email
        mail.FailNext = false;
        var replay = await svc.Issue(chief, Code, req, "idem-chief-01", CancellationToken.None);
        Assert.True(replay.Replayed);
        Assert.Equal(1, chiefRepo.History.Count(h => h.Action == "PAYMENT_ISSUED"));
        Assert.Equal(1, chiefRepo.History.Count(h => h.Action == "PAYMENT_ADJUSTED_BY"));
        Assert.Single(chiefRepo.Outboxes);
        Assert.Empty(mail.Sent);

        // Chief Accountant can retry delivery on own Issued statement
        var retried = await svc.RetryDelivery(chief, Code, "idem-chief-retry-01", CancellationToken.None);
        Assert.Equal("Sent", retried.State);
        Assert.Single(mail.Sent);

        // Download returns pinned issued file
        var (file, stream) = await svc.DownloadSignedOrIssuedFile(Code, CancellationToken.None);
        await using (stream)
        {
            Assert.Equal(signedFile.Id, file.Id);
        }
    }

    [Fact]
    public async Task Chief_accountant_cannot_issue_or_retry_other_accountants_statement_and_accountant_cannot_issue_chiefs()
    {
        var chief = new Actor(accountingManager.Id, "AccountingManager", creator.DepartmentId, "Đỗ Lan Hương", creator.DepartmentId);

        // Statement belongs to creator (Accountant) -> Chief Accountant can preview, but CanIssue=false & Issue/Retry return 403
        Assert.Equal(UserRole.Accountant, repository.Statement.CreatedByRole);
        var preview = await Service().IssuePreview(chief, Code, CancellationToken.None);
        Assert.False(preview.CanIssue);
        Assert.Contains(preview.Blockers, b => b.Code == "NOT_RESPONSIBLE_ACCOUNTANT");

        var issueEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Issue(chief, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-chief-other", CancellationToken.None));
        Assert.Equal("NOT_RESPONSIBLE_ACCOUNTANT", issueEx.Code);
        Assert.Equal(403, issueEx.Status);
        Assert.Equal(PaymentStatus.Signed, repository.Statement.Status);

        repository.Statement.Status = PaymentStatus.Issued;
        repository.Statement.IsLocked = true;
        var retryOtherEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().RetryDelivery(chief, Code, "idem-chief-retry-other", CancellationToken.None));
        Assert.Equal("NOT_RESPONSIBLE_ACCOUNTANT", retryOtherEx.Code);
        Assert.Equal(403, retryOtherEx.Status);

        // Statement belongs to Chief Accountant (CreatedByRole = AccountingManager) -> Accountant cannot issue or retry
        var chiefSvc = CreateChiefOwnedService(chief, out var chiefRepo);
        Assert.Equal(UserRole.AccountingManager, chiefRepo.Statement.CreatedByRole);

        var accIssueEx = await Assert.ThrowsAsync<BusinessException>(() =>
            chiefSvc.Issue(creator, Code, new PaymentIssueRequest(1, sessionId, signedFile.Id, CurrentFileSha), "idem-acc-chief", CancellationToken.None));
        Assert.Equal("NOT_RESPONSIBLE_ACCOUNTANT", accIssueEx.Code);
        Assert.Equal(403, accIssueEx.Status);
        Assert.Equal(PaymentStatus.Signed, chiefRepo.Statement.Status);

        chiefRepo.Statement.Status = PaymentStatus.Issued;
        chiefRepo.Statement.IsLocked = true;
        var accRetryEx = await Assert.ThrowsAsync<BusinessException>(() =>
            chiefSvc.RetryDelivery(creator, Code, "idem-acc-retry-chief", CancellationToken.None));
        Assert.Equal("NOT_RESPONSIBLE_ACCOUNTANT", accRetryEx.Code);
        Assert.Equal(403, accRetryEx.Status);
    }
}
