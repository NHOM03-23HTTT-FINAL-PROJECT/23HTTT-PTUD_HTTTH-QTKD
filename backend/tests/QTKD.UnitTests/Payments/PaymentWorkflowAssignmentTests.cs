using System.Reflection;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentWorkflowAssignmentTests
{
    [Theory]
    [InlineData("KTOAN", 1, true, 1)]
    [InlineData("BGD", 2, false, 1)]
    [InlineData("KTOAN", 1, false, 3)]
    [InlineData("KTOAN", 1, true, 3)]
    public async Task Department_head_assigns_the_current_step_and_records_the_handoff(
        string department, int order, bool takeOwnership, int workflowVersion)
    {
        var fixture = new Fixture(department, accountingComplete: order == 2, workflowVersion: workflowVersion);
        var step = fixture.Steps[order - 1];
        var candidate = takeOwnership ? fixture.Manager.Id : fixture.EligibleReviewer;

        var assigned = await fixture.Service.Assign(fixture.Manager, fixture.Statement.StatementId,
            new(fixture.Round.RoundId, step.StepId, takeOwnership ? null : candidate, takeOwnership), CancellationToken.None);

        Assert.Equal(candidate, assigned.AssigneeId);
        Assert.Equal(assigned.AssigneeId, step.AssigneeId);
        Assert.Equal(fixture.Manager.Id, step.AssignedBy);
        Assert.Equal(assigned.AssignedAt, step.AssignedAt);
        Assert.NotNull(step.AssignedAt);
        Assert.Equal(ApprovalStepStatus.Pending, step.StepStatus);
        Assert.Equal("PAYMENT_APPROVER_ASSIGNED", fixture.AuditAction);
        Assert.Equal(candidate, fixture.NotifiedReviewer);
    }

    [Theory]
    [InlineData("KTOAN", 2, "FORBIDDEN")]
    [InlineData("BGD", 2, "PAYMENT_STEP_NOT_READY")]
    [InlineData("KTOAN", 1, "PAYMENT_ASSIGNEE_INELIGIBLE")]
    public async Task Rejected_assignment_leaves_steps_and_notifications_unchanged(
        string department, int order, string expectedCode)
    {
        var fixture = new Fixture(department);
        var step = fixture.Steps[order - 1];

        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Assign(
            fixture.Manager, fixture.Statement.StatementId,
            new(fixture.Round.RoundId, step.StepId, fixture.Statement.CreatedBy), CancellationToken.None));

        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(ApprovalStepStatus.NotStarted, step.StepStatus);
        Assert.Null(step.AssigneeId);
        Assert.Null(fixture.AuditAction);
        Assert.Null(fixture.NotifiedReviewer);
    }

    [Fact]
    public async Task Retry_returns_existing_assignment_and_attempt_to_replace_it_conflicts()
    {
        var fixture = new Fixture("KTOAN", workflowVersion: 3);
        var request = fixture.Request();
        var first = await fixture.Service.Assign(fixture.Manager, fixture.Statement.StatementId, request, default);
        var replay = await fixture.Service.Assign(fixture.Manager, fixture.Statement.StatementId, request, default);

        Assert.Equal(first, replay);

        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Assign(
            fixture.Manager, fixture.Statement.StatementId, request with { AssigneeId = fixture.Manager.Id }, default));
        Assert.Equal(409, error.Status);
        Assert.Equal("PAYMENT_STEP_ALREADY_ASSIGNED", error.Code);
        Assert.Equal(first, Assert.IsType<PaymentAssignment>(error.Details));
        Assert.Equal(fixture.EligibleReviewer, fixture.Steps[0].AssigneeId);
        Assert.Equal(1, fixture.AuditCount);
        Assert.Equal(1, fixture.NotificationCount);
    }

    [Fact]
    public async Task User_who_does_not_manage_an_approval_department_cannot_assign()
    {
        var fixture = new Fixture(null, workflowVersion: 3);

        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Assign(
            fixture.Manager, fixture.Statement.StatementId, fixture.Request(), default));
        Assert.Equal(403, error.Status);
        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Null(fixture.Steps[0].AssigneeId);
        Assert.Equal(0, fixture.AuditCount);
        Assert.Equal(0, fixture.NotificationCount);
    }

    [Theory]
    [InlineData(false, PaymentStatus.Submitted)]
    [InlineData(true, PaymentStatus.Approved)]
    public async Task Ended_round_or_statement_leaving_submitted_rejects_assignment(bool running, PaymentStatus status)
    {
        var fixture = new Fixture("KTOAN", workflowVersion: 3) { HasRunningRound = running };
        fixture.Statement.Status = status;

        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Assign(
            fixture.Manager, fixture.Statement.StatementId, fixture.Request(), default));
        Assert.Equal(409, error.Status);
        Assert.Equal("PAYMENT_ROUND_CLOSED", error.Code);
        Assert.Null(fixture.Steps[0].AssigneeId);
        Assert.Equal(0, fixture.AuditCount);
        Assert.Equal(0, fixture.NotificationCount);
    }

    [Fact]
    public async Task Accounting_assignment_options_return_eligible_candidates()
    {
        var fixture = new Fixture("KTOAN", workflowVersion: 3);
        var options = await fixture.Service.AssignmentOptions(fixture.Manager, fixture.Statement.StatementId, default);

        Assert.Equal(fixture.Statement.StatementId, options.Payment.Id);
        Assert.Equal(new[] { fixture.EligibleReviewer, fixture.Manager.Id }.Order(), options.Candidates.Select(c => c.Id).Order());
        Assert.Empty(options.PreviousSteps);
    }

    [Fact]
    public async Task Accounting_assignment_options_hide_already_assigned_steps()
    {
        var fixture = new Fixture("KTOAN", workflowVersion: 3);
        fixture.Steps[0].AssigneeId = fixture.EligibleReviewer;
        fixture.Steps[0].StepStatus = ApprovalStepStatus.Pending;

        var error = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.AssignmentOptions(
            fixture.Manager, fixture.Statement.StatementId, default));
        Assert.Equal(404, error.Status);
        Assert.Equal("NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task Board_chair_can_assign_a_legacy_round_but_cannot_assign_a_modern_round()
    {
        var legacy = new Fixture("BGD", accountingComplete: true);
        var options = await legacy.Service.AssignmentOptions(legacy.Manager, legacy.Statement.StatementId, default);
        Assert.NotEmpty(options.Candidates);

        var modern = new Fixture("BGD", accountingComplete: true, workflowVersion: 3);
        var error = await Assert.ThrowsAsync<BusinessException>(() => modern.Service.Assign(
            modern.Manager, modern.Statement.StatementId,
            new(modern.Round.RoundId, modern.Steps[1].StepId, modern.EligibleReviewer), default));
        Assert.Equal("FORBIDDEN", error.Code);
    }

    [Fact]
    public async Task Pending_cancellation_blocks_options_and_assignment_without_sending_a_notification()
    {
        var fixture = new Fixture("KTOAN", workflowVersion: 3) { PendingCancellation = true };

        var options = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.AssignmentOptions(
            fixture.Manager, fixture.Statement.StatementId, default));
        var assignment = await Assert.ThrowsAsync<BusinessException>(() => fixture.Service.Assign(
            fixture.Manager, fixture.Statement.StatementId, fixture.Request(), default));

        Assert.All(new[] { options, assignment }, error =>
        {
            Assert.Equal(409, error.Status);
            Assert.Equal("CANCELLATION_PENDING", error.Code);
        });
        Assert.Null(fixture.Steps[0].AssigneeId);
        Assert.Equal(ApprovalStepStatus.NotStarted, fixture.Steps[0].StepStatus);
        Assert.Equal(0, fixture.AuditCount);
        Assert.Equal(0, fixture.NotificationCount);
    }

    private sealed class Fixture
    {
        public readonly Actor Manager;
        public readonly PaymentStatement Statement = new()
        {
            StatementId = Guid.NewGuid(),
            CreatedBy = Guid.NewGuid(),
            Status = PaymentStatus.Submitted
        };
        public readonly ApprovalRound Round = new()
        {
            RoundId = Guid.NewGuid(),
            SubmittedBy = Guid.NewGuid(),
            RecordSnapshot = """{"workflow":{"stages":["Accountant","BoardMember"]}}"""
        };
        public readonly ApprovalStep[] Steps;
        private bool insideLock;
        public readonly Guid EligibleReviewer = Guid.NewGuid();
        public readonly PaymentWorkflowService Service;
        public string? AuditAction { get; private set; }
        public Guid? NotifiedReviewer { get; private set; }
        public int AuditCount { get; private set; }
        public int NotificationCount { get; private set; }
        public bool HasRunningRound { get; init; } = true;
        public bool PendingCancellation { get; init; }

        public Fixture(string? department, bool accountingComplete = false, int workflowVersion = 1)
        {
            Manager = new Actor(Guid.NewGuid(), department switch
            {
                "KTOAN" => "AccountingManager", "BGD" => "BoardChair", _ => "Accountant"
            }, Guid.NewGuid(), "Department head");
            if (workflowVersion == 3)
            {
                Round.RecordSnapshot = """
                    {"workflow":{"version":3,"stages":[
                        {"order":1,"type":"AccountingReview","department":"KTOAN","role":"Accountant","requiresSignature":false},
                        {"order":2,"type":"BoardSignApproval","department":"BGD","role":"BoardMember","requiresSignature":true}
                    ]}}
                    """;
            }
            Steps =
            [
                new ApprovalStep
                {
                    RoundId = Round.RoundId,
                    StepId = Guid.NewGuid(),
                    StepOrder = 1,
                    StepName = "Duyệt kế toán",
                    Comment = accountingComplete ? "Đã kiểm tra số liệu" : null,
                    StepStatus = accountingComplete ? ApprovalStepStatus.Completed : ApprovalStepStatus.NotStarted,
                    Decision = accountingComplete ? ApprovalDecision.Approve : null
                },
                new ApprovalStep { RoundId = Round.RoundId, StepId = Guid.NewGuid(), StepOrder = 2, StepName = "Phê duyệt" }
            ];

            var repository = DispatchProxy.Create<IPaymentWorkflowRepository, RepositoryDouble>();
            ((RepositoryDouble)(object)repository).Handler = (method, args) => method.Name switch
            {
                nameof(IPaymentWorkflowRepository.WithLock) => args[1] switch
                {
                    Func<PaymentStatement, Task<PaymentAssignment>> assign => Lock(assign),
                    Func<PaymentStatement, Task<PaymentAssignmentOptions>> options => Lock(options),
                    _ => throw new InvalidOperationException("Unexpected lock callback")
                },
                nameof(IPaymentWorkflowRepository.ManagedApprovalDepartment) => Task.FromResult<string?>(department),
                nameof(IPaymentWorkflowRepository.RunningRound) => Task.FromResult(HasRunningRound ? Round : null),
                nameof(IPaymentWorkflowRepository.Header) => Task.FromResult(new PaymentHeader(Statement.StatementId,
                    "KH-001", "Khách hàng", "HD-001", "2026-12", 0, Statement.Status, PendingCancellation,
                    DateTime.UnixEpoch, null, Statement.Code)),
                nameof(IPaymentWorkflowRepository.DescribeSteps) => DescribeSteps((bool)args[1]!),
                nameof(IPaymentWorkflowRepository.Steps) => Task.FromResult<IReadOnlyList<ApprovalStep>>(Steps),
                nameof(IPaymentWorkflowRepository.Candidates) => Candidates(department, args),
                nameof(IPaymentWorkflowRepository.Audit) => RecordAudit((string)args[2]!),
                nameof(IPaymentWorkflowRepository.Notify) => RecordNotification((Guid)args[1]!),
                _ => throw new InvalidOperationException($"Unexpected repository method {method.Name}")
            };
            var cancellations = DispatchProxy.Create<IPaymentCancellationRepository, RepositoryDouble>();
            ((RepositoryDouble)(object)cancellations).Handler = (method, args) =>
            {
                Assert.Equal(nameof(IPaymentCancellationRepository.HasPendingCancellationAsync), method.Name);
                Assert.Equal(Statement.StatementId, args[0]);
                Assert.True(insideLock);
                return Task.FromResult(PendingCancellation);
            };
            Service = new(repository, cancellations, null!, TimeProvider.System);
        }

        public AssignPayment Request() => new(Round.RoundId, Steps[0].StepId, EligibleReviewer);

        private async Task<T> Lock<T>(Func<PaymentStatement, Task<T>> callback)
        {
            insideLock = true;
            try { return await callback(Statement); }
            finally { insideLock = false; }
        }

        private Task<IReadOnlyList<PaymentStep>> DescribeSteps(bool includeComments) =>
            Task.FromResult<IReadOnlyList<PaymentStep>>(Steps
                .Select(step => new PaymentStep(step.StepId, step.StepName, step.StepOrder, step.StepStatus.ToString(),
                    step.AssigneeId, step.AssigneeId.HasValue ? "Reviewer" : null, null, step.AssignedAt,
                    step.AcceptedAt, step.Decision?.ToString(), null, step.DecidedAt, includeComments ? step.Comment : null))
                .ToArray());

        private Task<IReadOnlyList<Assignee>> Candidates(string? department, object?[] args)
        {
            Assert.Equal(department, args[0]);
            Assert.Equal(Statement.CreatedBy, args[1]);
            Assert.Equal(Round.SubmittedBy, args[2]);
            Assignee[] eligible =
            [
                new(EligibleReviewer, "Reviewer", department == "KTOAN" ? "Accountant" : "BoardMember"),
                new(Manager.Id, "Department head", Manager.Role)
            ];
            return Task.FromResult<IReadOnlyList<Assignee>>(
                args[3] is Guid requested ? eligible.Where(candidate => candidate.Id == requested).ToArray() : eligible);
        }

        private object? RecordAudit(string action)
        {
            AuditAction = action;
            AuditCount++;
            return null;
        }

        private object? RecordNotification(Guid reviewer)
        {
            NotifiedReviewer = reviewer;
            NotificationCount++;
            return null;
        }
    }

    public class RepositoryDouble : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args!);
    }
}
