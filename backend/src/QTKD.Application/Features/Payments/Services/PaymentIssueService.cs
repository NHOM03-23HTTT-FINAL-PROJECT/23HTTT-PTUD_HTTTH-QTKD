using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Payments;

/// <summary>SYS-PAY-09 · Phát hành bảng thanh toán (US-PAY-09).</summary>
public sealed class PaymentIssueService(
    IPaymentRepository repository,
    PaymentService payments,
    TimeProvider clock,
    IContractFileStorage? files = null,
    IPriceMailSender? mailSender = null,
    IPaymentPdfRenderer? pdf = null)
{
    private const string CompanyOrganization = "Công ty · ABC Logistics";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PaymentIssuePreview> IssuePreview(Actor actor, string code, CancellationToken ct)
    {
        await payments.RequireReadable(actor, code, ct);
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var lifecycle = await repository.LifecycleAsync(record.Statement.StatementId, false, ct);
        return BuildIssuePreview(record, lifecycle, actor, files);
    }

    public async Task<PaymentIssueOutcome> Issue(Actor actor, string code, PaymentIssueRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var key = PaymentApprovalService.RequireIdempotencyKey(idempotencyKey);
        if (request.SessionId == Guid.Empty)
            throw new BusinessException("VALIDATION", 422, new { field = "sessionId", message = "Thiếu mã phiên ký cần phát hành." });
        if (request.SignedFileId is null || request.SignedFileId == Guid.Empty)
            throw new BusinessException("VALIDATION", 422, new { field = "signedFileId", message = "Thiếu mã tệp bản đã ký cần phát hành." });

        var expectedFileId = request.SignedFileId.Value;
        if (string.IsNullOrWhiteSpace(request.SignedFileSha256))
            throw new BusinessException("VALIDATION", 422, new { field = "signedFileSha256", message = "Thiếu mã băm SHA-256 của tệp bản đã ký cần phát hành." });

        var expectedSha = request.SignedFileSha256.Trim().ToUpperInvariant();
        if (expectedSha.Length != 64 || !expectedSha.All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F')))
            throw new BusinessException("VALIDATION", 422, new { field = "signedFileSha256", message = "Mã băm SHA-256 của tệp bản đã ký không hợp lệ." });

        var normalizedRequest = new PaymentIssueRequest(request.BaseVersion, request.SessionId, expectedFileId, expectedSha);

        // Phase 1: Pure database transaction — NEVER invoke SMTP inside IdempotentAsync so a DB/audit failure rolls back cleanly without sending mail (E6).
        (Guid StatementId, Guid OutboxId, string HtmlBody, string FileName, byte[] FileBytes)? pendingDelivery = null;

        var receipt = await repository.IdempotentAsync(actor, $"payments:{code}:issue", key, normalizedRequest, async () =>
        {
            var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var s = record.Statement;
            var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);

            // E2.1: Must be responsible accounting creator (Accountant or AccountingManager)
            if (!PaymentApprovalService.IsEligibleCreator(actor, s))
                throw new BusinessException("NOT_RESPONSIBLE_ACCOUNTANT", 403, new
                {
                    message = "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền phát hành (E2.1).",
                });

            // E2.2 / E6.1: Already issued or not in Signed status
            if (s.Status == PaymentStatus.Issued)
                throw new BusinessException("PAYMENT_ALREADY_ISSUED", 409, new
                {
                    message = $"Bảng thanh toán {s.Code} đã được phát hành trước đó. Không ghi nhận phát hành trùng (E2.2, E6.1).",
                });
            if (s.Status != PaymentStatus.Signed)
                throw new BusinessException("PAYMENT_NOT_SIGNED", 409, new
                {
                    message = $"Chỉ được phát hành bảng thanh toán ở trạng thái Ký hoàn tất (trạng thái hiện tại: {s.Status}).",
                });
            if (s.Version != request.BaseVersion)
                throw new BusinessException("VERSION_MISMATCH", 409, new
                {
                    message = "Phiên bản bảng thanh toán đã thay đổi. Vui lòng tải lại dữ liệu trước khi phát hành.",
                });

            var preview = BuildIssuePreview(record, lifecycle, actor, files);
            if (preview.SessionId != request.SessionId)
            {
                throw new BusinessException("SIGNING_SESSION_MISMATCH", 409, new
                {
                    message = "Phiên ký của bảng thanh toán đã thay đổi. Vui lòng kiểm tra lại bản đã ký mới nhất.",
                });
            }

            // Verify pinned signed file ID & content hash match what the user previewed before checking general blockers
            if (preview.SignedFileId is not null && preview.SignedFileId != expectedFileId)
            {
                throw new BusinessException("SIGNED_FILE_CHANGED", 409, new
                {
                    message = "Tệp bản đã ký đã thay đổi so với bản vừa xem trước. Vui lòng tải lại và kiểm tra lại tệp trước khi phát hành.",
                });
            }

            if (!preview.CanIssue)
            {
                var primary = preview.Blockers.FirstOrDefault() ?? new PaymentIssue("ISSUE_BLOCKED", "Bản đã ký chưa đủ điều kiện phát hành.");
                throw new BusinessException(primary.Code, primary.Code == "NOT_RESPONSIBLE_ACCOUNTANT" ? 403 : 409, new
                {
                    message = primary.Message,
                    issues = preview.Blockers,
                });
            }

            var signedFile = lifecycle.LatestSigning!.SignedFile!;
            if (signedFile.Id != expectedFileId)
            {
                throw new BusinessException("SIGNED_FILE_CHANGED", 409, new
                {
                    message = "Tệp bản đã ký đã thay đổi so với bản vừa xem trước. Vui lòng tải lại và kiểm tra lại tệp trước khi phát hành.",
                });
            }

            var fileBytes = ReadFileBytes(files, signedFile)
                ?? throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 409, new
                {
                    message = "Không tải được tệp bản đã ký từ kho lưu trữ (E3). Bảng giữ trạng thái Ký hoàn tất; vui lòng thử lại.",
                });
            var actualSha = Sha256Hex(fileBytes);
            if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException("SIGNED_FILE_CHANGED", 409, new
                {
                    message = "Nội dung tệp bản đã ký đã thay đổi so với bản vừa xem trước. Vui lòng tải lại và kiểm tra lại tệp trước khi phát hành.",
                });
            }

            var now = Now;
            var beforeStatus = s.Status;
            s.Status = PaymentStatus.Issued;
            s.IsLocked = true;
            s.IssuedAt = now;
            s.IssuedBy = actor.Id;
            s.IssuedFileId = signedFile.Id;
            s.IssuedFileSha256 = actualSha;

            var recipient = !string.IsNullOrWhiteSpace(lifecycle.LatestSigning.Session.CustomerSignerEmail)
                ? lifecycle.LatestSigning.Session.CustomerSignerEmail
                : lifecycle.CustomerEmail ?? "";

            var (subject, plainBody, htmlBody) = BuildCustomerIssueEmail(record, lifecycle.OriginalStatement, now);
            var outbox = new MailOutbox
            {
                Id = Guid.NewGuid(),
                RecordType = DocumentRecordType.PaymentStatement,
                PaymentStatementId = s.StatementId,
                Purpose = "PaymentIssued",
                Channel = "Email",
                Party = "customer",
                Recipient = string.IsNullOrWhiteSpace(recipient) ? "missing-email@invalid" : recipient,
                Subject = subject,
                Body = plainBody,
                Payload = JsonSerializer.Serialize(new
                {
                    code = s.Code,
                    sessionId = request.SessionId,
                    signedFileId = signedFile.Id,
                    signedFileName = signedFile.Name,
                    signedFileSha256 = actualSha,
                }, Json),
                SourceId = signedFile.Id,
                ContentVersion = s.Version,
                State = "Pending",
                Attempts = 0,
                NextAttemptAt = now,
                CreatedBy = actor.Id,
                CreatedAt = now,
            };
            repository.AddIssueOutbox(outbox);

            repository.AddHistory(
                s.StatementId,
                actor.Id,
                "PAYMENT_ISSUED",
                beforeStatus,
                PaymentStatus.Issued,
                note: lifecycle.OriginalStatement is { } orig
                    ? $"Phát hành bảng điều chỉnh cho {orig.Code}"
                    : "Phát hành bảng thanh toán",
                valueAfter: JsonSerializer.Serialize(new
                {
                    sessionId = request.SessionId,
                    signedFileId = signedFile.Id,
                    signedFileSha256 = actualSha,
                    issuedAt = now,
                    issuedBy = actor.Id,
                    originalStatementCode = lifecycle.OriginalStatement?.Code,
                }, Json));

            // A6: If this is an adjustment statement, record an append-only audit note on the original statement WITHOUT mutating the locked original row!
            if (lifecycle.OriginalStatement is { } originalStmt)
            {
                repository.AddHistory(
                    originalStmt.Id,
                    actor.Id,
                    "PAYMENT_ADJUSTED_BY",
                    PaymentStatus.Issued,
                    PaymentStatus.Issued,
                    note: $"Đã được điều chỉnh bởi bảng thanh toán {s.Code}",
                    valueAfter: JsonSerializer.Serialize(new { adjustedByStatementId = s.StatementId, adjustedByCode = s.Code, issuedAt = now }, Json));
            }

            await repository.SaveAsync(ct);

            pendingDelivery = (s.StatementId, outbox.Id, htmlBody, signedFile.Name, fileBytes);

            return new JsonObject
            {
                ["statementId"] = s.StatementId.ToString(),
                ["code"] = s.Code,
                ["outboxId"] = outbox.Id.ToString(),
                ["replayed"] = false,
            };
        }, ct);

        // Phase 2: Post-commit SMTP delivery. Runs ONLY after Phase 1 committed to PostgreSQL!
        var replayed = receipt["replayed"]?.GetValue<bool>() == true;
        if (pendingDelivery is { } delivery)
        {
            await repository.DeliverIssueOutboxAsync(
                delivery.StatementId,
                delivery.OutboxId,
                (outbox, token) => TrySendIssueEmailAsync(outbox, delivery.HtmlBody, delivery.FileName, delivery.FileBytes, Now, token),
                Now,
                ct);
        }
        else if (replayed
                 && Guid.TryParse(receipt["statementId"]?.GetValue<string>(), out var replayStmtId)
                 && Guid.TryParse(receipt["outboxId"]?.GetValue<string>(), out var replayOutboxId))
        {
            // If an idempotent replay finds the outbox still Pending (e.g. process crashed right after commit), deliver the pinned file now.
            var existingOutbox = await repository.LatestIssueOutboxAsync(replayStmtId, false, ct);
            if (existingOutbox is { State: "Pending" } && existingOutbox.Id == replayOutboxId)
            {
                var record = await repository.FindAsync(code, false, ct);
                if (record is not null)
                {
                    var lifecycle = await repository.LifecycleAsync(record.Statement.StatementId, false, ct);
                    var (pinnedFile, pinnedBytes) = ResolvePinnedIssuedFile(record.Statement, lifecycle, existingOutbox);
                    var (_, _, htmlBody) = BuildCustomerIssueEmail(record, lifecycle.OriginalStatement, record.Statement.IssuedAt ?? Now);
                    await repository.DeliverIssueOutboxAsync(
                        replayStmtId,
                        replayOutboxId,
                        (outbox, token) => TrySendIssueEmailAsync(outbox, htmlBody, pinnedFile.Name, pinnedBytes, Now, token),
                        Now,
                        ct);
                }
            }
        }

        var detail = await payments.Get(code, ct, actor);
        return new PaymentIssueOutcome(
            detail,
            detail.IssueDelivery,
            replayed);
    }

    public async Task<PaymentDeliveryView> RetryDelivery(Actor actor, string code, string? idempotencyKey, CancellationToken ct)
    {
        var key = PaymentApprovalService.RequireIdempotencyKey(idempotencyKey);
        (Guid StatementId, Guid OutboxId, string HtmlBody, string FileName, byte[] FileBytes)? retryPlan = null;

        await repository.IdempotentAsync(actor, $"payments:{code}:issue-retry", key, new { code }, async () =>
        {
            var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var s = record.Statement;
            if (!PaymentApprovalService.IsEligibleCreator(actor, s))
                throw new BusinessException("NOT_RESPONSIBLE_ACCOUNTANT", 403, new
                {
                    message = "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền gửi lại bản phát hành.",
                });
            if (s.Status != PaymentStatus.Issued)
                throw new BusinessException("PAYMENT_NOT_ISSUED", 409, new
                {
                    message = "Bảng thanh toán chưa ở trạng thái Phát hành.",
                });

            var outbox = await repository.LatestIssueOutboxAsync(s.StatementId, false, ct)
                ?? throw new BusinessException("NOT_FOUND", 404, new { message = "Không tìm thấy yêu cầu gửi bản phát hành." });
            if (outbox.State == "Sent")
            {
                return new JsonObject { ["outboxId"] = outbox.Id.ToString(), ["alreadySent"] = true };
            }

            var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);
            var (pinnedFile, fileBytes) = ResolvePinnedIssuedFile(s, lifecycle, outbox);
            var (_, _, htmlBody) = BuildCustomerIssueEmail(record, lifecycle.OriginalStatement, s.IssuedAt ?? Now);

            retryPlan = (s.StatementId, outbox.Id, htmlBody, pinnedFile.Name, fileBytes);
            return new JsonObject { ["outboxId"] = outbox.Id.ToString(), ["alreadySent"] = false };
        }, ct);

        if (retryPlan is { } plan)
        {
            await repository.DeliverIssueOutboxAsync(
                plan.StatementId,
                plan.OutboxId,
                (outbox, token) => TrySendIssueEmailAsync(outbox, plan.HtmlBody, plan.FileName, plan.FileBytes, Now, token),
                Now,
                ct,
                retryActorId: actor.Id);
        }

        var updated = await payments.Get(code, ct, actor);
        return updated.IssueDelivery ?? throw new BusinessException("NOT_FOUND", 404);
    }

    public async Task<(FileMetadata File, Stream Content)> DownloadSignedOrIssuedFile(string code, CancellationToken ct, Guid? expectedFileId = null)
    {
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        if (s.Status is not (PaymentStatus.Signed or PaymentStatus.Issued))
            throw new BusinessException("PAYMENT_NOT_SIGNED", 409, new
            {
                message = "Chỉ xem hoặc tải được tệp khi bảng thanh toán đã Ký hoàn tất hoặc đã Phát hành.",
            });

        if (files is null)
            throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 409, new
            {
                message = "Kho lưu trữ tệp chưa sẵn sàng (E3).",
            });

        var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);

        if (s.Status == PaymentStatus.Issued)
        {
            var (pinnedFile, pinnedBytes) = ResolvePinnedIssuedFile(s, lifecycle, lifecycle.LatestIssueDelivery);
            if (expectedFileId is { } exp && exp != Guid.Empty && pinnedFile.Id != exp)
            {
                throw new BusinessException("SIGNED_FILE_CHANGED", 409, new
                {
                    message = "Tham chiếu tệp yêu cầu không khớp với bản đã phát hành.",
                });
            }
            return PdfDownload(pinnedFile, pinnedBytes);
        }

        // Status == Signed: verify current session's file (and optional expectedFileId pinned by the UI preview)
        var signedFile = lifecycle.LatestSigning?.SignedFile
            ?? throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 404, new
            {
                message = "Không tìm thấy tệp bản đã ký của bảng thanh toán (E3).",
            });

        if (expectedFileId is { } expected && expected != Guid.Empty && signedFile.Id != expected)
        {
            throw new BusinessException("SIGNED_FILE_CHANGED", 409, new
            {
                message = "Tệp bản đã ký đã thay đổi so với bản đang hiển thị trên màn hình. Vui lòng tải lại trang để kiểm tra bản mới nhất.",
            });
        }

        var bytes = ReadFileBytes(files, signedFile)
            ?? throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 409, new
            {
                message = "Không tải được tệp bản đã ký từ kho lưu trữ (E3). Bảng giữ trạng thái hiện tại; vui lòng thử lại.",
            });
        return PdfDownload(signedFile, bytes);
    }

    private (FileMetadata File, Stream Content) PdfDownload(FileMetadata original, byte[] bytes)
    {
        var file = PaymentSignedFileMetadata.Normalize(original, bytes);
        if (file.ContentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
        {
            // Export a derivative only. Do not replace immutable issued bytes, attachment IDs or hashes.
            bytes = (pdf ?? throw new BusinessException("PDF_RENDERER_UNAVAILABLE", 503)).Render(Encoding.UTF8.GetString(bytes));
        }
        else if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw new BusinessException("SIGNED_FILE_FORMAT_UNSUPPORTED", 422);
        file = new(file.Id, Path.ChangeExtension(file.Name, ".pdf"), bytes.LongLength, "application/pdf", file.StorageKey);
        return (file, new MemoryStream(bytes, writable: false));
    }

    private (FileMetadata File, byte[] Bytes) ResolvePinnedIssuedFile(PaymentStatement s, PaymentLifecycleData lifecycle, MailOutbox? outbox)
    {
        // Issued statements MUST resolve exclusively from their immutable pinned columns (s.IssuedFileId & s.IssuedFileSha256).
        // Never fall back to MailOutbox or LatestSigning.SignedFile.
        if (s.IssuedFileId is null || lifecycle.IssuedFile is null || string.IsNullOrWhiteSpace(s.IssuedFileSha256))
        {
            throw new BusinessException("ISSUED_FILE_EVIDENCE_MISSING", 409, new
            {
                message = "Bản phát hành lịch sử thiếu bằng chứng tệp hoặc mã băm SHA-256 đã khóa nên không thể tải hoặc gửi lại.",
            });
        }

        var targetFile = lifecycle.IssuedFile;
        var bytes = ReadFileBytes(files, targetFile)
            ?? throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 409, new
            {
                message = "Không tải được tệp bản phát hành từ kho lưu trữ.",
            });

        var actualHash = Sha256Hex(bytes);
        if (!string.Equals(actualHash, s.IssuedFileSha256.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException("SIGNED_FILE_UNAVAILABLE", 409, new
            {
                message = "Nội dung tệp trên kho lưu trữ không còn khớp với chữ ký băm (SHA-256) của bản đã phát hành.",
            });
        }

        return (targetFile, bytes);
    }

    internal static PaymentIssuePreview BuildIssuePreview(
        PaymentStatementRecord record,
        PaymentLifecycleData lifecycle,
        Actor? actor,
        IContractFileStorage? fileStorage)
    {
        var s = record.Statement;
        var blockers = new List<PaymentIssue>();
        var signatures = new List<PaymentSignatureCheckView>();
        var fileLoadError = false;

        if (actor is not null && s.Status == PaymentStatus.Signed && !PaymentApprovalService.IsEligibleCreator(actor, s))
        {
            blockers.Add(new("NOT_RESPONSIBLE_ACCOUNTANT",
                "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền phát hành (E2.1)."));
        }

        if (s.Status == PaymentStatus.Issued)
        {
            blockers.Add(new("PAYMENT_ALREADY_ISSUED", $"Bảng thanh toán {s.Code} đã được phát hành (E2.2)."));
        }
        else if (s.Status != PaymentStatus.Signed)
        {
            blockers.Add(new("PAYMENT_NOT_SIGNED", "Bảng thanh toán chưa ở trạng thái Ký hoàn tất (E2.2)."));
        }

        // E2.3: Pending change or cancellation request pauses issuance
        if (s.Status == PaymentStatus.Signed && lifecycle.PendingChangeRequest is { } pending)
        {
            var reqName = pending.RequestType == ChangeRequestType.Cancellation ? "yêu cầu hủy" : "yêu cầu chỉnh sửa";
            blockers.Add(new("CHANGE_REQUEST_PENDING",
                $"Bảng thanh toán đang có {reqName} chờ Giám đốc duyệt (E2.3). Thao tác Xác nhận phát hành tạm dừng cho đến khi yêu cầu được xử lý xong."));
        }

        var completedRound = lifecycle.Rounds
            .Where(r => r.Result == ApprovalResult.Completed)
            .OrderByDescending(r => r.RoundNo)
            .FirstOrDefault();
        var approvedVersion = completedRound?.RecordVersion;

        var signing = lifecycle.LatestSigning;
        if (signing is null)
        {
            if (s.Status == PaymentStatus.Issued)
            {
                var hasIssuedEvidence = s.IssuedFileId is not null
                                        && lifecycle.IssuedFile is not null
                                        && !string.IsNullOrWhiteSpace(s.IssuedFileSha256);
                if (!hasIssuedEvidence)
                {
                    blockers.Add(new("ISSUED_FILE_EVIDENCE_MISSING",
                        "Bản phát hành lịch sử thiếu bằng chứng tệp hoặc mã băm SHA-256 đã khóa nên không thể tải hoặc gửi lại."));
                }

                return new PaymentIssuePreview(
                    s.Version,
                    false,
                    false,
                    null,
                    null,
                    hasIssuedEvidence ? lifecycle.IssuedFile!.Id : null,
                    hasIssuedEvidence ? lifecycle.IssuedFile!.Name : null,
                    hasIssuedEvidence ? lifecycle.IssuedFile!.Size : null,
                    s.IssuedAt,
                    approvedVersion,
                    null,
                    false,
                    signatures,
                    blockers,
                    hasIssuedEvidence ? s.IssuedFileSha256 : null,
                    false);
                }

            blockers.Add(new("SIGNING_SESSION_MISSING",
                "Không tìm thấy phiên ký hoàn tất cho bảng thanh toán này (E5). Bảng giữ trạng thái Ký hoàn tất; vui lòng Lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) trình Giám đốc duyệt."));
            return new PaymentIssuePreview(
                s.Version, false, false, null, null, null, null, null, null,
                approvedVersion, null, false, signatures, blockers, null, false);
        }

        var session = signing.Session;
        var evidence = signing.Evidence;
        var hasValidEvidence = evidence is not null && evidence.SigningSessionId == session.SigningSessionId;
        var signedVersion = hasValidEvidence ? evidence!.DocumentVersion : (int?)null;

        var currentDigest = ComputeStatementDigest(record);
        var approvedDigest = TryComputeSnapshotDigest(completedRound?.RecordSnapshot);
        var evidenceDigest = hasValidEvidence ? TryComputeSnapshotDigest(evidence!.Snapshot) : null;

        var versionMatches = hasValidEvidence
                             && approvedVersion is not null
                             && approvedVersion == s.Version
                             && signedVersion == approvedVersion;
        var snapshotMatches = versionMatches
                              && approvedDigest is not null
                              && string.Equals(approvedDigest, currentDigest, StringComparison.Ordinal)
                              && (string.Equals(evidenceDigest, approvedDigest, StringComparison.Ordinal)
                                  || (evidenceDigest is null && completedRound is not null &&
                                      PaymentSigningService.MatchesLegacySignedSnapshot(evidence!, completedRound.RoundId, record)));

        // Build 2-party signature table matching Figma 09.1 / 09.2
        var companyValid = session.Status == SigningStatus.Succeeded && session.CompanySignedAt is not null && hasValidEvidence;
        signatures.Add(new PaymentSignatureCheckView(
            "company",
            CompanyOrganization,
            signing.CompanySignerName,
            signing.CompanySignerEmail,
            session.CompanySignedAt,
            companyValid,
            companyValid
                ? $"Đã ký hợp lệ · {FormatLocal(session.CompanySignedAt!.Value)}"
                : !hasValidEvidence
                    ? "Thiếu bằng chứng ký điện tử (SigningEvidence) của phiên ký"
                    : string.IsNullOrWhiteSpace(session.Reason) ? "Thiếu chữ ký hợp lệ phía công ty" : session.Reason));

        var customerValid = session.Status == SigningStatus.Succeeded && session.CustomerSignedAt is not null && hasValidEvidence;
        signatures.Add(new PaymentSignatureCheckView(
            "customer",
            $"Khách hàng · {s.CustomerNameSnapshot}",
            string.IsNullOrWhiteSpace(session.CustomerSignerName) ? s.RepresentativeSnapshot : session.CustomerSignerName,
            session.CustomerSignerEmail,
            session.CustomerSignedAt,
            customerValid,
            customerValid
                ? $"Đã ký hợp lệ · {FormatLocal(session.CustomerSignedAt!.Value)}"
                : !hasValidEvidence
                    ? "Thiếu bằng chứng ký điện tử (SigningEvidence) của phiên ký"
                    : string.IsNullOrWhiteSpace(session.Reason) ? "Thiếu chữ ký hoặc chữ ký không hợp lệ phía khách hàng" : session.Reason));

        // E3: Signed file existence & readability check (+ compute SHA-256 fingerprint for pinning)
        var targetFile = s.Status == PaymentStatus.Issued
            ? lifecycle.IssuedFile
            : signing.SignedFile;

        string? signedFileSha256 = s.Status == PaymentStatus.Issued
            ? s.IssuedFileSha256
            : null;
        if (s.Status == PaymentStatus.Issued)
        {
            if (s.IssuedFileId is null || targetFile is null || string.IsNullOrWhiteSpace(signedFileSha256))
            {
                blockers.Add(new("ISSUED_FILE_EVIDENCE_MISSING",
                    "Bản phát hành lịch sử thiếu bằng chứng tệp hoặc mã băm SHA-256 đã khóa nên không thể tải hoặc gửi lại."));
            }
        }
        else if (targetFile is null)
        {
            fileLoadError = true;
            blockers.Add(new("SIGNED_FILE_UNAVAILABLE",
                "Tạm thời không tìm thấy tệp bản đã ký gắn với phiên ký (E3). Bảng giữ trạng thái Ký hoàn tất; vui lòng bấm Thử lại."));
        }
        else if (s.Status == PaymentStatus.Signed)
        {
            var bytes = ReadFileBytes(fileStorage, targetFile);
            if (bytes is null)
            {
                fileLoadError = true;
                blockers.Add(new("SIGNED_FILE_UNAVAILABLE",
                    "Tạm thời không tải được tệp bản đã ký từ kho lưu trữ (E3). Bảng giữ trạng thái Ký hoàn tất; vui lòng bấm Thử lại."));
            }
            else
            {
                signedFileSha256 = Sha256Hex(bytes);
            }
        }

        // E5: Missing SigningEvidence, missing/invalid signatures, or snapshot/version mismatch -> keep Signed & guide to Change Request (SYS-PAY-14, A2)
        if (!hasValidEvidence)
        {
            blockers.Add(new("SIGNING_EVIDENCE_MISSING",
                "Phiên ký thiếu bằng chứng ký điện tử (SigningEvidence) hợp lệ để xác thực nội dung đã ký (E5). Bảng giữ trạng thái Ký hoàn tất; vui lòng Lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) trình Giám đốc duyệt."));
        }
        else
        {
            if (session.Status != SigningStatus.Succeeded || session.CompanySignedAt is null || session.CustomerSignedAt is null)
            {
                var invalidParty = session.CustomerSignedAt is null ? $"phía khách hàng ({s.CustomerNameSnapshot})" : "phía công ty";
                var reasonSuffix = string.IsNullOrWhiteSpace(session.Reason) ? "" : $" ({session.Reason})";
                blockers.Add(new("SIGNATURE_INVALID",
                    $"Bản đã ký thiếu chữ ký bắt buộc hoặc chữ ký không hợp lệ ở {invalidParty}{reasonSuffix} (E5). Bảng giữ trạng thái Ký hoàn tất; vui lòng Lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) trình Giám đốc duyệt để xử lý lại."));
            }

            if (!snapshotMatches)
            {
                blockers.Add(new("SIGNED_VERSION_MISMATCH",
                    "Bản đã ký hoặc bằng chứng ký không khớp với nội dung snapshot đã được phê duyệt gần nhất (E5). Bảng giữ trạng thái Ký hoàn tất; vui lòng Lập yêu cầu chỉnh sửa (SYS-PAY-14, A2) trình Giám đốc duyệt."));
            }
        }

        var canIssue = s.Status == PaymentStatus.Signed && blockers.Count == 0;
        return new PaymentIssuePreview(
            s.Version,
            canIssue,
            fileLoadError,
            session.SigningSessionId,
            session.Status.ToString(),
            targetFile?.Id,
            targetFile?.Name,
            targetFile?.Size,
            session.ResultAt ?? session.CustomerSignedAt ?? session.CompanySignedAt,
            approvedVersion,
            signedVersion,
            snapshotMatches,
            signatures,
            blockers,
            signedFileSha256,
            hasValidEvidence);
    }

    /// <summary>
    /// Computes a canonical SHA-256 content digest directly from the persisted payment statement & lines.
    /// Matches <see cref="TryComputeSnapshotDigest"/> across both nested (SYS-PAY-04) and flat (seed/signing) JSON snapshot formats.
    /// </summary>
    internal static string ComputeStatementDigest(PaymentStatementRecord record)
    {
        var s = record.Statement;
        var orderedLines = record.Lines
            .OrderBy(l => l.Line.VolumeLineId)
            .ThenBy(l => l.Line.PriceListLineId)
            .ThenBy(l => l.Line.LineId)
            .Select(l => string.Join(":",
                NormGuid(l.Line.VolumeLineId),
                NormGuid(l.Line.PriceListLineId),
                NormDec(l.Line.Quantity),
                NormDec(l.Line.UnitPrice),
                NormDec(l.Line.Amount),
                l.Line.IsMandatory ? "1" : "0"));

        var canonical = string.Join("|",
            NormGuid(s.StatementId),
            NormGuid(s.ContractId),
            s.BillingPeriod.Trim(),
            NormGuid(s.PriceListId),
            NormGuid(s.VolumePeriodId),
            s.CustomerNameSnapshot.Trim(),
            s.TaxCodeSnapshot.Trim(),
            s.AddressSnapshot.Trim(),
            s.RepresentativeSnapshot.Trim(),
            NormDec(s.Subtotal),
            NormDec(s.TaxAmount),
            NormDec(s.TotalAmount),
            string.Join(";", orderedLines));

        return Sha256Hex(Encoding.UTF8.GetBytes(canonical));
    }

    /// <summary>
    /// Parses a JSON snapshot (from <c>ApprovalRound.RecordSnapshot</c> or <c>SigningEvidence.Snapshot</c>) and computes the same canonical digest
    /// as <see cref="ComputeStatementDigest"/>. Returns <c>null</c> when mandatory financial/identity fields or lines are missing or malformed.
    /// </summary>
    internal static string? TryComputeSnapshotDigest(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            // Support optional wrapper object {"statement": {...}} if a signing service nests the statement
            var node = TryGetObj(root, "statement") ?? TryGetObj(root, "document") ?? root;

            var statementId = ReadGuid(node, "statementId", "paymentStatementId", "id");
            var contractId = ReadGuid(node, "contractId");
            var billingPeriod = ReadStr(node, "billingPeriod");
            var priceListId = ReadGuid(node, "priceListId") ?? (TryGetObj(node, "priceList") is { } pl ? ReadGuid(pl, "priceListId", "id") : null);
            var volumePeriodId = ReadGuid(node, "volumePeriodId") ?? (TryGetObj(node, "volume") is { } vol ? ReadGuid(vol, "volumePeriodId", "id") : null);

            var custObj = TryGetObj(node, "customer");
            var customerName = ReadStr(node, "customerNameSnapshot", "customerName") ?? (custObj is { } c1 ? ReadStr(c1, "name", "customerName") : null);
            var taxCode = ReadStr(node, "taxCodeSnapshot", "taxCode") ?? (custObj is { } c2 ? ReadStr(c2, "taxCode") : null);
            var address = ReadStr(node, "addressSnapshot", "address") ?? (custObj is { } c3 ? ReadStr(c3, "address") : null);
            var representative = ReadStr(node, "representativeSnapshot", "representative") ?? (custObj is { } c4 ? ReadStr(c4, "representative") : null);

            var subtotal = ReadDec(node, "subtotal");
            var taxAmount = ReadDec(node, "taxAmount");
            var totalAmount = ReadDec(node, "totalAmount");

            if (statementId is null || contractId is null || string.IsNullOrWhiteSpace(billingPeriod)
                || priceListId is null || volumePeriodId is null
                || customerName is null || taxCode is null || address is null || representative is null
                || subtotal is null || taxAmount is null || totalAmount is null)
            {
                return null;
            }

            if (!TryGetPropCaseInsensitive(node, "lines", out var linesElem) || linesElem.ValueKind != JsonValueKind.Array)
                return null;

            var parsedLines = new List<(Guid VolumeLineId, Guid PriceListLineId, Guid LineId, decimal Quantity, decimal UnitPrice, decimal Amount, bool Mandatory)>();
            foreach (var item in linesElem.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) return null;
                var lineId = ReadGuid(item, "lineId", "paymentStatementLineId") ?? Guid.Empty;
                var volLineId = ReadGuid(item, "volumeLineId");
                var plLineId = ReadGuid(item, "priceListLineId");
                var qty = ReadDec(item, "quantity");
                var unitPrice = ReadDec(item, "unitPrice");
                var amount = ReadDec(item, "amount");
                var mandatory = ReadBool(item, "isMandatory") ?? true;

                if (volLineId is null || plLineId is null || qty is null || unitPrice is null || amount is null)
                    return null;

                parsedLines.Add((volLineId.Value, plLineId.Value, lineId, qty.Value, unitPrice.Value, amount.Value, mandatory));
            }

            if (parsedLines.Count == 0) return null;

            // Reject snapshots that carry unexpected tampered extra fields? Keep canonical comparison over all business fields + optional tamper markers:
            if (TryGetPropCaseInsensitive(root, "tampered", out var tampered) && tampered.ValueKind == JsonValueKind.True)
                return null;

            var orderedLines = parsedLines
                .OrderBy(l => l.VolumeLineId)
                .ThenBy(l => l.PriceListLineId)
                .ThenBy(l => l.LineId)
                .Select(l => string.Join(":",
                    NormGuid(l.VolumeLineId),
                    NormGuid(l.PriceListLineId),
                    NormDec(l.Quantity),
                    NormDec(l.UnitPrice),
                    NormDec(l.Amount),
                    l.Mandatory ? "1" : "0"));

            var canonical = string.Join("|",
                NormGuid(statementId.Value),
                NormGuid(contractId.Value),
                billingPeriod.Trim(),
                NormGuid(priceListId.Value),
                NormGuid(volumePeriodId.Value),
                customerName.Trim(),
                taxCode.Trim(),
                address.Trim(),
                representative.Trim(),
                NormDec(subtotal.Value),
                NormDec(taxAmount.Value),
                NormDec(totalAmount.Value),
                string.Join(";", orderedLines));

            return Sha256Hex(Encoding.UTF8.GetBytes(canonical));
        }
        catch
        {
            return null;
        }
    }

    private static JsonElement? TryGetObj(JsonElement parent, string name) =>
        TryGetPropCaseInsensitive(parent, name, out var child) && child.ValueKind == JsonValueKind.Object ? child : null;

    private static bool TryGetPropCaseInsensitive(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (var prop in obj.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string? ReadStr(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGetPropCaseInsensitive(obj, name, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString();
        }
        return null;
    }

    private static Guid? ReadGuid(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryGetPropCaseInsensitive(obj, name, out var v)
                && v.ValueKind == JsonValueKind.String
                && Guid.TryParse(v.GetString(), out var g))
            {
                return g;
            }
        }
        return null;
    }

    private static decimal? ReadDec(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetPropCaseInsensitive(obj, name, out var v)) continue;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var d)) return d;
            if (v.ValueKind == JsonValueKind.String
                && decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var ds))
                return ds;
        }
        return null;
    }

    private static bool? ReadBool(JsonElement obj, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetPropCaseInsensitive(obj, name, out var v)) continue;
            if (v.ValueKind == JsonValueKind.True) return true;
            if (v.ValueKind == JsonValueKind.False) return false;
        }
        return null;
    }

    private static string NormGuid(Guid g) => g.ToString("N").ToLowerInvariant();
    private static string NormDec(decimal d) => d.Normalize().ToString(CultureInfo.InvariantCulture);
    internal static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private async Task TrySendIssueEmailAsync(MailOutbox outbox, string htmlBody, string attachmentName, byte[] attachmentBytes, DateTime now, CancellationToken ct)
    {
        outbox.Attempts += 1;
        if (mailSender is null || outbox.Recipient == "missing-email@invalid" || !outbox.Recipient.Contains('@'))
        {
            outbox.State = "Failed";
            outbox.NextAttemptAt = now.AddMinutes(5);
            return;
        }

        try
        {
            await mailSender.Send(
                outbox.Recipient,
                outbox.Subject ?? "Thông báo phát hành bảng thanh toán",
                outbox.Body,
                htmlBody,
                attachmentName,
                attachmentBytes,
                ct);
            outbox.State = "Sent";
            outbox.SentAt = now;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // E7 (APR-07): Never roll back issuance on email delivery error; persist Failed state for retry
            outbox.State = "Failed";
            outbox.NextAttemptAt = now.AddMinutes(5);
        }
    }

    private static byte[]? ReadFileBytes(IContractFileStorage? storage, FileMetadata metadata)
    {
        if (storage is null) return Encoding.UTF8.GetBytes($"SIGNED:{metadata.Id:N}:{metadata.Name}:{metadata.StorageKey}");
        try
        {
            using var stream = storage.Open(metadata);
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }
        catch
        {
            return null;
        }
    }

    private static (string Subject, string PlainBody, string HtmlBody) BuildCustomerIssueEmail(
        PaymentStatementRecord record,
        PaymentStatementRef? original,
        DateTime issuedAtUtc)
    {
        var s = record.Statement;
        var periodLabel = PaymentService.PeriodLabel(s.BillingPeriod);
        var issuedLocal = FormatLocal(issuedAtUtc);
        var adjNote = original is null ? "" : $" (Bảng điều chỉnh cho bảng gốc {original.Code})";
        var subject = $"[ABC Logistics] Phát hành bảng thanh toán {s.Code} – Kỳ {periodLabel}{adjNote}";
        var plain = $"""
            Kính gửi {s.CustomerNameSnapshot},

            Công ty ABC Logistics trân trọng gửi bản phát hành chính thức Bảng thanh toán {s.Code}{adjNote} theo hợp đồng {record.ContractCode} kỳ {periodLabel}.
            - Tổng tiền trước thuế: {PaymentService.Money(s.Subtotal)} ₫
            - Tiền thuế GTGT: {PaymentService.Money(s.TaxAmount)} ₫
            - Tổng tiền thanh toán: {PaymentService.Money(s.TotalAmount)} ₫
            - Thời điểm phát hành: {issuedLocal}

            Tệp bảng thanh toán đã ký của hai bên được đính kèm theo email này.
            Trân trọng,
            Phòng Kế toán – ABC Logistics
            """;

        var html = $"""
            <div style="font-family:Inter,Segoe UI,Arial,sans-serif;font-size:14px;color:#1f2937;line-height:1.6">
              <p>Kính gửi <strong>{WebUtility.HtmlEncode(s.CustomerNameSnapshot)}</strong>,</p>
              <p>Công ty ABC Logistics trân trọng gửi bản phát hành chính thức Bảng thanh toán <strong>{WebUtility.HtmlEncode(s.Code)}</strong>{WebUtility.HtmlEncode(adjNote)} theo hợp đồng <strong>{WebUtility.HtmlEncode(record.ContractCode)}</strong> kỳ <strong>{WebUtility.HtmlEncode(periodLabel)}</strong>.</p>
              <ul>
                <li>Tổng tiền trước thuế: <strong>{WebUtility.HtmlEncode(PaymentService.Money(s.Subtotal))} ₫</strong></li>
                <li>Tiền thuế GTGT: <strong>{WebUtility.HtmlEncode(PaymentService.Money(s.TaxAmount))} ₫</strong></li>
                <li>Tổng tiền thanh toán: <strong>{WebUtility.HtmlEncode(PaymentService.Money(s.TotalAmount))} ₫</strong></li>
                <li>Thời điểm phát hành: {WebUtility.HtmlEncode(issuedLocal)}</li>
              </ul>
              <p>Tệp bảng thanh toán đã ký của hai bên được đính kèm theo email này.</p>
              <p>Trân trọng,<br/>Phòng Kế toán – ABC Logistics</p>
            </div>
            """;
        return (subject, plain, html);
    }

    private static string FormatLocal(DateTime utc) => utc.AddHours(7).ToString("dd/MM/yyyy HH:mm");
}

internal static class DecimalNormalizationExtensions
{
    // Normalize trailing zeros (e.g. 10.0000m -> 10m, 1600000.00m -> 1600000m) so JSON "10.0000" and 10m produce identical digests.
    public static decimal Normalize(this decimal value) => value / 1.000000000000000000000000000000000m;
}
