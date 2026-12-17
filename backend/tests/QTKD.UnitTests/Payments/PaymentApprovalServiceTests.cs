using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Application.Features.Workflows;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using Xunit;

namespace QTKD.UnitTests.Payments;

/// <summary>SYS-PAY-04 (Trình duyệt bảng thanh toán) & SYS-PAY-05 (Duyệt bảng thanh toán) unit tests covering normal, alternative and exception flows.</summary>
public sealed class PaymentApprovalServiceTests
{
    [Theory]
    [InlineData(1, "KTOAN")]
    [InlineData(2, "BGD")]
    public void AssignmentRouteReadsStepLabelsFromSubmittedSnapshot(int order, string department)
    {
        const string snapshot = """{"workflow":{"stages":["Duyệt kế toán","Phê duyệt"]}}""";

        Assert.Equal(department, PaymentApprovalRoute.Department(snapshot, order, "Unknown"));
    }

    private const string Canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAAB";
    private const string Code = "BTT-2026-001";
    private const string Period = "2026-11";
    private readonly Actor creator = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Bùi Thu Hà");
    private readonly Actor otherAccountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Trần Minh Khoa");
    private readonly Actor accountingManager = new(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Đỗ Lan Hương");
    private readonly Actor boardReviewer = new(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "Lê Quốc Tuấn");
    private readonly Actor boardManager = new(Guid.NewGuid(), "BoardChair", Guid.NewGuid(), "Nguyễn Hoàng Long");
    private readonly FakeApprovalRepository repository;

    public PaymentApprovalServiceTests()
    {
        repository = new FakeApprovalRepository(creator, otherAccountant, accountingManager, boardReviewer, boardManager);
    }

    private PaymentApprovalService Service(FakeApprovalRepository? repo = null)
    {
        var target = repo ?? repository;
        var clock = new FixedClock();
        return new PaymentApprovalService(target, new PaymentService(target, clock), new WorkflowEngine(), clock);
    }

    [Fact]
    public async Task Submit_creates_round1_two_unassigned_steps_and_notifies_accounting_manager()
    {
        var outcome = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Đã đối soát đủ 3 bước với khách hàng"), "idem-submit-1", CancellationToken.None);

        Assert.Equal("Submitted", outcome.Statement.Status);
        Assert.Equal(1, outcome.RoundNo);
        Assert.False(outcome.Replayed);
        var round = Assert.Single(repository.Rounds);
        Assert.Equal(ApprovalResult.Running, round.Result);
        Assert.Equal(2, repository.Steps.Count);
        Assert.All(repository.Steps, st =>
        {
            Assert.Equal(ApprovalStepStatus.NotStarted, st.StepStatus);
            Assert.Null(st.AssigneeId);
        });
        Assert.Equal(["Duyệt kế toán", PaymentApprovalRoute.DeputySignStepName], repository.Steps.OrderBy(s => s.StepOrder).Select(s => s.StepName));
        Assert.Contains(repository.Notifications, n => n.RecipientId == accountingManager.Id && n.Content.Contains("Duyệt kế toán"));
        Assert.Equal(("PAYMENT_SUBMITTED", PaymentStatus.Reconciled, PaymentStatus.Submitted), repository.History[^1]);
    }

    [Fact]
    public async Task Submit_replays_idempotently_with_same_key_and_rejects_conflicting_payload()
    {
        var first = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Lần trình 1"), "idem-dup", CancellationToken.None);
        var second = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Lần trình 1"), "idem-dup", CancellationToken.None);

        Assert.True(second.Replayed);
        Assert.Equal(first.RoundId, second.RoundId);
        Assert.Single(repository.Rounds);

        var conflict = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Khác nội dung"), "idem-dup", CancellationToken.None));
        Assert.Equal("IDEMPOTENCY_CONFLICT", conflict.Code);
    }

    [Fact]
    public async Task Submit_blocks_non_creator_accountant_E3_1()
    {
        var previewEx = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().SubmitPreview(otherAccountant, Code, CancellationToken.None));
        Assert.Equal("NOT_STATEMENT_CREATOR", previewEx.Code);
        Assert.Equal(403, previewEx.Status);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(otherAccountant, Code, new PaymentSubmitRequest(1, null), "idem-e31", CancellationToken.None));
        Assert.Equal("NOT_STATEMENT_CREATOR", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    [Fact]
    public async Task Submit_blocks_rejected_statement_permanently_E3_2_APR04()
    {
        repository.Statement.Status = PaymentStatus.Rejected;

        var preview = await Service().SubmitPreview(creator, Code, CancellationToken.None);
        Assert.False(preview.CanSubmit);
        Assert.Equal("PAYMENT_REJECTED_FINAL", Assert.Single(preview.Blockers).Code);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-e32", CancellationToken.None));
        Assert.Equal("PAYMENT_REJECTED_FINAL", ex.Code);
    }

    [Fact]
    public async Task Submit_blocks_incomplete_reconciliation_source_change_pending_request_missing_line_and_missing_manager()
    {
        // 1. Missing active accounting manager (E7.1)
        repository.AccountingManager = null;
        var noManager = await Service().SubmitPreview(creator, Code, CancellationToken.None);
        Assert.False(noManager.CanSubmit);
        Assert.Contains(noManager.Blockers, b => b.Code == "NO_ACCOUNTING_MANAGER");
        repository.AccountingManager = new(accountingManager.Id, accountingManager.Name, "KTOAN");

        // 2. Incomplete reconciliation (E4.2)
        repository.Reconciliation!.CustomerResult = CustomerResult.Disagreed;
        var badRecon = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-recon", CancellationToken.None));
        Assert.Equal("RECONCILIATION_INCOMPLETE", badRecon.Code);
        repository.Reconciliation.CustomerResult = CustomerResult.Agreed;

        // 3. Pending change request (E4.1)
        repository.PendingChangeRequest = new ChangeRequest
        {
            RequestId = Guid.NewGuid(),
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RequestType = ChangeRequestType.Revision,
            Reason = "Kiểm tra lại đơn giá",
            RequestedBy = creator.Id,
            Status = ChangeRequestStatus.Pending,
        };
        var pendingReq = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-req", CancellationToken.None));
        Assert.Equal("CHANGE_REQUEST_PENDING", pendingReq.Code);
        repository.PendingChangeRequest = null;

        // 4. Mandatory source line missing from statement (E4.3 / PAY-04)
        repository.SourceLines.Add(new PaymentSourceLine(
            Guid.NewGuid(), Guid.NewGuid(), "Phí vệ sinh container", true, null, null, "cont", 50,
            repository.SourceLines[0].Price));
        var missingLine = await Service().SubmitPreview(creator, Code, CancellationToken.None);
        Assert.False(missingLine.CanSubmit);
        Assert.Contains(missingLine.Blockers, b => b.Code == "CHECK_LINES_FAILED");
        repository.SourceLines.RemoveAt(repository.SourceLines.Count - 1);

        // 5. Source volume unlocked (E4.2)
        repository.Period = repository.Period with { Status = VolumeStatus.Confirmed };
        var unlocked = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-unlocked", CancellationToken.None));
        Assert.Equal("PERIOD_UNLOCKED", unlocked.Code);
    }

    [Fact]
    public async Task Step1_approve_keeps_Submitted_and_notifies_board_manager_then_Step2_approve_completes_to_Approved()
    {
        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Trình lượt 1"), "idem-s1", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.StepOrder == 1);
        var step2 = repository.Steps.Single(s => s.StepOrder == 2);

        // Simulate SYS-PAY-16 assignment of Step 1 to otherAccountant
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);

        var inboxBefore = await Service().Inbox(otherAccountant, done: false, CancellationToken.None);
        Assert.Equal(1, inboxBefore.PendingCount);
        Assert.Single(inboxBefore.Items);

        // Step 1 approve -> v3 routes Step 2 straight to BoardMember (contractValue < 2B)
        var d1 = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Đã kiểm tra khớp sản lượng và đơn giá", null),
            "idem-d1", CancellationToken.None);

        Assert.Equal("step-approved", d1.Result);
        Assert.Equal("Submitted", d1.Statement.Status);
        Assert.Equal(ApprovalStepStatus.Completed, step1.StepStatus);
        Assert.Equal(ApprovalDecision.Approve, step1.Decision);
        Assert.Equal(ApprovalStepStatus.Pending, step2.StepStatus);
        Assert.Equal(boardReviewer.Id, step2.AssigneeId);
        Assert.Null(step2.AssignedBy);
        Assert.Contains(repository.Notifications, n => n.RecipientId == boardReviewer.Id && n.Content.Contains("Ký duyệt (Phó Giám đốc)"));
        var submitterNotif = Assert.Single(repository.Notifications, n => n.RecipientId == creator.Id && n.Content.Contains("Duyệt kế toán"));
        Assert.Equal(NotificationKinds.ApprovalResult, NotificationKinds.Of(submitterNotif.Content));
        Assert.Contains("đã hoàn tất bước duyệt", NotificationKinds.Display(submitterNotif.Content));

