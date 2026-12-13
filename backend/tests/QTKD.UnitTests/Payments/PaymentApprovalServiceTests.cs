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

    private PaymentApprovalService Service()
    {
        var clock = new FixedClock();
        return new PaymentApprovalService(repository, new PaymentService(repository, clock), new WorkflowEngine(), clock);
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
        Assert.Equal(["Duyệt kế toán", "Phê duyệt"], repository.Steps.OrderBy(s => s.StepOrder).Select(s => s.StepName));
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
        var preview = await Service().SubmitPreview(otherAccountant, Code, CancellationToken.None);
        Assert.False(preview.CanSubmit);
        Assert.Contains(preview.Blockers, b => b.Code == "NOT_STATEMENT_CREATOR");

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

        // Step 1 approve (A10)
        var d1 = await Service().Decide(otherAccountant, Code,
            new PaymentDecisionRequest(submit.RoundId, step1.StepId, 1, "approve", "Đã kiểm tra khớp sản lượng và đơn giá", null),
            "idem-d1", CancellationToken.None);

        Assert.Equal("step1-approved", d1.Result);
        Assert.Equal("Submitted", d1.Statement.Status);
        Assert.Equal(ApprovalStepStatus.Completed, step1.StepStatus);
        Assert.Equal(ApprovalDecision.Approve, step1.Decision);
        Assert.Equal(ApprovalStepStatus.NotStarted, step2.StepStatus);
        Assert.Contains(repository.Notifications, n => n.RecipientId == boardManager.Id && n.Content.Contains("Phê duyệt"));
        Assert.Contains(repository.Notifications, n => n.RecipientId == creator.Id && n.Content.Contains("Duyệt kế toán"));

        // Simulate SYS-PAY-16 assignment of Step 2 to boardReviewer
        repository.AssignStep(step2, boardReviewer.Id, boardManager.Id);

        // Step 2 approve -> Approved, internal notification ONLY to submitting accountant (no customer outbox)
        var notifCountBeforeStep2 = repository.Notifications.Count;
        var d2 = await Service().Decide(boardReviewer, Code,
            new PaymentDecisionRequest(submit.RoundId, step2.StepId, 1, "approve", "Đồng ý phê duyệt bảng thanh toán", null),
            "idem-d2", CancellationToken.None);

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
        Assert.Equal("step1-approved", decided.Result);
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
        public PaymentStatementRef? OriginalStatement;
        public readonly List<PaymentStatementRef> AdjustedByStatements = [];
        public PaymentSigningRecord? LatestSigning;
        public readonly Dictionary<Guid, FileMetadata> Attachments = [];
        public bool FailNextSave;
        public readonly List<MailOutbox> Outboxes = [];
        public string? CustomerEmail = "billing@saobien.example.vn";
        public readonly List<ApprovalRound> Rounds = [];
        public readonly List<ApprovalStep> Steps = [];
        public readonly List<(Guid RecipientId, Guid StatementId, string Content, string? Key)> Notifications = [];
        public readonly List<(string Action, PaymentStatus? Before, PaymentStatus After)> History = [];
        public readonly Dictionary<Guid, string> Users = [];
        private readonly Dictionary<(Guid ActorId, string Op, string Key), (string Fingerprint, JsonObject Response)> idempotency = [];

        public FakeApprovalRepository(Actor creator, Actor otherAccountant, Actor accountingManager, Actor boardReviewer, Actor boardManager)
        {
            Users[creator.Id] = creator.Name;
            Users[otherAccountant.Id] = otherAccountant.Name;
            Users[accountingManager.Id] = accountingManager.Name;
            Users[boardReviewer.Id] = boardReviewer.Name;
            Users[boardManager.Id] = boardManager.Name;

            AccountingManager = new(accountingManager.Id, accountingManager.Name, "KTOAN");
            BoardManager = new(boardManager.Id, boardManager.Name, "BGD");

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
                    new PaymentCustomer(Guid.NewGuid(), Statement.CustomerNameSnapshot, Statement.TaxCodeSnapshot, Statement.AddressSnapshot, Statement.RepresentativeSnapshot, ActiveStatus.Active, null)),
                Period,
                SourceLines.ToList(),
                true,
                null,
                null));

        public Task<IReadOnlyDictionary<(Guid ContractId, string Period), PaymentSource>> SourcesAsync(
            IReadOnlyCollection<(Guid ContractId, string Period)> keys, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> CanReadAsAccountant(string code, Guid accountantId, CancellationToken ct) => Task.FromResult(true);

        public Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(PaymentListQuery query, CancellationToken ct, Actor? actor = null) =>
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
                        st.Decision?.ToString(), st.AssignedAt, st.DecidedAt, Users[r.SubmittedBy], r.SubmittedAt);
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
