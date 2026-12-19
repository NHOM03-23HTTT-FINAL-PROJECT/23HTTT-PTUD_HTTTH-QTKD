using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;

namespace QTKD.Application.Features.Payments;

public sealed class PaymentWorkflowService(IPaymentWorkflowRepository repository, IPaymentCancellationRepository cancellations,
    IContractFileStorage files, TimeProvider clock)
{
    public Task<PaymentLookupPage<PaymentHeader>> List(Actor actor, PaymentFilter filter, CancellationToken ct)
    {
        if (filter.Page is < 1 or > 100000 || filter.PageSize is < 1 or > 100 ||
            new[] { filter.Search, filter.Customer, filter.Contract }.Any(value => value?.Length > 250) || filter.Statuses?.Length > 20 ||
            filter.Period is not null && !DateOnly.TryParseExact(filter.Period + "-01", "yyyy-MM-dd", out _))
            throw new BusinessException("INVALID_FILTER", 422);
        return repository.List(actor, filter, ct);
    }

    public Task<PaymentLookupDetail> Detail(Actor actor, Guid id, CancellationToken ct) => repository.Detail(actor, id, ct);
    public Task<PaymentRoundDetail> Round(Actor actor, Guid id, Guid round, CancellationToken ct) => repository.Round(actor, id, round, ct);

    public async Task<(string Name, Stream Content)> File(Actor actor, Guid id, Guid file, CancellationToken ct)
    {
        var entry = await repository.File(actor, id, file, ct);
        return (entry.Name, files.Open(entry));
    }

    public async Task<IReadOnlyList<PaymentHeader>> AssignmentQueue(Actor actor, CancellationToken ct) =>
        await repository.AssignmentQueue(await RequireManager(actor, ct), ct);

    public async Task<PaymentAssignmentOptions> AssignmentOptions(Actor actor, Guid id, CancellationToken ct)
    {
        var department = await RequireManager(actor, ct);
        return await repository.WithLock(id, async statement =>
        {
            var round = await repository.RunningRound(id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            var step = PaymentApprovalRoute.Current(await repository.Steps(round.RoundId, ct));
            if (statement.Status != PaymentStatus.Submitted || step is null || step.StepStatus != ApprovalStepStatus.NotStarted ||
                step.AssigneeId.HasValue || !PaymentApprovalRoute.AllowsManualAssignment(department, PaymentApprovalRoute.WorkflowVersion(round.RecordSnapshot)) ||
                PaymentApprovalRoute.Department(round.RecordSnapshot, step.StepOrder, step.StepName) != department)
                throw new BusinessException("NOT_FOUND", 404);
            await RequireNoPendingCancellation(id, ct);
            var payment = await repository.Header(id, ct);
            var steps = await repository.DescribeSteps(round.RoundId, true, ct);
            return new PaymentAssignmentOptions(payment, steps.Where(s => s.Order < step.StepOrder).ToArray(),
                await repository.Candidates(department, statement.CreatedBy, round.SubmittedBy, null, ct));
        }, ct);
    }

    public Task<PaymentAssignment> Assign(Actor actor, Guid id, AssignPayment request, CancellationToken ct)
    {
        if (request.RoundId == Guid.Empty || request.StepId == Guid.Empty ||
            !request.TakeOwnership && (request.AssigneeId is null || request.AssigneeId == Guid.Empty) ||
            request.TakeOwnership && request.AssigneeId is Guid chosen && chosen != actor.Id)
            throw new BusinessException("INVALID_ASSIGNMENT", 422);
        var candidate = request.TakeOwnership ? actor.Id : request.AssigneeId!.Value;
        return repository.WithLock(id, async statement =>
        {
            var department = await RequireManager(actor, ct);
            var round = await repository.RunningRound(id, ct);
            if (statement.Status != PaymentStatus.Submitted || round?.RoundId != request.RoundId)
                throw new BusinessException("PAYMENT_ROUND_CLOSED");
            var steps = await repository.Steps(round.RoundId, ct);
            var step = steps.SingleOrDefault(s => s.StepId == request.StepId);
            if (step is null || !PaymentApprovalRoute.AllowsManualAssignment(department, PaymentApprovalRoute.WorkflowVersion(round.RecordSnapshot)) ||
                PaymentApprovalRoute.Department(round.RecordSnapshot, step.StepOrder, step.StepName) != department)
                throw new BusinessException("FORBIDDEN", 403);
            await RequireNoPendingCancellation(id, ct);
            if (step.AssigneeId.HasValue)
            {
                var assigned = (await repository.DescribeSteps(round.RoundId, false, ct)).Single(s => s.Id == step.StepId);
                var existing = new PaymentAssignment(id, round.RoundId, step.StepId, step.StepName,
                    step.AssigneeId.Value, assigned.Assignee ?? "", step.AssignedAt);
                if (step.AssigneeId == candidate) return existing;
                throw new BusinessException("PAYMENT_STEP_ALREADY_ASSIGNED", details: existing);
            }
            if (PaymentApprovalRoute.Current(steps) != step || step.StepStatus != ApprovalStepStatus.NotStarted || step.Decision.HasValue)
                throw new BusinessException("PAYMENT_STEP_NOT_READY");
            var assignee = (await repository.Candidates(department, statement.CreatedBy, round.SubmittedBy, candidate, ct))
                .SingleOrDefault() ?? throw new BusinessException("PAYMENT_ASSIGNEE_INELIGIBLE", 422);
            var now = clock.GetUtcNow().UtcDateTime;
            step.AssigneeId = assignee.Id;
            step.AssignedBy = actor.Id;
            step.AssignedAt = now;
            step.StepStatus = ApprovalStepStatus.Pending;
            repository.Audit(id, actor.Id, "PAYMENT_APPROVER_ASSIGNED", now, "NotStarted", "Pending",
                details: new { round.RoundId, step.StepId, assignee.Id });
            repository.Notify(id, assignee.Id, $"payment:assignment:{step.StepId:D}",
                NotificationKinds.Assigned(step.StepName, statement.Code), now);
            return new PaymentAssignment(id, round.RoundId, step.StepId, step.StepName, assignee.Id, assignee.Name, now);
        }, ct);
    }

    private async Task RequireNoPendingCancellation(Guid id, CancellationToken ct)
    {
        if (await cancellations.HasPendingCancellationAsync(id, ct))
            throw new BusinessException("CANCELLATION_PENDING");
    }

    private async Task<string> RequireManager(Actor actor, CancellationToken ct)
    {
        var department = actor.Role switch
        {
            "AccountingManager" => "KTOAN",
            "BoardChair" => "BGD",
            _ => null
        };
        if (department is null || await repository.ManagedApprovalDepartment(actor.Id, ct) != department)
            throw new BusinessException("FORBIDDEN", 403);
        return department;
    }
}
