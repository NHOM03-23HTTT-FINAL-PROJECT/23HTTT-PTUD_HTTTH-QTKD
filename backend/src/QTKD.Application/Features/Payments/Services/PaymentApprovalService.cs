using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;

namespace QTKD.Application.Features.Payments;

/// <summary>SYS-PAY-04 (Trình duyệt bảng thanh toán) & SYS-PAY-05 (Duyệt bảng thanh toán). SYS-PAY-16 (Phân công) được tích hợp qua ApprovalStep (NotStarted -> Pending).</summary>
public sealed class PaymentApprovalService(
    IPaymentRepository repository,
    PaymentService payments,
    WorkflowEngine workflow,
    TimeProvider clock)
{
    public const string Step1Name = "Duyệt kế toán";
    public const string Step2Name = "Phê duyệt";
    private const string RevisionMarker = "[Nội dung cần chỉnh sửa] ";
    private const string ReasonMarker = "\n[Lý do] ";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static string RequireIdempotencyKey(string? key)
    {
        var trimmed = key?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 128 || trimmed.Any(char.IsControl))
        {
            throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 400, new
            {
                message = "Thiếu khóa chống gửi lặp (Idempotency-Key).",
            });
        }
        return trimmed;
    }

    public async Task<PaymentApprovalInboxPage> Inbox(Actor actor, bool done, CancellationToken ct) =>
        await repository.ApprovalInboxAsync(actor.Id, done, ct);

    public async Task<PaymentSubmitPreview> SubmitPreview(Actor actor, string code, CancellationToken ct)
    {
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        var source = await repository.SourceAsync(s.ContractId, s.BillingPeriod, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);
        var accountingManager = await repository.ActiveDepartmentManagerAsync("KTOAN", ct);
        var boardManager = await repository.ActiveDepartmentManagerAsync("BGD", ct);
        var sourceChange = PaymentService.SourceChange(record, source);

        var blockers = EvaluateSubmitBlockers(actor, record, source, lifecycle, accountingManager, sourceChange);
        var nextRoundNo = lifecycle.Rounds.Select(r => r.RoundNo).DefaultIfEmpty(0).Max() + 1;
        return new PaymentSubmitPreview(
            s.Version,
            nextRoundNo,
            nextRoundNo > 1,
            record.Lines.Count,
            s.Subtotal,
            s.TaxAmount,
            s.TotalAmount,
            blockers.Count == 0,
            accountingManager?.Name,
            boardManager?.Name,
            blockers);
    }

    public async Task<PaymentSubmitOutcome> Submit(Actor actor, string code, PaymentSubmitRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var key = RequireIdempotencyKey(idempotencyKey);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 2000 })
            throw new BusinessException("VALIDATION", 422, new { field = "note", message = "Ghi chú trình không được vượt quá 2000 ký tự." });

        var receipt = await repository.IdempotentAsync(actor, $"payments:{code}:submit", key, new { request.BaseVersion, Note = note }, async () =>
        {
            var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var s = record.Statement;
            var source = await repository.SourceAsync(s.ContractId, s.BillingPeriod, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var lifecycle = await repository.LifecycleAsync(s.StatementId, true, ct);
            var accountingManager = await repository.ActiveDepartmentManagerAsync("KTOAN", ct);

            // E3.1: Must be statement creator
            if (actor.Role != "Accountant" || actor.Id != s.CreatedBy)
                throw new BusinessException("NOT_STATEMENT_CREATOR", 403, new
                {
                    message = "Chỉ Nhân viên Kế toán lập bảng thanh toán mới có quyền trình duyệt.",
                });

            // E3.2: Status checks
            if (s.Status == PaymentStatus.Rejected)
                throw new BusinessException("PAYMENT_REJECTED_FINAL", 409, new
                {
                    message = "Bảng thanh toán đã bị từ chối nên không được trình duyệt lại (APR-04). Vui lòng lập bảng thanh toán mới nếu vẫn cần thu phí.",
                });
            if (s.Status == PaymentStatus.Submitted || lifecycle.Rounds.Any(r => r.Result == ApprovalResult.Running))
                throw new BusinessException("PAYMENT_ALREADY_SUBMITTED", 409, new
                {
                    message = "Bảng thanh toán đã ở trạng thái Trình duyệt và đang có lượt duyệt chưa kết thúc.",
                });
            if (s.Status != PaymentStatus.Reconciled)
                throw new BusinessException("PAYMENT_INVALID_STATUS", 409, new
                {
                    message = $"Chỉ được trình duyệt bảng ở trạng thái Đã đối soát (trạng thái hiện tại: {s.Status}).",
                });
            if (s.Version != request.BaseVersion)
                throw new BusinessException("VERSION_MISMATCH", 409, new
                {
                    message = "Phiên bản bảng thanh toán đã thay đổi. Vui lòng tải lại dữ liệu trước khi trình.",
                });

            var sourceChange = PaymentService.SourceChange(record, source);
            var blockers = EvaluateSubmitBlockers(actor, record, source, lifecycle, accountingManager, sourceChange);
            if (blockers.Count > 0)
            {
                var primary = blockers[0];
                throw new BusinessException(primary.Code, primary.Code == "NOT_STATEMENT_CREATOR" ? 403 : 409, new
                {
                    message = primary.Message,
                    issues = blockers,
                });
            }

            var now = Now;
            var nextRoundNo = lifecycle.Rounds.Select(r => r.RoundNo).DefaultIfEmpty(0).Max() + 1;
            var roundId = Guid.NewGuid();
            var snapshot = BuildSubmissionSnapshot(record, source, lifecycle.Reconciliation, note, nextRoundNo);

            var round = new ApprovalRound
            {
                RoundId = roundId,
                RecordType = DocumentRecordType.PaymentStatement,
                StatementId = s.StatementId,
                RecordVersion = s.Version,
                RoundNo = nextRoundNo,
                SubmittedBy = actor.Id,
                SubmittedAt = now,
                Result = ApprovalResult.Running,
                RecordSnapshot = snapshot,
            };

            var steps = new[]
            {
                new ApprovalStep
                {
                    StepId = Guid.NewGuid(),
                    RoundId = roundId,
                    StepOrder = 1,
                    StepName = Step1Name,
                    StepStatus = ApprovalStepStatus.NotStarted,
                },
                new ApprovalStep
                {
                    StepId = Guid.NewGuid(),
                    RoundId = roundId,
                    StepOrder = 2,
                    StepName = Step2Name,
                    StepStatus = ApprovalStepStatus.NotStarted,
                },
            };

            var beforeStatus = s.Status;
            s.Status = PaymentStatus.Submitted;
            s.SubmissionNote = note;

            repository.AddApprovalRound(round, steps);
            repository.NotifyStatement(
                accountingManager!.Id,
                s.StatementId,
                NotificationKinds.AssignmentRequired(Step1Name, s.Code),
                now,
                $"payments:submit:{roundId:N}:step1-assign");
            repository.AddHistory(
                s.StatementId,
                actor.Id,
                nextRoundNo > 1 ? "PAYMENT_RESUBMITTED" : "PAYMENT_SUBMITTED",
                beforeStatus,
                PaymentStatus.Submitted,
                note: note ?? $"Lượt duyệt #{nextRoundNo}",
                valueAfter: JsonSerializer.Serialize(new { roundId, roundNo = nextRoundNo, version = s.Version, note }, Json));

            await repository.SaveAsync(ct);

            return new JsonObject
            {
                ["code"] = s.Code,
                ["roundId"] = roundId.ToString(),
                ["roundNo"] = nextRoundNo,
                ["replayed"] = false,
            };
        }, ct);

        var detail = await payments.Get(code, ct, actor);
        return new PaymentSubmitOutcome(
            detail,
            Guid.Parse(receipt["roundId"]!.GetValue<string>()),
            receipt["roundNo"]!.GetValue<int>(),
            receipt["replayed"]?.GetValue<bool>() == true);
    }

    public async Task<PaymentDecisionOutcome> Decide(Actor actor, string code, PaymentDecisionRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var key = RequireIdempotencyKey(idempotencyKey);
        var action = request.Action?.Trim().ToLowerInvariant() ?? "";
        if (action is not ("approve" or "revision" or "reject"))
            throw new BusinessException("VALIDATION", 422, new { field = "action", message = "Quyết định phê duyệt không hợp lệ." });

        // E8.1 (APR-03): Mandatory comment/reason & revision detail validation before opening write lock
        var comment = request.Comment?.Trim() ?? "";
        var revisionDetail = request.RevisionDetail?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(comment))
        {
            var msg = action switch
            {
                "approve" => "Vui lòng nhập nhận xét phê duyệt bắt buộc (APR-03).",
                "revision" => "Vui lòng nhập lý do yêu cầu chỉnh sửa bắt buộc (APR-03).",
                _ => "Vui lòng nhập lý do từ chối bắt buộc (APR-03).",
            };
            throw new BusinessException("COMMENT_REQUIRED", 422, new { field = "comment", message = msg });
        }
        if (comment.Length > 2000)
            throw new BusinessException("VALIDATION", 422, new { field = "comment", message = "Nội dung ý kiến không được vượt quá 2000 ký tự." });
        if (action == "revision")
        {
            if (string.IsNullOrWhiteSpace(revisionDetail))
                throw new BusinessException("REVISION_DETAIL_REQUIRED", 422, new
                {
                    field = "revisionDetail",
                    message = "Vui lòng nhập rõ nội dung cần chỉnh sửa bắt buộc (SYS-PAY-05, A7.1).",
                });
            if (revisionDetail.Length > 2000)
                throw new BusinessException("VALIDATION", 422, new { field = "revisionDetail", message = "Nội dung cần chỉnh sửa không được vượt quá 2000 ký tự." });
        }

        var receipt = await repository.IdempotentAsync(actor, $"payments:{code}:decision", key,
            new { request.RoundId, request.StepId, request.BaseVersion, Action = action, Comment = comment, RevisionDetail = action == "revision" ? revisionDetail : null },
            async () =>
            {
                var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
                var s = record.Statement;
                var source = await repository.SourceAsync(s.ContractId, s.BillingPeriod, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
                var lifecycle = await repository.LifecycleAsync(s.StatementId, true, ct);

                // E4.3: Statement must still be Submitted
                if (s.Status != PaymentStatus.Submitted)
                    throw new BusinessException("PAYMENT_NOT_SUBMITTED", 409, new
                    {
                        message = "Bảng thanh toán không còn ở trạng thái Trình duyệt. Vui lòng tải lại kết quả mới nhất.",
                    });

                var round = lifecycle.Rounds.SingleOrDefault(r => r.RoundId == request.RoundId);
                if (round is null)
                    throw new BusinessException("NOT_FOUND", 404, new { message = "Không tìm thấy lượt phê duyệt." });
                if (round.Result != ApprovalResult.Running)
                    throw new BusinessException("STEP_ALREADY_PROCESSED", 409, new
                    {
                        message = "Lượt phê duyệt này đã kết thúc trước đó. Vui lòng tải lại kết quả hiện tại.",
                    });

                // E8.2: Version match check
                if (s.Version != request.BaseVersion || round.RecordVersion != s.Version)
                    throw new BusinessException("VERSION_MISMATCH", 409, new
                    {
                        message = "Số liệu bảng thanh toán không còn khớp phiên bản đã trình (E8.2). Vui lòng tải lại trang.",
                    });

                var steps = lifecycle.Steps.Where(st => st.RoundId == round.RoundId).OrderBy(st => st.StepOrder).ToArray();
                var step = steps.SingleOrDefault(st => st.StepId == request.StepId)
                    ?? throw new BusinessException("NOT_FOUND", 404, new { message = "Không tìm thấy bước phê duyệt." });

                // E9.1 / E4.3: Already processed concurrently
                if (step.StepStatus == ApprovalStepStatus.Completed || step.Decision is not null)
                    throw new BusinessException("STEP_ALREADY_PROCESSED", 409, new
                    {
                        message = "Bước duyệt này đã được xử lý trước đó. Hệ thống hiển thị kết quả hiện tại.",
                    });
                if (step.StepStatus == ApprovalStepStatus.Skipped)
                    throw new BusinessException("STEP_ALREADY_PROCESSED", 409, new
                    {
                        message = "Bước duyệt này đã dừng xử lý.",
                    });

                // E4.2 (APR-02): Out-of-order step check before assignee check when prior step not completed
                var priorIncomplete = steps.FirstOrDefault(st => st.StepOrder < step.StepOrder
                    && (st.StepStatus != ApprovalStepStatus.Completed || st.Decision != ApprovalDecision.Approve));
                if (priorIncomplete is not null)
                    throw new BusinessException("STEP_OUT_OF_ORDER", 409, new
                    {
                        message = $"Bước {priorIncomplete.StepOrder} ({priorIncomplete.StepName}) chưa được duyệt nên không thể duyệt vượt bước (APR-02).",
                    });

                // E4.1 (APR-01): Must be exact assigned user of the current step
                if (step.AssigneeId is null || step.AssigneeId != actor.Id
                    || (step.StepOrder == 1 ? actor.Role is not ("Accountant" or "AccountingManager") : actor.Role is not ("BoardMember" or "BoardChair")))
                {
                    throw new BusinessException("NOT_ASSIGNEE", 403, new
                    {
                        message = "Bạn không phải người được phân công ở bước phê duyệt hiện tại (APR-01).",
                    });
                }

                if (step.AssigneeId == s.CreatedBy || step.AssigneeId == round.SubmittedBy)
                {
                    throw new BusinessException("NOT_ASSIGNEE", 403, new
                    {
                        message = "Người lập hoặc trình bảng thanh toán không được phê duyệt chính bảng đó (SYS-PAY-16, E6.4).",
                    });
                }

                // E8.3: Pending change/cancellation request pauses all step decisions until resolved
                if (lifecycle.PendingChangeRequest is { } pendingReq)
                {
                    var reqLabel = pendingReq.RequestType == ChangeRequestType.Cancellation ? "yêu cầu hủy" : "yêu cầu chỉnh sửa";
                    throw new BusinessException("CHANGE_REQUEST_PENDING", 409, new
                    {
                        message = $"Bảng thanh toán đang có {reqLabel} chờ Giám đốc duyệt (E8.3). Tạm dừng xử lý bước phê duyệt cho đến khi yêu cầu được giải quyết.",
                    });
                }

                // A5 & E9.2: Source data / reconciliation check blocks "approve" (while allowing "revision" / "reject")
                var sourceChange = PaymentService.SourceChange(record, source);
                var reconciliationView = PaymentService.BuildReconciliationSummary(lifecycle.Reconciliation, lifecycle.VolumeConfirmedByName, sourceChange);
                if (action == "approve")
                {
                    if (sourceChange is not null)
                        throw new BusinessException(sourceChange.PeriodUnlocked ? "PERIOD_UNLOCKED" : "PAYMENT_SOURCE_CHANGED", 409, new
                        {
                            message = $"{sourceChange.Message} Không thể chọn Duyệt khi dữ liệu nguồn đã thay đổi; vui lòng chọn Yêu cầu chỉnh sửa để Kế toán cập nhật và đối soát lại (A5, E9.2).",
                        });
                    if (!reconciliationView.IsValid)
                        throw new BusinessException("RECONCILIATION_INVALID", 409, new
                        {
                            message = "Kết quả đối soát sản lượng, đơn giá hoặc xác nhận của khách hàng không còn hiệu lực. Không thể phê duyệt bảng này.",
                        });
                    var failedChecks = PaymentService.Checks(record, source).Where(c => !c.Passed).ToList();
                    if (failedChecks.Count > 0)
                        throw new BusinessException("PAYMENT_CHECK_FAILED", 409, new
                        {
                            message = failedChecks[0].Message,
                            checks = failedChecks,
                        });
                }

                // Run transition through shared WorkflowEngine
                var wfState = new WorkflowState(
                    "in-progress",
                    steps.Select(st => new WorkflowTask(
                        st.StepId,
                        st.StepOrder,
                        st.AssigneeId,
                        st.StepStatus switch
                        {
                            ApprovalStepStatus.Completed => "done",
                            ApprovalStepStatus.Pending or ApprovalStepStatus.Reviewing => "reviewing",
                            _ => st.AssigneeId is null ? "unassigned" : "waiting",
                        },
                        st.Decision switch
                        {
                            ApprovalDecision.Approve => "approve",
                            ApprovalDecision.RequestRevision => "revision",
                            ApprovalDecision.Reject => "reject",
                            _ => null,
                        },
                        RequiresHandoff: false)).ToArray());

                WorkflowState nextState;
                try
                {
                    nextState = workflow.Apply(wfState, step.StepId, actor.Id, action);
                }
                catch (UnauthorizedAccessException)
                {
                    throw new BusinessException("NOT_ASSIGNEE", 403, new
                    {
                        message = "Bạn không phải người được phân công ở bước phê duyệt hiện tại (APR-01).",
                    });
                }
                catch (InvalidOperationException ex)
                {
                    throw new BusinessException(ex.Message == "STEP_DONE" ? "STEP_ALREADY_PROCESSED" : "STEP_OUT_OF_ORDER", 409, new
                    {
                        message = ex.Message == "STEP_DONE"
                            ? "Bước duyệt này đã được xử lý trước đó."
                            : "Bước duyệt chưa sẵn sàng hoặc chưa hoàn tất bước đứng trước (APR-02).",
                    });
                }

                var now = Now;
                var storedComment = action == "revision" ? EncodeRevisionComment(revisionDetail, comment) : comment;
                var beforeStatus = s.Status;

                step.StepStatus = ApprovalStepStatus.Completed;
                step.Decision = action switch
                {
                    "approve" => ApprovalDecision.Approve,
                    "revision" => ApprovalDecision.RequestRevision,
                    _ => ApprovalDecision.Reject,
                };
                step.Comment = storedComment;
                step.DecidedBy = actor.Id;
                step.DecidedAt = now;
                step.AcceptedAt ??= now;

                // Save step decision first so guard_approval_history sees step 1 Completed+Approve while round is Running
                await repository.SaveAsync(ct);

                foreach (var other in steps.Where(st => st.StepId != step.StepId && st.Decision is null))
                {
                    var task = nextState.Tasks.Single(t => t.Id == other.StepId);
                    other.StepStatus = task.State switch
                    {
                        "stopped" => ApprovalStepStatus.Skipped,
                        "reviewing" => ApprovalStepStatus.Pending,
                        _ => ApprovalStepStatus.NotStarted,
                    };
                }
                await repository.SaveAsync(ct);

                string outcomeCode;
                if (nextState.Result == "in-progress")
                {
                    // A10: Step 1 approved -> statement stays Submitted, Step 2 awaits Board manager assignment (SYS-PAY-16)
                    outcomeCode = "step1-approved";
                    var boardManager = await repository.ActiveDepartmentManagerAsync("BGD", ct);
                    if (boardManager is not null)
                    {
                        repository.NotifyStatement(
                            boardManager.Id,
                            s.StatementId,
                            NotificationKinds.AssignmentRequired(Step2Name, s.Code),
                            now,
                            $"payments:decide:{step.StepId:N}:step2-assign");
                    }
                    repository.NotifyStatement(
                        round.SubmittedBy,
                        s.StatementId,
                        NotificationKinds.Decision(s.Code, "step1-approved", $"Bước {Step1Name} đã được duyệt. Bảng chuyển sang chờ Giám đốc phân công bước {Step2Name} (SYS-PAY-05, A10)."),
                        now,
                        $"payments:decide:{step.StepId:N}:step1-approved-submitter");
                    repository.AddHistory(
                        s.StatementId,
                        actor.Id,
                        "PAYMENT_STEP_APPROVED",
                        beforeStatus,
                        PaymentStatus.Submitted,
                        note: comment,
                        valueAfter: JsonSerializer.Serialize(new { roundId = round.RoundId, stepId = step.StepId, stepOrder = step.StepOrder, stepName = step.StepName }, Json));
                }
                else if (nextState.Result == "completed")
                {
                    // Step 2 (final) approved -> round Completed, statement Approved, internal notification ONLY to submitting accountant
                    outcomeCode = "approved";
                    round.Result = ApprovalResult.Completed;
                    round.EndedAt = now;
                    s.Status = PaymentStatus.Approved;

                    repository.NotifyStatement(
                        round.SubmittedBy,
                        s.StatementId,
                        NotificationKinds.Decision(s.Code, "approved", $"Đã hoàn tất phê duyệt lượt #{round.RoundNo}. Vui lòng chuyển sang Gửi ký điện tử (SYS-PAY-07)."),
                        now,
                        $"payments:decide:{step.StepId:N}:approved");
                    repository.AddHistory(
                        s.StatementId,
                        actor.Id,
                        "PAYMENT_APPROVED",
                        beforeStatus,
                        PaymentStatus.Approved,
                        note: comment,
                        valueAfter: JsonSerializer.Serialize(new { roundId = round.RoundId, stepId = step.StepId, roundNo = round.RoundNo }, Json));
                }
                else if (nextState.Result == "revision")
                {
                    // A7.1: Request revision -> round RevisionRequested, statement Revision, notify submitter (+ step 1 reviewer if decided at step 2)
                    outcomeCode = "revision";
                    round.Result = ApprovalResult.RevisionRequested;
                    round.EndedAt = now;
                    round.EndReason = "RevisionRequested";
                    s.Status = PaymentStatus.Revision;

                    var recipients = new HashSet<Guid> { round.SubmittedBy, s.CreatedBy };
                    foreach (var prev in steps.Where(st => st.StepOrder < step.StepOrder && st.DecidedBy is not null))
                        recipients.Add(prev.DecidedBy!.Value);
                    recipients.Remove(actor.Id);

                    foreach (var recipientId in recipients)
                    {
                        repository.NotifyStatement(
                            recipientId,
                            s.StatementId,
                            NotificationKinds.Decision(s.Code, "revision-requested", $"{revisionDetail} — Lý do: {comment}"),
                            now,
                            $"payments:decide:{step.StepId:N}:revision:{recipientId:N}");
                    }
                    repository.AddHistory(
                        s.StatementId,
                        actor.Id,
                        "PAYMENT_REVISION_REQUESTED",
                        beforeStatus,
                        PaymentStatus.Revision,
                        note: storedComment,
                        valueAfter: JsonSerializer.Serialize(new { roundId = round.RoundId, stepId = step.StepId, revisionDetail, reason = comment }, Json));
                }
                else
                {
                    // A7.2: Reject -> round Rejected, statement Rejected permanently (APR-04)
                    outcomeCode = "rejected";
                    round.Result = ApprovalResult.Rejected;
                    round.EndedAt = now;
                    round.EndReason = "Rejected";
                    s.Status = PaymentStatus.Rejected;

                    var recipients = new HashSet<Guid> { round.SubmittedBy, s.CreatedBy };
                    foreach (var prev in steps.Where(st => st.StepOrder < step.StepOrder && st.DecidedBy is not null))
                        recipients.Add(prev.DecidedBy!.Value);
                    recipients.Remove(actor.Id);

                    foreach (var recipientId in recipients)
                    {
                        repository.NotifyStatement(
                            recipientId,
                            s.StatementId,
                            NotificationKinds.Decision(s.Code, "rejected", comment),
                            now,
                            $"payments:decide:{step.StepId:N}:rejected:{recipientId:N}");
                    }
                    repository.AddHistory(
                        s.StatementId,
                        actor.Id,
                        "PAYMENT_REJECTED",
                        beforeStatus,
                        PaymentStatus.Rejected,
                        note: comment,
                        valueAfter: JsonSerializer.Serialize(new { roundId = round.RoundId, stepId = step.StepId, reason = comment }, Json));
                }

                await repository.SaveAsync(ct);

                return new JsonObject
                {
                    ["code"] = s.Code,
                    ["roundId"] = round.RoundId.ToString(),
                    ["stepId"] = step.StepId.ToString(),
                    ["result"] = outcomeCode,
                    ["replayed"] = false,
                };
            }, ct);

        var detail = await payments.Get(code, ct, actor);
        return new PaymentDecisionOutcome(
            detail,
            Guid.Parse(receipt["roundId"]!.GetValue<string>()),
            Guid.Parse(receipt["stepId"]!.GetValue<string>()),
            receipt["result"]!.GetValue<string>(),
            receipt["replayed"]?.GetValue<bool>() == true);
    }

    internal static IReadOnlyList<PaymentIssue> EvaluateSubmitBlockers(
        Actor? actor,
        PaymentStatementRecord record,
        PaymentSource source,
        PaymentLifecycleData lifecycle,
        PaymentDepartmentManager? accountingManager,
        PaymentSourceChange? sourceChange)
    {
        var s = record.Statement;
        var blockers = new List<PaymentIssue>();

        if (actor is not null && (actor.Role != "Accountant" || actor.Id != s.CreatedBy))
            blockers.Add(new("NOT_STATEMENT_CREATOR", "Chỉ Nhân viên Kế toán lập bảng thanh toán mới có quyền trình duyệt (E3.1)."));

        if (s.Status == PaymentStatus.Rejected)
        {
            blockers.Add(new("PAYMENT_REJECTED_FINAL",
                "Bảng thanh toán đã bị từ chối nên kết thúc xử lý vĩnh viễn và không được trình lại (APR-04). Vui lòng lập bảng thanh toán mới nếu vẫn cần thu phí."));
            return blockers;
        }

        if (s.Status != PaymentStatus.Reconciled)
            blockers.Add(new("PAYMENT_INVALID_STATUS", "Bảng thanh toán phải ở trạng thái Đã đối soát mới được trình duyệt."));

        if (lifecycle.Rounds.Any(r => r.Result == ApprovalResult.Running))
            blockers.Add(new("PAYMENT_ALREADY_SUBMITTED", "Bảng thanh toán đang có một lượt phê duyệt chưa kết thúc."));

        if (lifecycle.PendingChangeRequest is { } pending)
        {
            var reqName = pending.RequestType == ChangeRequestType.Cancellation ? "yêu cầu hủy" : "yêu cầu chỉnh sửa";
            blockers.Add(new("CHANGE_REQUEST_PENDING", $"Bảng thanh toán đang có {reqName} chờ Giám đốc duyệt (E4.1)."));
        }

        if (sourceChange is { PeriodUnlocked: true })
            blockers.Add(new("PERIOD_UNLOCKED", sourceChange.Message));
        else if (sourceChange is not null)
            blockers.Add(new("PAYMENT_SOURCE_CHANGED", $"{sourceChange.Message} Vui lòng cập nhật và đối soát lại trước khi trình (E4.2)."));

        foreach (var check in PaymentService.Checks(record, source).Where(c => !c.Passed))
            blockers.Add(new($"CHECK_{check.Code}_FAILED", check.Message));

        var reconciliation = PaymentService.BuildReconciliationSummary(lifecycle.Reconciliation, lifecycle.VolumeConfirmedByName, sourceChange);
        if (!reconciliation.IsValid)
            blockers.Add(new("RECONCILIATION_INCOMPLETE",
                "Bảng thanh toán chưa hoàn tất đầy đủ 3 bước đối soát (sản lượng Phòng Khai thác, đơn giá bảng giá hiệu lực và xác nhận đồng ý của khách hàng) hoặc kết quả đối soát đã hết hiệu lực (E4.2)."));

        if (accountingManager is null)
            blockers.Add(new("NO_ACCOUNTING_MANAGER",
                "Hệ thống chưa có Kế toán trưởng đang hoạt động để nhận phân công bước Duyệt kế toán (E7.1). Bảng giữ trạng thái Đã đối soát."));

        return blockers;
    }

    internal static PaymentApprovalProgress BuildApprovalProgress(
        PaymentStatementRecord record,
        PaymentSource source,
        PaymentLifecycleData lifecycle,
        Actor? actor,
        PaymentDepartmentManager? accountingManager,
        PaymentDepartmentManager? boardManager,
        PaymentSourceChange? sourceChange)
    {
        var s = record.Statement;
        string? Name(Guid? id) => id is { } v ? lifecycle.UserNames.GetValueOrDefault(v) : null;

        var roundViews = lifecycle.Rounds
            .OrderByDescending(r => r.RoundNo)
            .Select(r =>
            {
                var rSteps = lifecycle.Steps.Where(st => st.RoundId == r.RoundId).OrderBy(st => st.StepOrder).ToArray();
                var snap = TryParseJson(r.RecordSnapshot);
                var note = snap is { ValueKind: JsonValueKind.Object } obj
                    && obj.TryGetProperty("submissionNote", out var n) && n.ValueKind == JsonValueKind.String
                    ? n.GetString()
                    : null;
                var stepViews = rSteps.Select((st, idx) =>
                {
                    var priorApproved = rSteps.Take(idx).All(p => p.StepStatus == ApprovalStepStatus.Completed && p.Decision == ApprovalDecision.Approve);
                    var state = ComputeStepDisplayState(r.Result, st, priorApproved);
                    var (revDetail, cleanComment) = DecodeComment(st.Decision, st.Comment);
                    return new PaymentApprovalStepView(
                        st.StepId,
                        st.StepOrder,
                        st.StepName,
                        state,
                        st.AssigneeId,
                        Name(st.AssigneeId),
                        Name(st.AssignedBy),
                        st.AssignedAt,
                        st.Decision?.ToString(),
                        cleanComment,
                        revDetail,
                        st.DecidedAt);
                }).ToList();

                return new PaymentApprovalRoundView(
                    r.RoundId,
                    r.RoundNo,
                    r.RecordVersion,
                    r.Result.ToString(),
                    r.SubmittedBy,
                    Name(r.SubmittedBy) ?? record.CreatedByName,
                    r.SubmittedAt,
                    note,
                    r.EndedAt,
                    r.EndReason,
                    snap,
                    stepViews);
            }).ToList();

        var runningRound = roundViews.FirstOrDefault(r => r.Result == nameof(ApprovalResult.Running));
        var activeStep = runningRound?.Steps.FirstOrDefault(st => st.State is "WaitingAssignment" or "InProgress");

        var submitBlockers = s.Status is PaymentStatus.Reconciled or PaymentStatus.Rejected
            ? EvaluateSubmitBlockers(actor, record, source, lifecycle, accountingManager, sourceChange)
            : [];
        var canSubmit = actor is not null && s.Status == PaymentStatus.Reconciled && submitBlockers.Count == 0;

        var decisionWarnings = new List<PaymentIssue>();
        if (s.Status == PaymentStatus.Submitted)
        {
            if (lifecycle.PendingChangeRequest is { } pending)
            {
                var reqLabel = pending.RequestType == ChangeRequestType.Cancellation ? "yêu cầu hủy" : "yêu cầu chỉnh sửa";
                decisionWarnings.Add(new("CHANGE_REQUEST_PENDING",
                    $"Bảng thanh toán đang có {reqLabel} chờ Giám đốc duyệt (E8.3). Đã tạm dừng xử lý bước phê duyệt."));
            }
            if (sourceChange is not null)
            {
                decisionWarnings.Add(new(sourceChange.PeriodUnlocked ? "PERIOD_UNLOCKED" : "PAYMENT_SOURCE_CHANGED",
                    $"{sourceChange.Message} Đã khóa nút Duyệt; người duyệt có thể chọn Yêu cầu chỉnh sửa để trả về Kế toán đối soát lại (A5, E9.2)."));
            }
        }

        var isCurrentAssignee = actor is not null
            && s.Status == PaymentStatus.Submitted
            && runningRound is not null
            && activeStep is { State: "InProgress" }
            && activeStep.AssigneeId == actor.Id
            && actor.Id != s.CreatedBy
            && actor.Id != runningRound.SubmittedById
            && (activeStep.Order == 1 ? actor.Role is "Accountant" or "AccountingManager" : actor.Role is "BoardMember" or "BoardChair");

        var canDecide = isCurrentAssignee && lifecycle.PendingChangeRequest is null;
        var canApprove = canDecide && sourceChange is null;
        var canAssign = actor is not null && s.Status == PaymentStatus.Submitted
            && activeStep is { State: "WaitingAssignment" }
            && (PaymentApprovalRoute.Department(runningRound?.Snapshot, activeStep.Order, activeStep.Name) switch
            {
                "KTOAN" => actor.Role == "AccountingManager" && accountingManager?.Id == actor.Id,
                "BGD" => actor.Role == "BoardChair" && boardManager?.Id == actor.Id,
                _ => false
            });

        return new PaymentApprovalProgress(
            canSubmit,
            canDecide,
            canApprove,
            runningRound?.Id,
            activeStep?.Id,
            activeStep?.Order,
            activeStep?.Name,
            submitBlockers,
            decisionWarnings,
            roundViews,
            canAssign);
    }

    private static string ComputeStepDisplayState(ApprovalResult roundResult, ApprovalStep step, bool priorApproved)
    {
        if (step.StepStatus == ApprovalStepStatus.Completed)
        {
            return step.Decision switch
            {
                ApprovalDecision.Approve => "Approved",
                ApprovalDecision.RequestRevision => "RevisionRequested",
                ApprovalDecision.Reject => "Rejected",
                _ => "Completed",
            };
        }

        if (step.StepStatus == ApprovalStepStatus.Skipped || roundResult != ApprovalResult.Running)
            return "Skipped";

        if (step.StepStatus is ApprovalStepStatus.Pending or ApprovalStepStatus.Reviewing)
            return "InProgress";

        return priorApproved && step.AssigneeId is null ? "WaitingAssignment" : "NotDue";
    }

    internal static string EncodeRevisionComment(string revisionDetail, string reason) =>
        $"{RevisionMarker}{revisionDetail.Trim()}{ReasonMarker}{reason.Trim()}";

    internal static (string? RevisionDetail, string? Comment) DecodeComment(ApprovalDecision? decision, string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return (null, raw);
        if (decision == ApprovalDecision.RequestRevision && raw.StartsWith(RevisionMarker, StringComparison.Ordinal))
        {
            var idx = raw.IndexOf(ReasonMarker, StringComparison.Ordinal);
            if (idx > RevisionMarker.Length)
            {
                var detail = raw[RevisionMarker.Length..idx].Trim();
                var reason = raw[(idx + ReasonMarker.Length)..].Trim();
                return (detail, reason);
            }
        }
        return (null, raw);
    }

    private static string BuildSubmissionSnapshot(
        PaymentStatementRecord record,
        PaymentSource source,
        Reconciliation? reconciliation,
        string? note,
        int roundNo)
    {
        var s = record.Statement;
        var payload = new
        {
            statementId = s.StatementId,
            code = s.Code,
            contractId = s.ContractId,
            contractCode = record.ContractCode,
            billingPeriod = s.BillingPeriod,
            version = s.Version,
            roundNo,
            submissionNote = note,
            priceList = new
            {
                priceListId = s.PriceListId,
                code = record.PriceListCode,
                versionNo = record.PriceListVersionNo,
                effectiveFrom = record.PriceListFrom,
            },
            volume = new
            {
                volumePeriodId = s.VolumePeriodId,
                volumePeriodVersionId = s.VolumePeriodVersionId,
                volumeRevision = s.VolumeRevision,
                lockedBy = source.Period?.LockedByName,
                lockedAt = source.Period?.LockedAt,
            },
            customer = new
            {
                name = s.CustomerNameSnapshot,
                taxCode = s.TaxCodeSnapshot,
                address = s.AddressSnapshot,
                representative = s.RepresentativeSnapshot,
            },
            reconciliation = reconciliation is null ? null : new
            {
                reconciliation.ReconciliationId,
                reconciliation.VolumeConfirmedBy,
                reconciliation.VolumeConfirmedAt,
                reconciliation.PriceConfirmedAt,
                customerResult = reconciliation.CustomerResult?.ToString(),
                reconciliation.CustomerFeedback,
                reconciliation.CompletedAt,
            },
            subtotal = s.Subtotal,
            taxAmount = s.TaxAmount,
            totalAmount = s.TotalAmount,
            lines = record.Lines.Select(l => new
            {
                lineId = l.Line.LineId,
                volumeLineId = l.Line.VolumeLineId,
                priceListLineId = l.Line.PriceListLineId,
                serviceName = l.ServiceName,
                areaCode = l.AreaCode,
                unit = l.Unit,
                quantity = l.Line.Quantity,
                unitPrice = l.Line.UnitPrice,
                taxRate = l.TaxRate,
                amount = l.Line.Amount,
                isMandatory = l.Line.IsMandatory,
            }).ToList(),
            workflow = new
            {
                version = 1,
                stages = new[] { Step1Name, Step2Name },
            },
        };
        return JsonSerializer.Serialize(payload, Json);
    }

    private static JsonElement? TryParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.Clone(); }
        catch { return null; }
    }
}
