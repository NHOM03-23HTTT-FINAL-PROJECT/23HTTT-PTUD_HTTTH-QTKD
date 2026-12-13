using System.Reflection;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentWorkflowAssignmentTests
{
    [Theory]
    [InlineData("KTOAN", 1, true)]
    [InlineData("BGD", 2, false)]
    public async Task Department_head_assigns_the_current_step_and_records_the_handoff(
        string department, int order, bool takeOwnership)
    {
        var fixture = new Fixture(department, accountingComplete: order == 2);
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
        public readonly Guid EligibleReviewer = Guid.NewGuid();
        public readonly PaymentWorkflowService Service;
        public string? AuditAction { get; private set; }
        public Guid? NotifiedReviewer { get; private set; }

        public Fixture(string department, bool accountingComplete = false)
        {
            Manager = new Actor(Guid.NewGuid(), department == "KTOAN" ? "AccountingManager" : "BoardChair",
                Guid.NewGuid(), "Department head");
            Steps =
            [
                new ApprovalStep
                {
                    RoundId = Round.RoundId,
                    StepId = Guid.NewGuid(),
                    StepOrder = 1,
                    StepStatus = accountingComplete ? ApprovalStepStatus.Completed : ApprovalStepStatus.NotStarted,
                    Decision = accountingComplete ? ApprovalDecision.Approve : null
                },
                new ApprovalStep { RoundId = Round.RoundId, StepId = Guid.NewGuid(), StepOrder = 2 }
            ];

            var repository = DispatchProxy.Create<IPaymentWorkflowRepository, RepositoryDouble>();
            ((RepositoryDouble)(object)repository).Handler = (method, args) => method.Name switch
            {
                nameof(IPaymentWorkflowRepository.WithLock) =>
                    ((Func<PaymentStatement, Task<PaymentAssignment>>)args[1]!)(Statement),
                nameof(IPaymentWorkflowRepository.ManagedApprovalDepartment) => Task.FromResult<string?>(department),
                nameof(IPaymentWorkflowRepository.RunningRound) => Task.FromResult<ApprovalRound?>(Round),
                nameof(IPaymentWorkflowRepository.Steps) => Task.FromResult<IReadOnlyList<ApprovalStep>>(Steps),
                nameof(IPaymentWorkflowRepository.Candidates) => Candidates(department, args),
                nameof(IPaymentWorkflowRepository.Audit) => RecordAudit((string)args[2]!),
                nameof(IPaymentWorkflowRepository.Notify) => RecordNotification((Guid)args[1]!),
                _ => throw new InvalidOperationException($"Unexpected repository method {method.Name}")
            };
            Service = new(repository, null!, TimeProvider.System);
        }

        private Task<IReadOnlyList<Assignee>> Candidates(string department, object?[] args)
        {
            Assert.Equal(department, args[0]);
            Assert.Equal(Statement.CreatedBy, args[1]);
            Assert.Equal(Round.SubmittedBy, args[2]);
            var requested = (Guid)args[3]!;
            IReadOnlyList<Assignee> matches = requested == Manager.Id || requested == EligibleReviewer
                ? [new(requested, "Reviewer", department == "KTOAN" ? "Accountant" : "BoardMember")]
                : [];
            return Task.FromResult(matches);
        }

        private object? RecordAudit(string action)
        {
            AuditAction = action;
            return null;
        }

        private object? RecordNotification(Guid reviewer)
        {
            NotifiedReviewer = reviewer;
            return null;
        }
    }

    public class RepositoryDouble : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args!);
    }
}
