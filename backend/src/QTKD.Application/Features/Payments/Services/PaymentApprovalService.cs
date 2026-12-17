using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Workflows;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;

namespace QTKD.Application.Features.Payments;

/// <summary>SYS-PAY-04 (Trình duyệt bảng thanh toán) & SYS-PAY-05 (Duyệt bảng thanh toán). SYS-PAY-16 (Phân công) được tích hợp qua ApprovalStep (NotStarted -> Pending).</summary>
public sealed class PaymentApprovalService(
    IPaymentRepository repository,
    PaymentService payments,
    WorkflowEngine workflow,
    TimeProvider clock)
{
    public const string AccountingReviewStepName = PaymentApprovalRoute.AccountingReviewStepName;
    public const string BoardSignApprovalStepName = PaymentApprovalRoute.BoardSignApprovalStepName;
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

    internal static bool IsEligibleCreator(Actor actor, PaymentStatement statement) =>
        actor.Role is nameof(UserRole.Accountant) or nameof(UserRole.AccountingManager)
        && actor.Id == statement.CreatedBy;

    internal sealed record ResolvedRouteStage(
        int Order,
        string Type,
        string Name,
        string Department,
        UserRole? Role,
        bool RequiresSignature,
        string Mode,
        string TargetRoleLabel,
        Guid? DirectAssigneeId,
        string? RecipientName,
        bool Ready);

    internal sealed record ResolvedRoutePlan(
        bool HasAccountingStep,
        string RouteKey,
        string RouteType,
        decimal ContractValue,
        UserRole FinalSignerRole,
        PaymentBoardApprover? FirstBoardApprover,
        IReadOnlyList<ResolvedRouteStage> Stages,
        IReadOnlyList<PaymentSubmitRouteStep> Steps,
        IReadOnlyList<PaymentIssue> RouteBlockers);

    internal static ResolvedRoutePlan ResolveRoutePlan(
        PaymentStatement statement,
        decimal contractValue,
        PaymentDepartmentManager? accountingManager,
        bool hasAccountingReviewer,
        PaymentBoardApprover? deputyApprover,
        PaymentBoardApprover? chairApprover = null)
    {
        var hasAccounting = PaymentApprovalRoute.HasAccountingReviewStep(statement.CreatedByRole);
        var boardStages = BoardApprovalPolicy.ResolveStages(contractValue);
        var routeKey = PaymentApprovalRoute.RouteKeyFor(statement.CreatedByRole, contractValue);
        var routeBlockers = new List<PaymentIssue>();
        var stages = new List<ResolvedRouteStage>();

        if (hasAccounting)
        {
            var step1Ready = accountingManager is not null && hasAccountingReviewer;
            if (accountingManager is null)
            {
                routeBlockers.Add(new("NO_ACCOUNTING_MANAGER",
                    $"Hệ thống chưa có Kế toán trưởng đang hoạt động để nhận phân công bước {AccountingReviewStepName} (E7.1). Bảng giữ trạng thái Đã đối soát."));
            }
            else if (!hasAccountingReviewer)
            {
                routeBlockers.Add(new("NO_ACCOUNTING_REVIEWER",
                    $"Hệ thống chưa có nhân sự Phòng Kế toán đủ điều kiện (khác người lập và có quyền duyệt) để xử lý bước {AccountingReviewStepName} (E7.1). Bảng giữ trạng thái Đã đối soát."));
            }

            stages.Add(new ResolvedRouteStage(
                1,
                PaymentApprovalRoute.AccountingReviewType,
                AccountingReviewStepName,
                "KTOAN",
                null,
                false,
                "AssignByManager",
                "Kế toán trưởng (TP_KTOAN)",
                null,
                accountingManager?.Name,
                step1Ready));
        }

        foreach (var boardStage in boardStages)
        {
            var order = stages.Count + 1;
            var approver = boardStage.Role == UserRole.BoardChair ? chairApprover : deputyApprover;
            var stepName = PaymentApprovalRoute.BoardStepName(boardStage.Role, boardStage.RequiresSignature);
            var stepType = boardStage.RequiresSignature
                ? PaymentApprovalRoute.BoardSignApprovalType
                : PaymentApprovalRoute.BoardReviewType;
            var roleLabel = BoardApprovalPolicy.RoleLabel(boardStage.Role);
            var ready = approver is not null;

            // AC-09: Block submission when the first step itself has no eligible active approver.
            if (!hasAccounting && order == 1 && !ready)
            {
                routeBlockers.Add(new("NO_BOARD_APPROVER",
                    $"Hệ thống chưa có {roleLabel} đang hoạt động và đủ quyền để tiếp nhận bước {stepName} (E7.1). Bảng giữ trạng thái Đã đối soát."));
            }

            stages.Add(new ResolvedRouteStage(
                order,
                stepType,
                stepName,
                "BGD",
                boardStage.Role,
                boardStage.RequiresSignature,
                "DirectByValue",
                roleLabel,
                approver?.Id,
                approver?.Name,
                ready));
        }

        var stepViews = stages.Select(st => new PaymentSubmitRouteStep(
            st.Order,
            st.Name,
            st.Department,
            st.Mode,
            st.TargetRoleLabel,
            st.RecipientName,
            st.Ready,
            st.RequiresSignature,
            st.Type)).ToArray();

        var routeType = stages.Count switch
        {
            1 => "one-step",
            2 => "two-step",
            _ => "three-step",
        };
        var finalSignerRole = boardStages[^1].Role;
        return new ResolvedRoutePlan(
            hasAccounting,
            routeKey,
            routeType,
            contractValue,
            finalSignerRole,
            deputyApprover,
            stages,
            stepViews,
            routeBlockers);
    }

    public async Task<PaymentSubmitPreview> SubmitPreview(Actor actor, string code, CancellationToken ct)
    {
        var record = await repository.FindAsync(code, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var s = record.Statement;
        if (!IsEligibleCreator(actor, s))
            throw new BusinessException("NOT_STATEMENT_CREATOR", 403, new
            {
                message = "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền xem trước và trình duyệt.",
            });

        var source = await repository.SourceAsync(s.ContractId, s.BillingPeriod, false, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var lifecycle = await repository.LifecycleAsync(s.StatementId, false, ct);
        var hasAccounting = PaymentApprovalRoute.HasAccountingReviewStep(s.CreatedByRole);
        var accountingManager = hasAccounting ? await repository.ActiveDepartmentManagerAsync("KTOAN", ct) : null;
        var hasAccountingReviewer = !hasAccounting || await repository.HasEligibleAccountingReviewerAsync(s.CreatedBy, actor.Id, ct);
        var boardStages = BoardApprovalPolicy.ResolveStages(source.Contract.ContractValue);
        var deputyApprover = await repository.ActiveBoardApproverAsync(UserRole.BoardMember, s.CreatedBy, actor.Id, ct);
        var chairApprover = boardStages.Any(st => st.Role == UserRole.BoardChair)
            ? await repository.ActiveBoardApproverAsync(UserRole.BoardChair, s.CreatedBy, actor.Id, ct)
            : null;
        var sourceChange = PaymentService.SourceChange(record, source);

        var routePlan = ResolveRoutePlan(s, source.Contract.ContractValue, accountingManager, hasAccountingReviewer, deputyApprover, chairApprover);
        var blockers = EvaluateSubmitBlockers(actor, record, source, lifecycle, routePlan, sourceChange);
        var nextRoundNo = lifecycle.Rounds.Select(r => r.RoundNo).DefaultIfEmpty(0).Max() + 1;
        var finalSignerName = routePlan.FinalSignerRole == UserRole.BoardChair ? chairApprover?.Name : deputyApprover?.Name;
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
            finalSignerName,
            blockers,
            routePlan.RouteType,
            routePlan.ContractValue,
            routePlan.FinalSignerRole.ToString(),
            finalSignerName,
            routePlan.Steps,
            routePlan.RouteKey);
    }

    public async Task<PaymentSubmitOutcome> Submit(Actor actor, string code, PaymentSubmitRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var key = RequireIdempotencyKey(idempotencyKey);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 2000 })
            throw new BusinessException("VALIDATION", 422, new { field = "note", message = "Ghi chú trình không được vượt quá 2000 ký tự." });

        string? expectedRouteKey = null;
        if (!string.IsNullOrWhiteSpace(request.ExpectedRouteKey))
        {
            var trimmedRouteKey = request.ExpectedRouteKey.Trim();
            if (!PaymentApprovalRoute.ValidRouteKeys.Contains(trimmedRouteKey))
            {
                throw new BusinessException("VALIDATION", 422, new
                {
                    field = "expectedRouteKey",
                    message = "Mã tuyến duyệt dự kiến không hợp lệ.",
                });
            }
            expectedRouteKey = trimmedRouteKey;
        }

        UserRole? expectedTargetBoardRole = null;
        if (!string.IsNullOrWhiteSpace(request.ExpectedTargetBoardRole))
        {
            if (!Enum.TryParse<UserRole>(request.ExpectedTargetBoardRole.Trim(), ignoreCase: true, out var parsedExpected)
                || parsedExpected is not (UserRole.BoardMember or UserRole.BoardChair))
            {
                throw new BusinessException("VALIDATION", 422, new
                {
                    field = "expectedTargetBoardRole",
                    message = "Vai trò Ban Giám đốc dự kiến không hợp lệ.",
                });
            }
            expectedTargetBoardRole = parsedExpected;
        }

        var receipt = await repository.IdempotentAsync(
            actor,
            $"payments:{code}:submit",
            key,
            new
            {
                request.BaseVersion,
                Note = note,
                ExpectedRouteKey = expectedRouteKey,
                ExpectedTargetBoardRole = expectedTargetBoardRole?.ToString(),
            },
            async () =>
        {
            var record = await repository.FindAsync(code, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var s = record.Statement;
            var source = await repository.SourceAsync(s.ContractId, s.BillingPeriod, true, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var lifecycle = await repository.LifecycleAsync(s.StatementId, true, ct);

            // E3.1: Must be statement creator (Accountant or AccountingManager)
            if (!IsEligibleCreator(actor, s))
                throw new BusinessException("NOT_STATEMENT_CREATOR", 403, new
                {
                    message = "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền trình duyệt.",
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

            var hasAccounting = PaymentApprovalRoute.HasAccountingReviewStep(s.CreatedByRole);
            var accountingManager = hasAccounting ? await repository.ActiveDepartmentManagerAsync("KTOAN", ct) : null;
            var hasAccountingReviewer = !hasAccounting || await repository.HasEligibleAccountingReviewerAsync(s.CreatedBy, actor.Id, ct);
            var deputyApprover = !hasAccounting
                ? await repository.ActiveBoardApproverAsync(UserRole.BoardMember, s.CreatedBy, actor.Id, ct)
                : null;
            var routePlan = ResolveRoutePlan(s, source.Contract.ContractValue, accountingManager, hasAccountingReviewer, deputyApprover);

            if (expectedRouteKey is not null && !string.Equals(expectedRouteKey, routePlan.RouteKey, StringComparison.Ordinal))
            {
                throw new BusinessException("ROUTE_CHANGED", 409, new
                {
                    message = "Giá trị hợp đồng đã thay đổi dẫn đến thay đổi tuyến phê duyệt Ban Giám đốc. Vui lòng tải lại xem trước tuyến duyệt trước khi xác nhận trình.",
                    expectedRouteKey,
                    actualRouteKey = routePlan.RouteKey,
                });
            }
            if (expectedTargetBoardRole is { } expectedRole && expectedRole != routePlan.FinalSignerRole)
            {
                throw new BusinessException("ROUTE_CHANGED", 409, new
                {
                    message = $"Giá trị hợp đồng đã thay đổi dẫn đến thay đổi thẩm quyền ký duyệt ({BoardApprovalPolicy.RoleLabel(expectedRole)} → {BoardApprovalPolicy.RoleLabel(routePlan.FinalSignerRole)}). Vui lòng tải lại xem trước tuyến duyệt trước khi xác nhận trình.",
                    expectedTargetBoardRole = expectedRole.ToString(),
                    actualTargetBoardRole = routePlan.FinalSignerRole.ToString(),
                });
            }

            var sourceChange = PaymentService.SourceChange(record, source);
            var blockers = EvaluateSubmitBlockers(actor, record, source, lifecycle, routePlan, sourceChange);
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
            var snapshot = BuildSubmissionSnapshot(record, source, lifecycle.Reconciliation, note, nextRoundNo, routePlan);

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

            var steps = routePlan.Stages.Select(st =>
            {
                var assignDirectFirstStep = !routePlan.HasAccountingStep && st.Order == 1;
                return new ApprovalStep
                {
                    StepId = Guid.NewGuid(),
                    RoundId = roundId,
                    StepOrder = st.Order,
                    StepName = st.Name,
                    StepStatus = assignDirectFirstStep ? ApprovalStepStatus.Pending : ApprovalStepStatus.NotStarted,
                    AssigneeId = assignDirectFirstStep ? routePlan.FirstBoardApprover!.Id : null,
                    AssignedBy = null,
                    AssignedAt = assignDirectFirstStep ? now : null,
                };
            }).ToArray();

            var beforeStatus = s.Status;
            s.Status = PaymentStatus.Submitted;
            s.SubmissionNote = note;

            repository.AddApprovalRound(round, steps);
            if (!routePlan.HasAccountingStep)
            {
                var firstStepName = steps[0].StepName;
                repository.NotifyStatement(
                    routePlan.FirstBoardApprover!.Id,
                    s.StatementId,
                    NotificationKinds.Decision(s.Code, "under-review",
                        $"Bảng thanh toán {s.Code} do Kế toán trưởng trình duyệt chuyển thẳng bước {firstStepName} tới bạn."),
                    now,
                    $"payments:submit:{roundId:N}:step1-board");
            }
            else
            {
                repository.NotifyStatement(
                    accountingManager!.Id,
                    s.StatementId,
                    NotificationKinds.AssignmentRequired(AccountingReviewStepName, s.Code),
                    now,
                    $"payments:submit:{roundId:N}:step1-assign");
            }
            repository.AddHistory(
                s.StatementId,
                actor.Id,
                nextRoundNo > 1 ? "PAYMENT_RESUBMITTED" : "PAYMENT_SUBMITTED",
                beforeStatus,
                PaymentStatus.Submitted,
                note: note ?? $"Lượt duyệt #{nextRoundNo}",
                valueAfter: JsonSerializer.Serialize(new
                {
                    roundId,
                    roundNo = nextRoundNo,
                    version = s.Version,
                    routeKey = routePlan.RouteKey,
                    routeType = routePlan.RouteType,
                    stepCount = routePlan.Stages.Count,
                    targetBoardRole = routePlan.FinalSignerRole.ToString(),
                    contractValue = routePlan.ContractValue,
                    note,
                }, Json));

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

        var canvas = request.SignatureCanvas is null ? null : SigningValidator.Canvas(request.SignatureCanvas);
        object fingerprint = canvas is null
            ? new { request.RoundId, request.StepId, request.BaseVersion, Action = action, Comment = comment, RevisionDetail = action == "revision" ? revisionDetail : null }
            : new { request.RoundId, request.StepId, request.BaseVersion, Action = action, Comment = comment, Canvas = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(canvas))) };
        var receipt = await repository.IdempotentAsync(actor, $"payments:{code}:decision", key, fingerprint,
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

                // E4.1 (APR-01) & AC-05/AC-08: Must be exact assigned user with valid role for the step type (and snapshot target Board role for v2/v3 rounds)
                var wfVersion = PaymentApprovalRoute.WorkflowVersion(round.RecordSnapshot);
                var currentStage = PaymentApprovalRoute.ResolveStage(round.RecordSnapshot, step.StepOrder, step.StepName);
                if (step.AssigneeId is null || step.AssigneeId != actor.Id
                    || !PaymentApprovalRoute.IsAllowedRole(currentStage, wfVersion, actor.Role))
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

                var requiresSignature = action == "approve" && wfVersion >= PaymentApprovalRoute.CurrentWorkflowVersion &&
                    currentStage is { Type: PaymentApprovalRoute.BoardSignApprovalType, RequiresSignature: true };
                if (requiresSignature && canvas is null)
                    throw new BusinessException("PAYMENT_BOARD_SIGNATURE_REQUIRED", 409,
                        new { message = "Hãy ký đại diện công ty để hoàn tất bước duyệt này." });
                if (!requiresSignature && canvas is not null)
                    throw new BusinessException("PAYMENT_BOARD_SIGNATURE_UNEXPECTED", 422,
                        new { message = "Bước này không nhận chữ ký đại diện công ty." });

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

                // For v2/v3 rounds advancing into an unassigned next step, resolve and validate the snapshot target Board approver BEFORE saving current step Completed so the statement never gets stuck.
                ApprovalStep? nextBoardStep = null;
                PaymentRouteStageMetadata? nextBoardStage = null;
                PaymentBoardApprover? directBoardApprover = null;
                if (nextState.Result == "in-progress" && wfVersion >= PaymentApprovalRoute.DirectBoardRoutingMinVersion)
                {
                    var candidateNext = steps.FirstOrDefault(st => st.StepOrder > step.StepOrder && st.Decision is null);
                    if (candidateNext is not null && candidateNext.AssigneeId is null)
                    {
                        var resolvedNext = PaymentApprovalRoute.ResolveStage(round.RecordSnapshot, candidateNext.StepOrder, candidateNext.StepName);
                        if (resolvedNext is null)
                        {
                            throw new BusinessException("INVALID_WORKFLOW_SNAPSHOT", 409, new
                            {
                                message = "Snapshot tuyến duyệt của lượt hiện tại thiếu thông tin bước tiếp theo hợp lệ. Không thể tự động chuyển bước.",
                            });
                        }

                        if (resolvedNext.Department == "BGD")
                        {
                            var targetRole = resolvedNext.Role!.Value;
                            directBoardApprover = await repository.ActiveBoardApproverAsync(targetRole, s.CreatedBy, round.SubmittedBy, ct);
                            if (directBoardApprover is null)
                            {
                                var roleLabel = BoardApprovalPolicy.RoleLabel(targetRole);
                                throw new BusinessException("NO_BOARD_APPROVER", 409, new
                                {
                                    message = $"Hệ thống chưa có {roleLabel} đang hoạt động và đủ quyền để tiếp nhận bước {candidateNext.StepName}. Bước hiện tại chưa được hoàn tất để tránh treo hồ sơ.",
                                });
                            }
                            nextBoardStep = candidateNext;
                            nextBoardStage = resolvedNext;
                        }
                    }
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
                    if (nextBoardStep is not null && other.StepId == nextBoardStep.StepId)
                    {
                        other.AssigneeId = directBoardApprover!.Id;
                        other.AssignedBy = null;
                        other.AssignedAt = now;
                        other.StepStatus = ApprovalStepStatus.Pending;
                        continue;
                    }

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
                    outcomeCode = "step-approved";
                    if (nextBoardStep is not null && directBoardApprover is not null)
                    {
                        // v2/v3 route: intermediate step approved -> statement stays Submitted, next Board step routes straight to snapshot target role
                        var boardRoleLabel = BoardApprovalPolicy.RoleLabel(directBoardApprover.Role);
                        repository.NotifyStatement(
                            directBoardApprover.Id,
                            s.StatementId,
                            NotificationKinds.Decision(s.Code, "under-review",
                                $"Bước {step.StepName} của bảng thanh toán {s.Code} đã được duyệt. Bảng chuyển thẳng bước {nextBoardStep.StepName} tới bạn."),
                            now,
                            $"payments:decide:{step.StepId:N}:step{nextBoardStep.StepOrder}-board");
                        repository.NotifyStatement(
                            round.SubmittedBy,
                            s.StatementId,
                            NotificationKinds.Decision(s.Code, "step-approved",
                                $"Bước {step.StepName} đã được duyệt. Bảng chuyển thẳng bước {nextBoardStep.StepName} tới {boardRoleLabel} ({directBoardApprover.Name})."),
                            now,
                            $"payments:decide:{step.StepId:N}:step-approved-submitter");
                    }
                    else
                    {
                        var next = steps.FirstOrDefault(st => st.StepOrder > step.StepOrder && st.Decision is null);
                        if (next?.AssigneeId is Guid recipient)
                            repository.NotifyStatement(recipient, s.StatementId,
                                NotificationKinds.Decision(s.Code, "under-review", $"Bảng chuyển tới bước {next.StepName} để bạn xử lý."),
                                now, $"payments:decide:{step.StepId:N}:next-assignee");
                        else if (next is not null && wfVersion < PaymentApprovalRoute.DirectBoardRoutingMinVersion &&
                            PaymentApprovalRoute.Department(round.RecordSnapshot, next.StepOrder, next.StepName) == "BGD" &&
                            await repository.ActiveDepartmentManagerAsync("BGD", ct) is { } manager)
                            repository.NotifyStatement(manager.Id, s.StatementId,
                                NotificationKinds.Decision(s.Code, "under-review", $"Bảng chuyển tới bước {next.StepName} và chờ Ban Giám đốc phân công."),
                                now, $"payments:decide:{step.StepId:N}:assign-board");
                    }
                    repository.AddHistory(
                        s.StatementId,
                        actor.Id,
                        "PAYMENT_STEP_APPROVED",
                        beforeStatus,
                        PaymentStatus.Submitted,
                        note: comment,
                        valueAfter: JsonSerializer.Serialize(new
                        {
                            roundId = round.RoundId,
                            stepId = step.StepId,
                            stepOrder = step.StepOrder,
                            stepName = step.StepName,
                            nextStepId = nextBoardStep?.StepId,
                            nextStepOrder = nextBoardStep?.StepOrder,
                            nextStepName = nextBoardStep?.StepName,
                            nextStepType = nextBoardStage?.Type,
                            nextAssigneeId = directBoardApprover?.Id,
                            nextAssigneeRole = directBoardApprover?.Role.ToString(),
                        }, Json));
                }
                else if (nextState.Result == "completed")
                {
                    // Step 2 (final) approved -> round Completed, statement Approved, internal notification ONLY to submitting accountant
                    outcomeCode = "approved";
                    round.Result = ApprovalResult.Completed;
                    round.EndedAt = now;
                    s.Status = PaymentStatus.Approved;
                    if (canvas is not null)
                        await repository.CaptureBoardSigningAsync(s, round, step, actor, canvas, now, ct);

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
        ResolvedRoutePlan routePlan,
        PaymentSourceChange? sourceChange)
    {
        var s = record.Statement;
        var blockers = new List<PaymentIssue>();

        if (actor is not null && !IsEligibleCreator(actor, s))
            blockers.Add(new("NOT_STATEMENT_CREATOR", "Chỉ người lập bảng thanh toán (Phòng Kế toán) mới có quyền trình duyệt (E3.1)."));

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
            blockers.Add(new("CHANGE_REQUEST_PENDING", $"Bảng thanh toán đang có {reqName} chờ Ban Giám đốc duyệt (E4.1)."));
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

        blockers.AddRange(routePlan.RouteBlockers);

        return blockers;
    }

    internal static PaymentApprovalProgress BuildApprovalProgress(
        PaymentStatementRecord record,
        PaymentSource source,
        PaymentLifecycleData lifecycle,
        Actor? actor,
        PaymentDepartmentManager? accountingManager,
        PaymentDepartmentManager? boardManager,
        PaymentSourceChange? sourceChange,
        bool hasAccountingReviewer = true,
        PaymentBoardApprover? boardApprover = null)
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
                    var stage = PaymentApprovalRoute.ResolveStage(snap, st.StepOrder, st.StepName);
                    var dept = stage?.Department ?? PaymentApprovalRoute.Department(snap, st.StepOrder, st.StepName);
                    var requiresSignature = stage?.RequiresSignature ?? false;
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
                        st.DecidedAt,
                        dept,
                        requiresSignature,
                        stage?.Type);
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
                    ProjectSnapshotForViewer(snap, actor),
                    stepViews);
            }).ToList();

        var runningRawRound = lifecycle.Rounds
            .OrderByDescending(r => r.RoundNo)
            .FirstOrDefault(r => r.Result == ApprovalResult.Running);
        var runningRound = roundViews.FirstOrDefault(r => r.Result == nameof(ApprovalResult.Running));
        var activeStep = runningRound?.Steps.FirstOrDefault(st => st.State is "WaitingAssignment" or "InProgress");

        IReadOnlyList<PaymentIssue> submitBlockers;
        if (actor is not null && IsEligibleCreator(actor, s) && s.Status is PaymentStatus.Reconciled or PaymentStatus.Rejected)
        {
            var routePlan = ResolveRoutePlan(s, source.Contract.ContractValue, accountingManager, hasAccountingReviewer, boardApprover);
            submitBlockers = EvaluateSubmitBlockers(actor, record, source, lifecycle, routePlan, sourceChange);
        }
        else
        {
            submitBlockers = [];
        }
        var canSubmit = actor is not null && IsEligibleCreator(actor, s) && s.Status == PaymentStatus.Reconciled && submitBlockers.Count == 0;

        var decisionWarnings = new List<PaymentIssue>();
        if (s.Status == PaymentStatus.Submitted)
        {
            if (lifecycle.PendingChangeRequest is { } pending)
            {
                var reqLabel = pending.RequestType == ChangeRequestType.Cancellation ? "yêu cầu hủy" : "yêu cầu chỉnh sửa";
                decisionWarnings.Add(new("CHANGE_REQUEST_PENDING",
                    $"Bảng thanh toán đang có {reqLabel} chờ Ban Giám đốc duyệt (E8.3). Đã tạm dừng xử lý bước phê duyệt."));
            }
            if (sourceChange is not null)
            {
                decisionWarnings.Add(new(sourceChange.PeriodUnlocked ? "PERIOD_UNLOCKED" : "PAYMENT_SOURCE_CHANGED",
                    $"{sourceChange.Message} Đã khóa nút Duyệt; người duyệt có thể chọn Yêu cầu chỉnh sửa để trả về Kế toán đối soát lại (A5, E9.2)."));
            }
        }

        var runningVersion = PaymentApprovalRoute.WorkflowVersion(runningRawRound?.RecordSnapshot);
        var activeStage = activeStep is not null
            ? PaymentApprovalRoute.ResolveStage(runningRawRound?.RecordSnapshot, activeStep.Order, activeStep.Name)
            : null;
        var activeDept = activeStage?.Department ?? activeStep?.Department;
        var activeRequiresSignature = runningVersion >= PaymentApprovalRoute.CurrentWorkflowVersion &&
            activeStage is { Type: PaymentApprovalRoute.BoardSignApprovalType, RequiresSignature: true };

        var isCurrentAssignee = actor is not null
            && s.Status == PaymentStatus.Submitted
            && runningRound is not null
            && activeStep is { State: "InProgress" }
            && activeStep.AssigneeId == actor.Id
            && actor.Id != s.CreatedBy
            && actor.Id != runningRound.SubmittedById
            && PaymentApprovalRoute.IsAllowedRole(activeStage, runningVersion, actor.Role);

        var canDecide = isCurrentAssignee && lifecycle.PendingChangeRequest is null;
        var canApprove = canDecide && sourceChange is null;
        var canAssign = actor is not null && s.Status == PaymentStatus.Submitted
            && activeStep is { State: "WaitingAssignment" }
            && PaymentApprovalRoute.AllowsManualAssignment(activeDept, runningVersion)
            && ((activeDept == "KTOAN" && actor.Role == nameof(UserRole.AccountingManager) && accountingManager?.Id == actor.Id)
                || (activeDept == "BGD" && actor.Role == nameof(UserRole.BoardChair) && boardManager?.Id == actor.Id));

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
            canAssign,
            activeDept,
            activeRequiresSignature);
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
        int roundNo,
        ResolvedRoutePlan routePlan)
    {
        var s = record.Statement;
        var payload = new
        {
            statementId = s.StatementId,
            code = s.Code,
            contractId = s.ContractId,
            contractCode = record.ContractCode,
            contractValue = routePlan.ContractValue,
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
                version = PaymentApprovalRoute.CurrentWorkflowVersion,
                routeKey = routePlan.RouteKey,
                routeType = routePlan.RouteType,
                createdByRole = s.CreatedByRole.ToString(),
                contractValue = routePlan.ContractValue,
                targetBoardRole = routePlan.FinalSignerRole.ToString(),
                stages = routePlan.Stages.Select(st => new
                {
                    order = st.Order,
                    type = st.Type,
                    name = st.Name,
                    department = st.Department,
                    role = st.Role?.ToString(),
                    requiresSignature = st.RequiresSignature,
                }).ToArray(),
            },
        };
        return JsonSerializer.Serialize(payload, Json);
    }

    private static bool CanViewContractValueInSnapshot(Actor? actor) =>
        actor?.Role is nameof(UserRole.Accountant)
            or nameof(UserRole.AccountingManager)
            or nameof(UserRole.BoardMember)
            or nameof(UserRole.BoardChair)
            or nameof(UserRole.SystemAdmin);

    private static JsonElement? ProjectSnapshotForViewer(JsonElement? snapshot, Actor? actor)
    {
        if (snapshot is not { ValueKind: JsonValueKind.Object } raw || CanViewContractValueInSnapshot(actor))
            return snapshot;

        if (JsonNode.Parse(raw.GetRawText()) is not JsonObject obj)
            return snapshot;

        obj.Remove("contractValue");
        if (obj["workflow"] is JsonObject wf)
            wf.Remove("contractValue");

        return TryParseJson(obj.ToJsonString());
    }

    private static JsonElement? TryParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.Clone(); }
        catch { return null; }
    }
}