        var finalDecision = new PaymentDecisionRequest(submit.RoundId, step2.StepId, 1, "approve", "Đồng ý phê duyệt bảng thanh toán");
        var unsigned = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(boardReviewer, Code, finalDecision, "idem-d2", CancellationToken.None));
        Assert.Equal("PAYMENT_BOARD_SIGNATURE_REQUIRED", unsigned.Code);
        Assert.Equal(PaymentStatus.Submitted, repository.Statement.Status);
        Assert.Null(step2.Decision);
        Assert.Null(repository.CapturedCompanyCanvas);

        var notifCountBeforeStep2 = repository.Notifications.Count;
        var valid = finalDecision with { SignatureCanvas = Canvas };
        var d2 = await Service().Decide(boardReviewer, Code, valid, "idem-d2", CancellationToken.None);
        var replay = await Service().Decide(boardReviewer, Code, valid, "idem-d2", CancellationToken.None);
        Assert.True(replay.Replayed);
        Assert.Equal(Canvas, repository.CapturedCompanyCanvas);

        Assert.Equal("approved", d2.Result);
        Assert.Equal("Approved", d2.Statement.Status);
        Assert.Equal(ApprovalResult.Completed, repository.Rounds.Single().Result);
        var newNotifs = repository.Notifications.Skip(notifCountBeforeStep2).ToList();
        var internalNotif = Assert.Single(newNotifs);
        Assert.Equal(creator.Id, internalNotif.RecipientId);
        Assert.Empty(repository.Outboxes);

        var inboxDone = await Service().Inbox(otherAccountant, done: true, CancellationToken.None);
        Assert.Equal(1, inboxDone.ProcessedCount);
    }

    [Fact]
    public async Task Accounting_manager_can_decide_only_when_assigned_to_step1()
    {
        var submitted = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-manager-submit", CancellationToken.None);
        var step = repository.Steps.Single(s => s.StepOrder == 1);
        repository.AssignStep(step, otherAccountant.Id, accountingManager.Id);

        var unassigned = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(accountingManager, Code,
                new PaymentDecisionRequest(submitted.RoundId, step.StepId, 1, "approve", "Đã kiểm tra", null),
                "idem-manager-unassigned", CancellationToken.None));
        Assert.Equal("NOT_ASSIGNEE", unassigned.Code);

        repository.AssignStep(step, accountingManager.Id, accountingManager.Id);
        var decided = await Service().Decide(accountingManager, Code,
            new PaymentDecisionRequest(submitted.RoundId, step.StepId, 1, "approve", "Đồng ý số liệu", null),
            "idem-manager-assigned", CancellationToken.None);
        Assert.Equal("step-approved", decided.Result);
    }

    [Fact]
    public async Task Decide_enforces_assignee_APR01_step_order_APR02_self_approval_E6_4_and_mandatory_comments_APR03()
    {
        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-s", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.StepOrder == 1);
        var step2 = repository.Steps.Single(s => s.StepOrder == 2);

        // E4.2 / APR-02: Board tries to decide Step 2 before Step 1 is approved
        repository.AssignStep(step2, boardReviewer.Id, boardManager.Id);
        var outOfOrder = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(boardReviewer, Code,
                new PaymentDecisionRequest(submit.RoundId, step2.StepId, 1, "approve", "Duyệt sớm", null),
                "idem-ooo", CancellationToken.None));
        Assert.Equal("STEP_OUT_OF_ORDER", outOfOrder.Code);

        // E4.1 / APR-01: Unassigned / wrong user tries to approve Step 1
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);
        var wrongUser = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(accountingManager, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Duyệt hộ", null),
                "idem-wrong", CancellationToken.None));
        Assert.Equal("NOT_ASSIGNEE", wrongUser.Code);
        Assert.Equal(403, wrongUser.Status);

        // E6.4: Submitter/creator cannot approve their own statement even if mistakenly assigned
        repository.AssignStep(step1, creator.Id, accountingManager.Id);
        var selfApprove = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(creator, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Tự duyệt", null),
                "idem-self", CancellationToken.None));
        Assert.Equal("NOT_ASSIGNEE", selfApprove.Code);

        // E8.1 / APR-03: Empty comment or missing revisionDetail rejected with 422
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);
        var noComment = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "   ", null),
                "idem-empty", CancellationToken.None));
        Assert.Equal("COMMENT_REQUIRED", noComment.Code);
        Assert.Equal(422, noComment.Status);

        var noRevisionDetail = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "revision", "Cần sửa lại", "  "),
                "idem-nodetail", CancellationToken.None));
        Assert.Equal("REVISION_DETAIL_REQUIRED", noRevisionDetail.Code);
        Assert.Equal(422, noRevisionDetail.Status);
    }

    [Fact]
    public async Task Decide_blocks_approve_when_source_changed_A5_E9_2_but_allows_revision_and_supports_Round2_resubmit_A7()
    {
        var submit1 = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Trình lượt 1"), "idem-r1", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.RoundId == submit1.RoundId && s.StepOrder == 1);
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);

        // Source period gets a new locked revision while Submitted (A5 / E9.2)
        repository.Period = repository.Period with { LockedRevision = 4 };

        var detailDuringChange = await new PaymentService(repository, new FixedClock()).Get(Code, CancellationToken.None, otherAccountant);
        Assert.True(detailDuringChange.Approval!.CanDecide);
        Assert.False(detailDuringChange.Approval.CanApprove);

        var approveBlocked = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code,
                new PaymentDecisionRequest(submit1.RoundId, step1.StepId, 1, "approve", "Cố duyệt", null),
                "idem-a5-block", CancellationToken.None));
        Assert.Equal("PAYMENT_SOURCE_CHANGED", approveBlocked.Code);

        // Request revision succeeds (A7.1)
        var rev = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit1.RoundId, step1.StepId, 1, "revision", "Sản lượng kỳ đã có phiên bản 4", "Cập nhật dòng Nâng hạ container theo sản lượng v4"),
            "idem-a5-rev", CancellationToken.None);

        Assert.Equal("revision", rev.Result);
        Assert.Equal("Revision", rev.Statement.Status);
        var round1View = Assert.Single(rev.Statement.Approval!.Rounds);
        Assert.Equal("Cập nhật dòng Nâng hạ container theo sản lượng v4", round1View.Steps[0].RevisionDetail);
        Assert.Equal("Sản lượng kỳ đã có phiên bản 4", round1View.Steps[0].Comment);

        // Simulate SYS-PAY-14 update + SYS-PAY-02/03 re-reconciliation -> Version 2, Reconciled, VolumeRevision 4
        repository.Statement.Version = 2;
        repository.Statement.VolumeRevision = 4;
        repository.Statement.Status = PaymentStatus.Reconciled;

        // Resubmit creates independent Round #2 while preserving Round #1 history (SYS-PAY-04 · A7)
        var submit2 = await Service().Submit(creator, Code, new PaymentSubmitRequest(2, "Đã cập nhật sản lượng v4 và đối soát lại"), "idem-r2", CancellationToken.None);
        Assert.Equal(2, submit2.RoundNo);
        Assert.Equal("Submitted", submit2.Statement.Status);
        Assert.Equal(2, submit2.Statement.Approval!.Rounds.Count);
    }

    [Fact]
    public async Task Decide_pauses_on_pending_change_request_E8_3_and_reject_terminates_permanently_A7_2()
    {
        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-s-rej", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.StepOrder == 1);
        var step2 = repository.Steps.Single(s => s.StepOrder == 2);
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);

        // E8.3: Pending change request pauses all decisions
        repository.PendingChangeRequest = new ChangeRequest
        {
            RequestId = Guid.NewGuid(),
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RequestType = ChangeRequestType.Cancellation,
            Reason = "Hủy bảng do nhầm hợp đồng",
            RequestedBy = creator.Id,
            Status = ChangeRequestStatus.Pending,
        };
        var paused = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "reject", "Từ chối", null),
                "idem-paused", CancellationToken.None));
        Assert.Equal("CHANGE_REQUEST_PENDING", paused.Code);

        // Clear request and reject permanently (A7.2)
        repository.PendingChangeRequest = null;
        var rejected = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "reject", "Sai hợp đồng áp dụng cho kỳ 11/2026", null),
            "idem-rej", CancellationToken.None);

        Assert.Equal("rejected", rejected.Result);
        Assert.Equal("Rejected", rejected.Statement.Status);
        Assert.Equal(ApprovalResult.Rejected, repository.Rounds.Single().Result);
        Assert.Equal(ApprovalStepStatus.Skipped, step2.StepStatus);
    }

    [Theory]
    [InlineData(0, 1, UserRole.BoardMember)]
    [InlineData(1_999_999_999, 1, UserRole.BoardMember)]
    [InlineData(2_000_000_000, 2, UserRole.BoardChair)]
    [InlineData(2_000_000_001, 2, UserRole.BoardChair)]
    public void BoardApprovalPolicy_resolves_stages_by_two_billion_threshold(decimal value, int expectedCount, UserRole expectedFinalSigner)
    {
        var stages = BoardApprovalPolicy.ResolveStages(value);
        Assert.Equal(expectedCount, stages.Count);
        Assert.Equal(UserRole.BoardMember, stages[0].Role);
        Assert.Equal(expectedCount == 1, stages[0].RequiresSignature);
        Assert.Equal(expectedFinalSigner, stages[^1].Role);
        Assert.True(stages[^1].RequiresSignature);
    }

    [Theory]
    [InlineData(1_999_999_999, new[] { "SalesManager", "LegalStaff", "BoardMember" })]
    [InlineData(2_000_000_000, new[] { "SalesManager", "LegalStaff", "BoardMember", "BoardChair" })]
    public void Contract_review_goes_to_the_deputy_then_the_general_director_from_two_billion(decimal value, string[] expected)
        => Assert.Equal(expected, BoardApprovalPolicy.ReviewStages(value));

    [Fact]
    public async Task Chief_accountant_under_2B_uses_one_step_deputy_sign_route_and_ignores_missing_chair()
    {
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager,
            createdByRole: UserRole.AccountingManager, contractValue: 1_999_999_999m);
        kttRepo.BoardChairApprover = null; // Missing TGD must NOT affect < 2B route!
        var svc = Service(kttRepo);

        var preview = await svc.SubmitPreview(accountingManager, Code, CancellationToken.None);
        Assert.True(preview.CanSubmit);
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputySign, preview.RouteKey);
        Assert.Equal("one-step", preview.RouteType);
        Assert.Equal(1_999_999_999m, preview.ContractValue);
        Assert.Equal("BoardMember", preview.TargetBoardRole);
        Assert.Equal(boardReviewer.Name, preview.TargetBoardName);
        var previewStep = Assert.Single(preview.Steps!);
        Assert.Equal(1, previewStep.Order);
        Assert.Equal(PaymentApprovalRoute.DeputySignStepName, previewStep.Name);
        Assert.Equal("BGD", previewStep.Department);
        Assert.Equal("DirectByValue", previewStep.Mode);
        Assert.True(previewStep.RequiresSignature);

        var submit = await svc.Submit(accountingManager, Code,
            new PaymentSubmitRequest(1, "KTT trình hợp đồng < 2 tỷ", preview.RouteKey), "idem-ktt-low", CancellationToken.None);
        Assert.Equal("Submitted", submit.Statement.Status);
        var step = Assert.Single(kttRepo.Steps);
        Assert.Equal(1, step.StepOrder);
        Assert.Equal(PaymentApprovalRoute.DeputySignStepName, step.StepName);
        Assert.Equal(ApprovalStepStatus.Pending, step.StepStatus);
        Assert.Equal(boardReviewer.Id, step.AssigneeId);
        Assert.Null(step.AssignedBy);

        var detailForDeputy = await new PaymentService(kttRepo, new FixedClock()).Get(boardReviewer, Code, CancellationToken.None);
        Assert.True(detailForDeputy.Approval!.CanDecide);
        Assert.True(detailForDeputy.Approval.CurrentStepRequiresSignature);

        // First notification goes straight to Deputy Director, never to KTT
        Assert.Contains(kttRepo.Notifications, n => n.RecipientId == boardReviewer.Id && n.Content.Contains(PaymentApprovalRoute.DeputySignStepName));
        Assert.DoesNotContain(kttRepo.Notifications, n => n.RecipientId == accountingManager.Id);

        // Inbox reports StepDepartment = BGD even though StepOrder == 1
        var inbox = await svc.Inbox(boardReviewer, done: false, CancellationToken.None);
        var inboxItem = Assert.Single(inbox.Items);
        Assert.Equal(1, inboxItem.StepOrder);
        Assert.Equal("BGD", inboxItem.StepDepartment);

        // Non-assignee Chair and KTT cannot decide
        Assert.Equal("NOT_ASSIGNEE", (await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(boardManager, Code, new PaymentDecisionRequest(submit.RoundId, step.StepId, 1, "approve", "Duyệt nhầm", null), "idem-wb", CancellationToken.None))).Code);
        Assert.Equal("NOT_ASSIGNEE", (await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(accountingManager, Code, new PaymentDecisionRequest(submit.RoundId, step.StepId, 1, "approve", "Tự duyệt", null), "idem-self-ktt", CancellationToken.None))).Code);

        // Deputy Director signs -> Approved directly in 1 step
        var decision = await svc.Decide(boardReviewer, Code,
            new PaymentDecisionRequest(submit.RoundId, step.StepId, 1, "approve", "Phó GĐ ký duyệt", SignatureCanvas: Canvas), "idem-ktt-ok", CancellationToken.None);
        Assert.Equal("approved", decision.Result);
        Assert.Equal("Approved", decision.Statement.Status);
    }

    [Theory]
    [InlineData(2_000_000_000)]
    [InlineData(2_000_000_001)]
    public async Task Chief_accountant_at_or_above_2B_uses_two_step_deputy_review_then_chair_sign_route(decimal contractValue)
    {
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager,
            createdByRole: UserRole.AccountingManager, contractValue: contractValue);
        var svc = Service(kttRepo);

        var preview = await svc.SubmitPreview(accountingManager, Code, CancellationToken.None);
        Assert.True(preview.CanSubmit);
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputyChairSign, preview.RouteKey);
        Assert.Equal("two-step", preview.RouteType);
        Assert.Equal("BoardChair", preview.TargetBoardRole);
        Assert.Equal(2, preview.Steps!.Count);
        Assert.Equal(PaymentApprovalRoute.DeputyReviewStepName, preview.Steps[0].Name);
        Assert.False(preview.Steps[0].RequiresSignature);
        Assert.Equal(PaymentApprovalRoute.ChairSignStepName, preview.Steps[1].Name);
        Assert.True(preview.Steps[1].RequiresSignature);

        var submit = await svc.Submit(accountingManager, Code,
            new PaymentSubmitRequest(1, "KTT trình >= 2 tỷ", preview.RouteKey), "idem-ktt-high", CancellationToken.None);
        var s1 = kttRepo.Steps.Single(s => s.StepOrder == 1);
        var s2 = kttRepo.Steps.Single(s => s.StepOrder == 2);
        Assert.Equal(PaymentApprovalRoute.DeputyReviewStepName, s1.StepName);
        Assert.Equal(ApprovalStepStatus.Pending, s1.StepStatus);
        Assert.Equal(boardReviewer.Id, s1.AssigneeId);
        Assert.Equal(PaymentApprovalRoute.ChairSignStepName, s2.StepName);
        Assert.Equal(ApprovalStepStatus.NotStarted, s2.StepStatus);
        Assert.Null(s2.AssigneeId);

        // Chair cannot approve Step 2 before Deputy finishes Step 1, nor hijack Step 1
        Assert.Equal("STEP_OUT_OF_ORDER", (await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(boardManager, Code, new PaymentDecisionRequest(submit.RoundId, s2.StepId, 1, "approve", "Duyệt vượt", null), "idem-ch-ooo", CancellationToken.None))).Code);
        Assert.Equal("NOT_ASSIGNEE", (await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(boardManager, Code, new PaymentDecisionRequest(submit.RoundId, s1.StepId, 1, "approve", "Duyệt thay PGĐ", null), "idem-ch-s1", CancellationToken.None))).Code);

        // Deputy intermediate step does NOT require signature
        var detailDeputy = await new PaymentService(kttRepo, new FixedClock()).Get(boardReviewer, Code, CancellationToken.None);
        Assert.True(detailDeputy.Approval!.CanDecide);
        Assert.False(detailDeputy.Approval.CurrentStepRequiresSignature);

        // If Chair is missing when Deputy approves -> 409 NO_BOARD_APPROVER and FULL rollback!
        kttRepo.BoardChairApprover = null;
        var notifsBeforeFail = kttRepo.Notifications.Count;
        var noChair = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(boardReviewer, Code, new PaymentDecisionRequest(submit.RoundId, s1.StepId, 1, "approve", "PGĐ duyệt", null), "idem-no-chair", CancellationToken.None));
        Assert.Equal(409, noChair.Status);
        Assert.Equal("NO_BOARD_APPROVER", noChair.Code);
        Assert.Equal(ApprovalStepStatus.Pending, s1.StepStatus);
        Assert.Null(s1.Decision);
        Assert.Equal(ApprovalStepStatus.NotStarted, s2.StepStatus);
        Assert.Null(s2.AssigneeId);
        Assert.Equal(notifsBeforeFail, kttRepo.Notifications.Count);

        // Restore Chair -> Deputy approves -> stays Submitted, moves straight to Chair
        kttRepo.BoardChairApprover = new(boardManager.Id, boardManager.Name, UserRole.BoardChair);
        var d1 = await svc.Decide(boardReviewer, Code,
            new PaymentDecisionRequest(submit.RoundId, s1.StepId, 1, "approve", "PGĐ đồng ý chuyển TGĐ", null), "idem-pgd-ok", CancellationToken.None);
        Assert.Equal("step-approved", d1.Result);
        Assert.Equal("Submitted", d1.Statement.Status);
        Assert.Equal(ApprovalStepStatus.Pending, s2.StepStatus);
        Assert.Equal(boardManager.Id, s2.AssigneeId);
        Assert.Null(s2.AssignedBy);

        // Deputy CANNOT sign Step 2 (>= 2B)
        Assert.Equal("NOT_ASSIGNEE", (await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(boardReviewer, Code, new PaymentDecisionRequest(submit.RoundId, s2.StepId, 1, "approve", "PGĐ cố ký bước TGĐ", null), "idem-pgd-s2", CancellationToken.None))).Code);

        // Chair sees CurrentStepRequiresSignature = true and completes to Approved
        var detailChair = await new PaymentService(kttRepo, new FixedClock()).Get(boardManager, Code, CancellationToken.None);
        Assert.True(detailChair.Approval!.CanDecide);
        Assert.True(detailChair.Approval.CurrentStepRequiresSignature);

        var d2 = await svc.Decide(boardManager, Code,
            new PaymentDecisionRequest(submit.RoundId, s2.StepId, 1, "approve", "TGĐ ký duyệt", SignatureCanvas: Canvas), "idem-tgd-ok", CancellationToken.None);
        Assert.Equal("approved", d2.Result);
        Assert.Equal("Approved", d2.Statement.Status);
    }

    [Fact]
    public async Task Accountant_at_2B_uses_three_step_route_and_chair_revision_returns_to_creator_notifying_all_prior_approvers()
    {
        repository.ContractValue = 2_000_000_000m;
        var preview = await Service().SubmitPreview(creator, Code, CancellationToken.None);
        Assert.Equal(PaymentApprovalRoute.RouteKeyAccountingDeputyChairSign, preview.RouteKey);
        Assert.Equal("three-step", preview.RouteType);
        Assert.Equal(3, preview.Steps!.Count);
        Assert.Equal([
            PaymentApprovalRoute.AccountingReviewStepName,
            PaymentApprovalRoute.DeputyReviewStepName,
            PaymentApprovalRoute.ChairSignStepName
        ], preview.Steps.Select(s => s.Name));
        Assert.Equal([false, false, true], preview.Steps.Select(s => s.RequiresSignature));

        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "NVKT trình 2 tỷ", preview.RouteKey), "idem-3s-sub", CancellationToken.None);
        var s1 = repository.Steps.Single(s => s.StepOrder == 1);
        var s2 = repository.Steps.Single(s => s.StepOrder == 2);
        var s3 = repository.Steps.Single(s => s.StepOrder == 3);
        repository.AssignStep(s1, otherAccountant.Id, accountingManager.Id);

        // Step 1 (Accounting) approve -> Step 2 (Deputy) Pending
        var d1 = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit.RoundId, s1.StepId, 1, "approve", "Kế toán đồng ý", null), "idem-3s-d1", CancellationToken.None);
        Assert.Equal("step-approved", d1.Result);
        Assert.Equal("Submitted", d1.Statement.Status);
        Assert.Equal(boardReviewer.Id, s2.AssigneeId);
        Assert.Equal(ApprovalStepStatus.NotStarted, s3.StepStatus);

        // Step 2 (Deputy) approve -> Step 3 (Chair) Pending, STILL Submitted
        var d2 = await Service().Decide(boardReviewer, Code,
            new PaymentDecisionRequest(submit.RoundId, s2.StepId, 1, "approve", "PGĐ đồng ý", null), "idem-3s-d2", CancellationToken.None);
        Assert.Equal("step-approved", d2.Result);
        Assert.Equal("Submitted", d2.Statement.Status);
        Assert.Equal(boardManager.Id, s3.AssigneeId);

        // Step 3 (Chair) requests revision -> Revision, notifies creator + NVKT reviewer + Deputy Director
        var rev = await Service().Decide(boardManager, Code,
            new PaymentDecisionRequest(submit.RoundId, s3.StepId, 1, "revision", "Thiếu bảng kê phụ lục", "Đính kèm bảng kê chi tiết"),
            "idem-3s-rev", CancellationToken.None);
        Assert.Equal("revision", rev.Result);
        Assert.Equal("Revision", rev.Statement.Status);
        Assert.Contains(repository.Notifications, n => n.RecipientId == creator.Id && n.Content.Contains("revision-requested"));
        Assert.Contains(repository.Notifications, n => n.RecipientId == otherAccountant.Id && n.Content.Contains("revision-requested"));
        Assert.Contains(repository.Notifications, n => n.RecipientId == boardReviewer.Id && n.Content.Contains("revision-requested"));

        // Resubmit starts from Step 1 again (3-step route preserved)
        repository.Statement.Version = 2;
        repository.Statement.Status = PaymentStatus.Reconciled;
        var r2 = await Service().Submit(creator, Code, new PaymentSubmitRequest(2, "Trình lại đủ phụ lục"), "idem-3s-r2", CancellationToken.None);
        var r2Steps = repository.Steps.Where(st => st.RoundId == r2.RoundId).OrderBy(st => st.StepOrder).ToList();
        Assert.Equal(3, r2Steps.Count);
        Assert.Equal(ApprovalStepStatus.NotStarted, r2Steps[0].StepStatus);
    }

    [Fact]
    public async Task Contract_value_change_after_submit_preserves_snapshot_route_AC08()
    {
        repository.ContractValue = 1_999_999_999m; // < 2B -> 2-step (Accounting -> Deputy Sign)
        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-snap-1", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.StepOrder == 1);
        var step2 = repository.Steps.Single(s => s.StepOrder == 2);
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);

        // Contract value changes to >= 2B AFTER submit while round is in progress
        repository.ContractValue = 2_500_000_000m;

        var d1 = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Duyệt bước 1", null),
            "idem-snap-d1", CancellationToken.None);

        Assert.Equal("step-approved", d1.Result);
        Assert.Equal(ApprovalStepStatus.Pending, step2.StepStatus);
        Assert.Equal(boardReviewer.Id, step2.AssigneeId); // Still Deputy Sign from snapshot!
        Assert.Contains(repository.Notifications, n => n.RecipientId == boardReviewer.Id);

        // Deputy approves Step 2 -> finishes directly to Approved (does NOT add Chair step!)
        var d2 = await Service().Decide(boardReviewer, Code,
            new PaymentDecisionRequest(submit.RoundId, step2.StepId, 1, "approve", "PGĐ ký duyệt", SignatureCanvas: Canvas),
            "idem-snap-d2", CancellationToken.None);
        Assert.Equal("approved", d2.Result);
        Assert.Equal("Approved", d2.Statement.Status);
    }

    [Fact]
    public async Task Legacy_v1_waiting_board_step_notifies_manager_and_remains_assignable()
    {
        var roundId = Guid.NewGuid();
        repository.Statement.Status = PaymentStatus.Submitted;
        repository.Rounds.Add(new ApprovalRound
        {
            RoundId = roundId, RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId, RecordVersion = 1, RoundNo = 1,
            SubmittedBy = creator.Id, SubmittedAt = DateTime.UtcNow, Result = ApprovalResult.Running,
            RecordSnapshot = """{"workflow":{"version":1,"stages":["Duyệt kế toán","Phê duyệt"]}}"""
        });
        var accounting = new ApprovalStep
        {
            StepId = Guid.NewGuid(), RoundId = roundId, StepOrder = 1, StepName = "Duyệt kế toán",
            StepStatus = ApprovalStepStatus.Pending, AssigneeId = otherAccountant.Id
        };
        repository.Steps.AddRange([accounting, new ApprovalStep
        {
            StepId = Guid.NewGuid(), RoundId = roundId, StepOrder = 2, StepName = "Phê duyệt",
            StepStatus = ApprovalStepStatus.NotStarted
        }]);
        await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(roundId, accounting.StepId, 1, "approve", "Đã kiểm tra"),
            "legacy-board-wait", default);
        Assert.Equal(PaymentStatus.Submitted, repository.Statement.Status);
        Assert.True(PaymentApprovalRoute.AllowsManualAssignment("BGD", 1));
        Assert.False(PaymentApprovalRoute.AllowsManualAssignment("BGD", 2));
    }

    [Fact]
    public async Task Legacy_v1_and_v2_rounds_keep_their_existing_routing_behavior_AC08()
    {
        // An in-flight legacy round with a Board assignee can still finish without a canvas.
        var v1RoundId = Guid.NewGuid();
        var v1Step1 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = v1RoundId,
            StepOrder = 1,
            StepName = "Duyệt kế toán",
            StepStatus = ApprovalStepStatus.Completed,
            Decision = ApprovalDecision.Approve,
            DecidedBy = otherAccountant.Id,
            AssigneeId = otherAccountant.Id,
            AssignedBy = accountingManager.Id,
            AssignedAt = new DateTime(2026, 12, 9, 7, 0, 0, DateTimeKind.Utc),
        };
        var v1Step2 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = v1RoundId,
            StepOrder = 2,
            StepName = "Phê duyệt",
            StepStatus = ApprovalStepStatus.Pending,
            AssigneeId = boardReviewer.Id,
            AssignedBy = boardManager.Id,
        };
        repository.Statement.Status = PaymentStatus.Submitted;
        repository.Rounds.Add(new ApprovalRound
        {
            RoundId = v1RoundId,
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RecordVersion = 1,
            RoundNo = 1,
            SubmittedBy = creator.Id,
            SubmittedAt = new DateTime(2026, 12, 9, 6, 0, 0, DateTimeKind.Utc),
            Result = ApprovalResult.Running,
            RecordSnapshot = """{"workflow":{"version":1,"stages":["Duyệt kế toán","Phê duyệt"]}}""",
        });
        repository.Steps.AddRange([v1Step1, v1Step2]);

        var approvedV1 = await Service().Decide(boardReviewer, Code,
            new PaymentDecisionRequest(v1RoundId, v1Step2.StepId, 1, "approve", "Duyệt lượt v1"),
            "idem-v1-final", CancellationToken.None);

        Assert.Equal("approved", approvedV1.Result);
        Assert.Equal(boardReviewer.Id, v1Step2.AssigneeId);
        Assert.Null(repository.CapturedCompanyCanvas);

        // 2. Legacy v2 round: MUST stay direct Board routing (NOT demoted to v1!) and route straight to snapshot targetBoardRole = BoardChair
        var v2Repo = new FakeApprovalRepository(creator, otherAccountant, accountingManager, boardReviewer, boardManager, contractValue: 1_000_000_000m);
        var v2RoundId = Guid.NewGuid();
        var v2Step1 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = v2RoundId,
            StepOrder = 1,
            StepName = "Duyệt kế toán",
            StepStatus = ApprovalStepStatus.Pending,
            AssigneeId = otherAccountant.Id,
            AssignedBy = accountingManager.Id,
            AssignedAt = new DateTime(2026, 12, 9, 7, 0, 0, DateTimeKind.Utc),
        };
        var v2Step2 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = v2RoundId,
            StepOrder = 2,
            StepName = "Ký duyệt",
            StepStatus = ApprovalStepStatus.NotStarted,
        };
        v2Repo.Statement.Status = PaymentStatus.Submitted;
        v2Repo.Rounds.Add(new ApprovalRound
        {
            RoundId = v2RoundId,
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = v2Repo.Statement.StatementId,
            RecordVersion = 1,
            RoundNo = 1,
            SubmittedBy = creator.Id,
            SubmittedAt = new DateTime(2026, 12, 9, 6, 0, 0, DateTimeKind.Utc),
            Result = ApprovalResult.Running,
            RecordSnapshot = """{"workflow":{"version":2,"routeType":"two-step","targetBoardRole":"BoardChair","stages":["Duyệt kế toán","Ký duyệt"]}}""",
        });
        v2Repo.Steps.AddRange([v2Step1, v2Step2]);

        var d1V2 = await Service(v2Repo).Decide(otherAccountant, Code,
            new PaymentDecisionRequest(v2RoundId, v2Step1.StepId, 1, "approve", "Duyệt bước 1 lượt v2", null),
            "idem-v2-d1", CancellationToken.None);

        Assert.Equal("step-approved", d1V2.Result);
        Assert.Equal(ApprovalStepStatus.Pending, v2Step2.StepStatus);
        Assert.Equal(boardManager.Id, v2Step2.AssigneeId);
        Assert.Null(v2Step2.AssignedBy);
    }

    [Fact]
    public async Task Submit_blocks_when_no_eligible_accounting_reviewer_or_no_deputy_approver_AC09()
    {
        // NVKT statement: KTT exists but no eligible accounting reviewer
        repository.HasAccountingReviewer = false;
        var preview2 = await Service().SubmitPreview(creator, Code, CancellationToken.None);
        Assert.False(preview2.CanSubmit);
        Assert.Contains(preview2.Blockers, b => b.Code == "NO_ACCOUNTING_REVIEWER");

        var ex2 = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-no-rev", CancellationToken.None));
        Assert.Equal("NO_ACCOUNTING_REVIEWER", ex2.Code);
        Assert.Equal(409, ex2.Status);
        Assert.Equal(PaymentStatus.Reconciled, repository.Statement.Status);
        Assert.Empty(repository.Rounds);

        // KTT statement (>= 2B) with active Chair but NO active Deputy -> MUST block (never skip Deputy!)
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager,
            createdByRole: UserRole.AccountingManager, contractValue: 2_500_000_000m);
        kttRepo.BoardMemberApprover = null;
        var kttSvc = Service(kttRepo);

        var preview1 = await kttSvc.SubmitPreview(accountingManager, Code, CancellationToken.None);
        Assert.False(preview1.CanSubmit);
        Assert.Contains(preview1.Blockers, b => b.Code == "NO_BOARD_APPROVER");

        var ex1 = await Assert.ThrowsAsync<BusinessException>(() =>
            kttSvc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, null), "idem-no-bgd", CancellationToken.None));
        Assert.Equal("NO_BOARD_APPROVER", ex1.Code);
        Assert.Equal(409, ex1.Status);
        Assert.Equal(PaymentStatus.Reconciled, kttRepo.Statement.Status);
        Assert.Empty(kttRepo.Rounds);
    }

    [Fact]
    public async Task Step1_approve_rolls_back_when_no_board_approver_available()
    {
        var submit = await Service().Submit(creator, Code, new PaymentSubmitRequest(1, null), "idem-rb-s", CancellationToken.None);
        var step1 = repository.Steps.Single(s => s.StepOrder == 1);
        var step2 = repository.Steps.Single(s => s.StepOrder == 2);
        repository.AssignStep(step1, otherAccountant.Id, accountingManager.Id);
        repository.BoardMemberApprover = null;

        var notifsBefore = repository.Notifications.Count;
        var historyBefore = repository.History.Count;

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code,
                new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Duyệt bước 1", null),
                "idem-rb-d1", CancellationToken.None));

        Assert.Equal("NO_BOARD_APPROVER", ex.Code);
        Assert.Equal(409, ex.Status);
        Assert.Equal(ApprovalStepStatus.Pending, step1.StepStatus);
        Assert.Null(step1.Decision);
        Assert.Equal(ApprovalStepStatus.NotStarted, step2.StepStatus);
        Assert.Null(step2.AssigneeId);
        Assert.Equal(notifsBefore, repository.Notifications.Count);
        Assert.Equal(historyBefore, repository.History.Count);
    }

    [Fact]
    public async Task Decide_rejects_assigned_board_user_whose_role_changed_away_from_snapshot_target_and_blocks_accounting_role_on_step1_board()
    {
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager,
            createdByRole: UserRole.AccountingManager, contractValue: 1_500_000_000m);
        var svc = Service(kttRepo);

        var submit = await svc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, null), "idem-role-1", CancellationToken.None);
        var step = Assert.Single(kttRepo.Steps);
        Assert.Equal(boardReviewer.Id, step.AssigneeId);

        // Assigned BoardMember promoted to BoardChair -> cannot decide Deputy-only step
        var promotedDeputy = new Actor(boardReviewer.Id, "BoardChair", boardReviewer.DepartmentId, boardReviewer.Name);
        var exPromoted = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(promotedDeputy, Code, new PaymentDecisionRequest(submit.RoundId, step.StepId, 1, "approve", "Duyệt sau khi đổi vai trò", null),
                "idem-promoted", CancellationToken.None));
        Assert.Equal("NOT_ASSIGNEE", exPromoted.Code);
        Assert.Equal(403, exPromoted.Status);

        // Even if assigned user had an Accounting role on StepOrder = 1 (Board step), step-type check rejects
        var fakeAccountant = new Actor(boardReviewer.Id, "Accountant", boardReviewer.DepartmentId, boardReviewer.Name);
        var exWrongType = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Decide(fakeAccountant, Code, new PaymentDecisionRequest(submit.RoundId, step.StepId, 1, "approve", "Sai loại bước", null),
                "idem-wrongtype", CancellationToken.None));
        Assert.Equal("NOT_ASSIGNEE", exWrongType.Code);
        Assert.Equal(403, exWrongType.Status);
    }

    [Fact]
    public async Task Board_revision_returns_to_creator_and_resubmit_preserves_saved_creator_route_even_after_role_change_AC07_AC08()
    {
        // 1. KTT statement (< 2B) returned by Deputy -> KTT demoted to Accountant -> resubmits -> STILL 1-step Deputy Sign route
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager,
            createdByRole: UserRole.AccountingManager, contractValue: 1_500_000_000m);
        var kttSvc = Service(kttRepo);

        var r1 = await kttSvc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, "Lượt 1"), "idem-k1", CancellationToken.None);
        var s1 = Assert.Single(kttRepo.Steps);
        var rev = await kttSvc.Decide(boardReviewer, Code,
            new PaymentDecisionRequest(r1.RoundId, s1.StepId, 1, "revision", "Thiếu diễn giải thuế", "Bổ sung diễn giải dòng thuế"),
            "idem-k1-rev", CancellationToken.None);
        Assert.Equal("Revision", rev.Statement.Status);
        Assert.Contains(kttRepo.Notifications, n => n.RecipientId == accountingManager.Id && n.Content.Contains("revision-requested"));

        kttRepo.Statement.Version = 2;
        kttRepo.Statement.Status = PaymentStatus.Reconciled;
        var demotedKtt = new Actor(accountingManager.Id, "Accountant", accountingManager.DepartmentId, accountingManager.Name);
        var r2 = await kttSvc.Submit(demotedKtt, Code, new PaymentSubmitRequest(2, "Lượt 2 sau khi chỉnh sửa"), "idem-k2", CancellationToken.None);
        Assert.Equal(2, r2.RoundNo);
        var r2Steps = kttRepo.Steps.Where(st => st.RoundId == r2.RoundId).ToList();
        Assert.Single(r2Steps);
        Assert.Equal(PaymentApprovalRoute.DeputySignStepName, r2Steps[0].StepName);

        // 2. Accountant statement (< 2B) -> creator promoted to KTT before submit -> STILL 2-step route (with Accounting step)
        var promotedCreator = new Actor(creator.Id, "AccountingManager", creator.DepartmentId, creator.Name);
        var promotedSubmit = await Service().Submit(promotedCreator, Code, new PaymentSubmitRequest(1, "NVKT lên KTT trình"), "idem-prom-1", CancellationToken.None);
        var promotedSteps = repository.Steps.Where(st => st.RoundId == promotedSubmit.RoundId).OrderBy(st => st.StepOrder).ToList();
        Assert.Equal(2, promotedSteps.Count);
        Assert.Equal([PaymentApprovalRoute.AccountingReviewStepName, PaymentApprovalRoute.DeputySignStepName], promotedSteps.Select(st => st.StepName));
    }

    [Fact]
    public async Task Get_redacts_contract_value_from_approval_snapshot_for_non_accounting_non_board_viewers()
    {
        repository.ContractValue = 1_800_000_000m;
        await Service().Submit(creator, Code, new PaymentSubmitRequest(1, "Trình để kiểm tra snapshot"), "idem-redact-1", CancellationToken.None);

        // Database snapshot retains full contractValue
        var rawSnapshot = Assert.Single(repository.Rounds).RecordSnapshot;
        Assert.Contains("\"contractValue\":1800000000", rawSnapshot, StringComparison.Ordinal);

        var paymentService = new PaymentService(repository, new FixedClock());
        var opsViewer = new Actor(Guid.NewGuid(), nameof(UserRole.OperationsStaff), Guid.NewGuid(), "NV Khai thác");
        var salesViewer = new Actor(Guid.NewGuid(), nameof(UserRole.SalesStaff), Guid.NewGuid(), "NV Kinh doanh");

        foreach (var viewer in new[] { opsViewer, salesViewer })
        {
            var detail = await paymentService.Get(viewer, Code, CancellationToken.None);
            var round = Assert.Single(detail.Approval!.Rounds);
            Assert.True(round.Snapshot.HasValue);
            var snap = round.Snapshot.Value;
            Assert.False(snap.TryGetProperty("contractValue", out _));
            Assert.True(snap.TryGetProperty("workflow", out var wf));
            Assert.False(wf.TryGetProperty("contractValue", out _));
            Assert.Equal("BoardMember", wf.GetProperty("targetBoardRole").GetString());
        }

        // Accounting & Board viewers keep contractValue in snapshot
        foreach (var viewer in new[] { creator, accountingManager, boardReviewer, boardManager })
        {
            var detail = await paymentService.Get(viewer, Code, CancellationToken.None);
            var round = Assert.Single(detail.Approval!.Rounds);
            var snap = round.Snapshot!.Value;
            Assert.Equal(1_800_000_000m, snap.GetProperty("contractValue").GetDecimal());
            Assert.Equal(1_800_000_000m, snap.GetProperty("workflow").GetProperty("contractValue").GetDecimal());
        }
    }

    [Fact]
    public async Task Submit_rejects_with_409_ROUTE_CHANGED_when_expected_route_key_differs_from_current_contract_value()
    {
        var kttRepo = new FakeApprovalRepository(accountingManager, otherAccountant, accountingManager, boardReviewer, boardManager, UserRole.AccountingManager, 1_999_999_999m);
        var svc = Service(kttRepo);

        var preview = await svc.SubmitPreview(accountingManager, Code, CancellationToken.None);
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputySign, preview.RouteKey);

        // Contract value crosses 2B boundary (1,999,999,999 -> 2,000,000,000) between preview and confirm
        kttRepo.ContractValue = 2_000_000_000m;

        var conflict = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, "Xác nhận theo preview cũ", ExpectedRouteKey: preview.RouteKey), "idem-drift-1", CancellationToken.None));
        Assert.Equal(409, conflict.Status);
        Assert.Equal("ROUTE_CHANGED", conflict.Code);
        Assert.Empty(kttRepo.Rounds);

        // Invalid expectedRouteKey fails 422 VALIDATION
        var invalid = await Assert.ThrowsAsync<BusinessException>(() =>
            svc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, null, ExpectedRouteKey: "UNKNOWN_ROUTE"), "idem-drift-invalid", CancellationToken.None));
        Assert.Equal(422, invalid.Status);
        Assert.Equal("VALIDATION", invalid.Code);

        // Reloading preview gives DEPUTY_CHAIR_SIGN -> submit with fresh expectedRouteKey succeeds
        var refreshed = await svc.SubmitPreview(accountingManager, Code, CancellationToken.None);
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputyChairSign, refreshed.RouteKey);
        var ok = await svc.Submit(accountingManager, Code, new PaymentSubmitRequest(1, "Xác nhận theo preview mới", ExpectedRouteKey: refreshed.RouteKey), "idem-drift-2", CancellationToken.None);
        Assert.Equal(1, ok.RoundNo);
    }

    [Fact]
    public async Task V2_snapshot_missing_target_board_role_is_rejected_without_falling_back_to_live_contract_value()
    {
        // IsAllowedRole must reject BGD on v2 when snapshotTargetBoardRole is missing
        Assert.False(PaymentApprovalRoute.IsAllowedRole("BGD", nameof(UserRole.BoardMember), workflowVersion: 2, snapshotTargetBoardRole: null));
        Assert.False(PaymentApprovalRoute.IsAllowedRole("BGD", nameof(UserRole.BoardChair), workflowVersion: 2, snapshotTargetBoardRole: null));
        // Legacy v1 continues to allow both BGD roles
        Assert.True(PaymentApprovalRoute.IsAllowedRole("BGD", nameof(UserRole.BoardMember), workflowVersion: 1, snapshotTargetBoardRole: null));
        Assert.True(PaymentApprovalRoute.IsAllowedRole("BGD", nameof(UserRole.BoardChair), workflowVersion: 1, snapshotTargetBoardRole: null));

        // Corrupt v2 round (missing workflow.targetBoardRole) -> Step 1 approve must return 409 INVALID_WORKFLOW_SNAPSHOT
        var roundId = Guid.NewGuid();
        var step1 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = roundId,
            StepOrder = 1,
            StepName = PaymentApprovalRoute.AccountingReviewStepName,
            AssigneeId = otherAccountant.Id,
            AssignedBy = accountingManager.Id,
            AssignedAt = new DateTime(2026, 12, 9, 7, 30, 0, DateTimeKind.Utc),
            StepStatus = ApprovalStepStatus.Pending,
        };
        var step2 = new ApprovalStep
        {
            StepId = Guid.NewGuid(),
            RoundId = roundId,
            StepOrder = 2,
            StepName = PaymentApprovalRoute.BoardSignApprovalStepName,
            StepStatus = ApprovalStepStatus.NotStarted,
        };
        repository.Statement.Status = PaymentStatus.Submitted;
        repository.Rounds.Add(new ApprovalRound
        {
            RoundId = roundId,
            RecordType = DocumentRecordType.PaymentStatement,
            StatementId = repository.Statement.StatementId,
            RecordVersion = 1,
            RoundNo = 1,
            SubmittedBy = creator.Id,
            SubmittedAt = new DateTime(2026, 12, 9, 7, 0, 0, DateTimeKind.Utc),
            Result = ApprovalResult.Running,
            RecordSnapshot = """{"workflow":{"version":2,"routeType":"two-step","stages":["Duyệt kế toán","Ký duyệt"]}}""",
        });
        repository.Steps.AddRange([step1, step2]);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Decide(otherAccountant, Code, new PaymentDecisionRequest(roundId, step1.StepId, 1, "approve", "Đồng ý"), "idem-corrupt-v2", CancellationToken.None));
        Assert.Equal(409, ex.Status);
        Assert.Equal("INVALID_WORKFLOW_SNAPSHOT", ex.Code);
        Assert.Equal(ApprovalStepStatus.Pending, step1.StepStatus);
        Assert.Null(step2.AssigneeId);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
    }

    internal sealed class FakeApprovalRepository : IPaymentRepository
    {
        public readonly Guid ContractId = Guid.NewGuid();
        public readonly PaymentStatement Statement;
        public readonly List<PaymentStatementLine> StatementLines;
        public readonly List<PaymentSourceLine> SourceLines;
        public PaymentPeriod Period;
        public Reconciliation? Reconciliation;
        public ChangeRequest? PendingChangeRequest;
        public PaymentDepartmentManager? AccountingManager;
        public PaymentDepartmentManager? BoardManager;
        public PaymentBoardApprover? BoardMemberApprover;
        public PaymentBoardApprover? BoardChairApprover;
        public bool HasAccountingReviewer = true;
        public decimal ContractValue;
        public PaymentStatementRef? OriginalStatement;
        public readonly List<PaymentStatementRef> AdjustedByStatements = [];
        public PaymentSigningRecord? LatestSigning;
        public readonly Dictionary<Guid, FileMetadata> Attachments = [];
        public string? CapturedCompanyCanvas { get; private set; }
        public Task CaptureBoardSigningAsync(PaymentStatement statement, ApprovalRound round, ApprovalStep step,
            Actor signer, string canvas, DateTime now, CancellationToken ct)
        {
            CapturedCompanyCanvas = canvas;
            return Task.CompletedTask;
        }
        public bool FailNextSave;
        public readonly List<MailOutbox> Outboxes = [];
        public string? CustomerEmail = "billing@saobien.example.vn";
        public readonly List<ApprovalRound> Rounds = [];
        public readonly List<ApprovalStep> Steps = [];
        public readonly List<(Guid RecipientId, Guid StatementId, string Content, string? Key)> Notifications = [];
        public readonly List<(string Action, PaymentStatus? Before, PaymentStatus After)> History = [];
        public readonly Dictionary<Guid, string> Users = [];
        private readonly Dictionary<(Guid ActorId, string Op, string Key), (string Fingerprint, JsonObject Response)> idempotency = [];

        public FakeApprovalRepository(
            Actor creator,
            Actor otherAccountant,
            Actor accountingManager,
            Actor boardReviewer,
            Actor boardManager,
            UserRole createdByRole = UserRole.Accountant,
            decimal contractValue = 1_500_000_000m)
        {
            Users[creator.Id] = creator.Name;
            Users[otherAccountant.Id] = otherAccountant.Name;
            Users[accountingManager.Id] = accountingManager.Name;
            Users[boardReviewer.Id] = boardReviewer.Name;
            Users[boardManager.Id] = boardManager.Name;

            AccountingManager = new(accountingManager.Id, accountingManager.Name, "KTOAN");
            BoardManager = new(boardManager.Id, boardManager.Name, "BGD");
            BoardMemberApprover = new(boardReviewer.Id, boardReviewer.Name, UserRole.BoardMember);
            BoardChairApprover = new(boardManager.Id, boardManager.Name, UserRole.BoardChair);
            ContractValue = contractValue;

            var priceListId = Guid.NewGuid();
            var price1 = new PaymentPrice(Guid.NewGuid(), priceListId, "BG-2026-001", 1, new DateOnly(2026, 1, 1), 650_000m, 8m);
            var volLineId = Guid.NewGuid();
            Period = new PaymentPeriod(Guid.NewGuid(), VolumeStatus.Locked, 3, "Võ Thanh Sơn", new DateTime(2026, 12, 8, 2, 0, 0, DateTimeKind.Utc));
            SourceLines =
            [
                new PaymentSourceLine(volLineId, Guid.NewGuid(), "Nâng hạ container 20ft", true, Guid.NewGuid(), "KV-CL-B1", "cont", 100m, price1),
            ];

            Statement = new PaymentStatement
            {
                StatementId = Guid.NewGuid(),
                Code = Code,
                ContractId = ContractId,
                BillingPeriod = PaymentApprovalServiceTests.Period,
                VolumePeriodId = Period.Id,
                VolumeRevision = 3,
                PriceListId = priceListId,
                Version = 1,
                CustomerNameSnapshot = "CTCP Cảng Sao Biển",
                TaxCodeSnapshot = "0315550123",
                AddressSnapshot = "Cát Lái, TP.HCM",
                RepresentativeSnapshot = "Nguyễn Văn Hải",
                Subtotal = 65_000_000m,
                TaxAmount = 5_200_000m,
                TotalAmount = 70_200_000m,
                Status = PaymentStatus.Reconciled,
                CreatedBy = creator.Id,
                CreatedByRole = createdByRole,
                CreatedAt = new DateTime(2026, 12, 8, 4, 0, 0, DateTimeKind.Utc),
            };

            StatementLines =
            [
                new PaymentStatementLine
                {
                    LineId = Guid.NewGuid(),
                    StatementId = Statement.StatementId,
                    VolumeLineId = volLineId,
                    PriceListLineId = price1.PriceListLineId,
                    Quantity = 100m,
                    UnitPrice = 650_000m,
                    Amount = 65_000_000m,
                },
            ];

            var opsLeadId = Guid.NewGuid();
            Users[opsLeadId] = "Võ Thanh Sơn";
            Reconciliation = new Reconciliation
            {
                ReconciliationId = Guid.NewGuid(),
                StatementId = Statement.StatementId,
                VolumeConfirmedBy = opsLeadId,
                VolumeConfirmedAt = new DateTime(2026, 12, 8, 5, 0, 0, DateTimeKind.Utc),
                PriceConfirmedAt = new DateTime(2026, 12, 8, 5, 30, 0, DateTimeKind.Utc),
                SentToCustomerAt = new DateTime(2026, 12, 8, 6, 0, 0, DateTimeKind.Utc),
                CustomerResult = CustomerResult.Agreed,
                CustomerFeedback = "Đồng ý số liệu kỳ 11/2026",
                CompletedAt = new DateTime(2026, 12, 8, 7, 0, 0, DateTimeKind.Utc),
            };
        }

        public void AssignStep(ApprovalStep step, Guid assigneeId, Guid assignedBy)
        {
            step.AssigneeId = assigneeId;
            step.AssignedBy = assignedBy;
            step.AssignedAt = new DateTime(2026, 12, 9, 7, 30, 0, DateTimeKind.Utc);
            step.StepStatus = ApprovalStepStatus.Pending;
        }

        public Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct) => Task.FromResult<string?>(null);

        public Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct) =>
            Task.FromResult<PaymentSource?>(new PaymentSource(
                new PaymentContract(ContractId, "HD-2026-061", ContractStatus.Active, new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31), Guid.NewGuid(),
                    new PaymentCustomer(Guid.NewGuid(), Statement.CustomerNameSnapshot, Statement.TaxCodeSnapshot, Statement.AddressSnapshot, Statement.RepresentativeSnapshot, ActiveStatus.Active, null), ContractValue),
                Period,
                SourceLines.ToList(),
                true,
                null,
                null));

        public Task<IReadOnlyDictionary<(Guid ContractId, string Period), PaymentSource>> SourcesAsync(
            IReadOnlyCollection<(Guid ContractId, string Period)> keys, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> CanReadAsAccountant(string code, Guid accountantId, CancellationToken ct) => Task.FromResult(true);

        public Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(Actor actor, PaymentListQuery query, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct)
        {
            if (Statement.Code != code) return Task.FromResult<PaymentStatementRecord?>(null);
            var lines = StatementLines.Select(l =>
            {
                var src = SourceLines.FirstOrDefault(s => s.VolumeLineId == l.VolumeLineId);
                return new PaymentStatementLineRecord(l, src?.ServiceName ?? "Dịch vụ", src?.AreaCode, src?.Unit ?? "cont", 8m);
            }).ToList();
            var issuedByName = Statement.IssuedBy is { } ib ? Users.GetValueOrDefault(ib) : null;
            return Task.FromResult<PaymentStatementRecord?>(new PaymentStatementRecord(
                Statement, "HD-2026-061", Users[Statement.CreatedBy], "BG-2026-001", 1, new DateOnly(2026, 1, 1), lines, issuedByName));
        }

        public Task<string> NextCodeAsync(int year, CancellationToken ct) => Task.FromResult(Code);

        public Task NotifyOnceAsync(IReadOnlyCollection<PaymentNotice> notices, DateTime now, CancellationToken ct) => Task.CompletedTask;

        public void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines) => throw new NotSupportedException();

        public void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after,
            string? valueBefore = null, string? valueAfter = null, string? note = null) =>
            History.Add((action, before, after));

        public Task ReplaceLinesAsync(Guid statementId, IReadOnlyList<PaymentStatementLine> lines, CancellationToken ct) =>
            Task.CompletedTask;

        public Task<PaymentReconciliationRecord?> ReconciliationAsync(Guid statementId, bool forUpdate, CancellationToken ct) =>
            Task.FromResult<PaymentReconciliationRecord?>(Reconciliation is null
                ? null
                : new PaymentReconciliationRecord(Reconciliation, null, null, null, null, null));

        public void AddReconciliation(Reconciliation reconciliation) { }
        public void RemoveReconciliation(Reconciliation reconciliation) { }
        public Task<IReadOnlyDictionary<Guid, PaymentOperationalLine>> OperationalAsync(IReadOnlyCollection<Guid> lineIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, PaymentOperationalLine>>(new Dictionary<Guid, PaymentOperationalLine>());
        public Task<IReadOnlyList<Guid>> VolumeReviewersAsync(Guid contractId, DateTime at, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)> VolumeQueueAsync(PaymentVolumeQuery query, Guid? reviewerId, DateTime at, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)>(([], 0, 0, 0));
        public Task<bool> AssignedToStatementAsync(Guid userId, Guid contractId, DateTime at, CancellationToken ct) =>
            Task.FromResult(false);
        public Task<IReadOnlyList<PaymentCustomerContact>> ContactsAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentCustomerContact>>([]);
        public void Notify(Guid recipient, Guid statementId, string text, DateTime now) =>
            Notifications.Add((recipient, statementId, text, null));

        public Task SaveAsync(CancellationToken ct)
        {
            if (FailNextSave)
            {
                FailNextSave = false;
                throw new InvalidOperationException("Simulated PostgreSQL audit_log write failure");
            }
            return Task.CompletedTask;
        }

        public Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();

        public Task<PaymentLifecycleData> LifecycleAsync(Guid statementId, bool lockRunningRound, CancellationToken ct)
        {
            var volByName = Reconciliation?.VolumeConfirmedBy is { } vb ? Users.GetValueOrDefault(vb) : null;
            var reqByName = PendingChangeRequest is { } pr ? Users.GetValueOrDefault(pr.RequestedBy) : null;
            var latestOutbox = Outboxes.LastOrDefault(o => o.PaymentStatementId == statementId);
            var pinnedId = Statement.IssuedFileId ?? latestOutbox?.SourceId;
            FileMetadata? issuedFile = null;
            if (pinnedId is { } pfId)
            {
                Attachments.TryGetValue(pfId, out issuedFile);
                if (issuedFile is null && LatestSigning?.SignedFile is { } sf && sf.Id == pfId)
                    issuedFile = sf;
            }
            return Task.FromResult(new PaymentLifecycleData(
                Reconciliation,
                volByName,
                PendingChangeRequest,
                reqByName,
                Rounds.Where(r => r.StatementId == statementId).OrderByDescending(r => r.RoundNo).ToList(),
                Steps.Where(st => Rounds.Any(r => r.RoundId == st.RoundId && r.StatementId == statementId)).OrderBy(st => st.StepOrder).ToList(),
                Users,
                OriginalStatement,
                AdjustedByStatements.ToList(),
                LatestSigning,
                latestOutbox,
                CustomerEmail,
                issuedFile));
        }

        public Task<PaymentDepartmentManager?> ActiveDepartmentManagerAsync(string departmentCode, CancellationToken ct) =>
            Task.FromResult(departmentCode switch
            {
                "KTOAN" => AccountingManager,
                "BGD" => BoardManager,
                _ => null,
            });

        public Task<PaymentBoardApprover?> ActiveBoardApproverAsync(UserRole targetRole, Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct)
        {
            var candidate = targetRole switch
            {
                UserRole.BoardChair => BoardChairApprover,
                UserRole.BoardMember => BoardMemberApprover,
                _ => null,
            };
            if (candidate is not null && (candidate.Id == excludeCreatorId || candidate.Id == excludeSubmitterId))
                return Task.FromResult<PaymentBoardApprover?>(null);
            return Task.FromResult(candidate);
        }

        public Task<bool> HasEligibleAccountingReviewerAsync(Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct) =>
            Task.FromResult(HasAccountingReviewer);

        public Task<PaymentApprovalInboxPage> ApprovalInboxAsync(Guid actorId, bool done, CancellationToken ct)
        {
            bool IsPending(ApprovalRound r, ApprovalStep st) =>
                r.Result == ApprovalResult.Running
                && Statement.Status == PaymentStatus.Submitted
                && st.AssigneeId == actorId
                && st.Decision is null
                && st.StepStatus is ApprovalStepStatus.Pending or ApprovalStepStatus.Reviewing
                && Steps.Where(p => p.RoundId == r.RoundId && p.StepOrder < st.StepOrder)
                    .All(p => p.StepStatus == ApprovalStepStatus.Completed && p.Decision == ApprovalDecision.Approve);

            bool IsProcessed(ApprovalStep st) =>
                (st.AssigneeId == actorId || st.DecidedBy == actorId)
                && st.StepStatus == ApprovalStepStatus.Completed
                && st.Decision is not null;

            var pendingCount = Steps.Count(st => Rounds.Single(r => r.RoundId == st.RoundId) is var r && IsPending(r, st));
            var processedCount = Steps.Count(IsProcessed);

            var matched = Steps
                .Where(st =>
                {
                    var r = Rounds.Single(x => x.RoundId == st.RoundId);
                    return done ? IsProcessed(st) : IsPending(r, st);
                })
                .Select(st =>
                {
                    var r = Rounds.Single(x => x.RoundId == st.RoundId);
                    return new PaymentApprovalInboxItem(
                        Statement.StatementId, Statement.Code, Statement.CustomerNameSnapshot, "HD-2026-061",
                        Statement.BillingPeriod, Statement.TotalAmount, Statement.Status.ToString(),
                        r.RoundId, r.RoundNo, st.StepId, st.StepOrder, st.StepName, st.StepStatus.ToString(),
                        st.Decision?.ToString(), st.AssignedAt, st.DecidedAt, Users[r.SubmittedBy], r.SubmittedAt,
                        PaymentApprovalRoute.Department(r.RecordSnapshot, st.StepOrder, st.StepName));
                })
                .ToList();

            return Task.FromResult(new PaymentApprovalInboxPage(matched, pendingCount, processedCount));
        }

        public void AddApprovalRound(ApprovalRound round, IReadOnlyList<ApprovalStep> steps)
        {
            Rounds.Add(round);
            Steps.AddRange(steps);
        }

        public void NotifyStatement(Guid recipientId, Guid statementId, string content, DateTime now, string? sourceEventKey = null) =>
            Notifications.Add((recipientId, statementId, content, sourceEventKey));

        public void AddIssueOutbox(MailOutbox mail) => Outboxes.Add(mail);

        public Task<MailOutbox?> LatestIssueOutboxAsync(Guid statementId, bool forUpdate, CancellationToken ct) =>
            Task.FromResult(Outboxes.LastOrDefault(o => o.PaymentStatementId == statementId));

        public Task<FileMetadata?> StatementFileAsync(Guid statementId, Guid fileId, CancellationToken ct) =>
            Task.FromResult(Attachments.GetValueOrDefault(fileId));

        public async Task<JsonObject> IdempotentAsync(Actor actor, string operation, string key, object payload, Func<Task<JsonObject>> action, CancellationToken ct)
        {
            var fp = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))));
            var k = (actor.Id, operation, key);
            if (idempotency.TryGetValue(k, out var existing))
            {
                if (!string.Equals(existing.Fingerprint, fp, StringComparison.Ordinal))
                    throw new BusinessException("IDEMPOTENCY_CONFLICT", 409);
                var clone = JsonNode.Parse(existing.Response.ToJsonString())!.AsObject();
                clone["replayed"] = true;
                return clone;
            }

            // Snapshot mutable state so simulated transaction failure rolls back statement, outboxes and history just like PostgreSQL!
            var prevStatus = Statement.Status;
            var prevLocked = Statement.IsLocked;
            var prevIssuedAt = Statement.IssuedAt;
            var prevIssuedBy = Statement.IssuedBy;
            var prevIssuedFileId = Statement.IssuedFileId;
            var prevIssuedFileSha = Statement.IssuedFileSha256;
            var prevOutboxCount = Outboxes.Count;
            var prevHistoryCount = History.Count;
            var prevNotifCount = Notifications.Count;
            var prevRoundCount = Rounds.Count;
            var prevStepCount = Steps.Count;

            try
            {
                var result = await action();
                idempotency[k] = (fp, JsonNode.Parse(result.ToJsonString())!.AsObject());
                return result;
            }
            catch
            {
                Statement.Status = prevStatus;
                Statement.IsLocked = prevLocked;
                Statement.IssuedAt = prevIssuedAt;
                Statement.IssuedBy = prevIssuedBy;
                Statement.IssuedFileId = prevIssuedFileId;
                Statement.IssuedFileSha256 = prevIssuedFileSha;
                if (Outboxes.Count > prevOutboxCount) Outboxes.RemoveRange(prevOutboxCount, Outboxes.Count - prevOutboxCount);
                if (History.Count > prevHistoryCount) History.RemoveRange(prevHistoryCount, History.Count - prevHistoryCount);
                if (Notifications.Count > prevNotifCount) Notifications.RemoveRange(prevNotifCount, Notifications.Count - prevNotifCount);
                if (Rounds.Count > prevRoundCount) Rounds.RemoveRange(prevRoundCount, Rounds.Count - prevRoundCount);
                if (Steps.Count > prevStepCount) Steps.RemoveRange(prevStepCount, Steps.Count - prevStepCount);
                throw;
            }
        }
    }
}
