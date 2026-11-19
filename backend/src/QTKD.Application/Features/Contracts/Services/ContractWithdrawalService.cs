using System.Text.Json;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Contracts;

public sealed record RequestWithdrawal(int BaseVersion, string? Reason);
public sealed record ConfirmWithdrawal(Guid RoundId, int BaseVersion, bool Approve, string? Comment);

public sealed class ContractWithdrawalService(IContractRepository contracts, IContractManagementRepository management,
    IContractWithdrawalRepository repository, TimeProvider clock)
{
    private static ApprovalRoundRecord? Eligible(ContractRecord d)
    {
        var round = d.Rounds.LastOrDefault(r => r.Result == "Running");
        var first = round?.Steps.OrderBy(s => s.Order).FirstOrDefault();
        return d.Status == "Submitted" && round?.RecordVersion == d.Version && first is { AcceptedAt: null, Decision: null, Status: "Pending" } ? round : null;
    }
    public async Task<object> Get(Actor actor, string code, CancellationToken ct)
    {
        var d = await contracts.FindLifecycleAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var requests = await repository.RequestsAsync(d.Id, ct);
        var eligible = Eligible(d);
        var pending = requests.FirstOrDefault(r => r.Status == ChangeRequestStatus.Pending);
        return new { roundId = eligible?.Id, version = d.Version,
            canRequest = eligible != null && actor.IsSalesStaff && actor.Id == d.OwnerId && pending == null && !await contracts.HasPendingCancellationAsync(d.Id, ct),
            canConfirm = eligible?.Steps.First().AssigneeId == actor.Id && actor.Role == "SalesManager" && actor.ManagedDepartmentId == d.OwningDepartmentId && pending != null,
            requests = requests.Select(r => new { id = r.RequestId, r.Reason, r.RequestedAt, status = r.Status.ToString(), r.ApproverComment, r.DecidedAt }) };
    }
    public Task<JsonObject> Request(Actor actor, string code, RequestWithdrawal input, string key, CancellationToken ct) =>
        contracts.IdempotentAsync(actor, $"contracts:{code}:withdraw-request", ContractService.Key(key), input, async () =>
        {
            var d = await management.LockLifecycleAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            if (!await management.CanCancelAsync(actor, false, ct)) throw new BusinessException("FORBIDDEN", 403);
            ContractRules.RequireOwner(actor, d.OwnerId); ContractRules.RequireVersion(d.Version, input.BaseVersion);
            var round = Eligible(d) ?? throw new BusinessException("WITHDRAWAL_TOO_LATE");
            if (await contracts.HasPendingCancellationAsync(d.Id, ct)) throw new BusinessException("CANCELLATION_PENDING");
            if ((await repository.RequestsAsync(d.Id, ct)).Any(r => r.Status == ChangeRequestStatus.Pending)) throw new BusinessException("WITHDRAWAL_PENDING");
            var reason = (input.Reason ?? "").Trim();
            if (reason.Length > 4000) throw new BusinessException("VALIDATION", 422);
            var id = Guid.NewGuid();
            await repository.AddAsync(new ChangeRequest { RequestId = id, RequestType = ChangeRequestType.Withdrawal, RecordType = DocumentRecordType.Contract,
                ContractId = d.Id, Reason = reason.Length == 0 ? "Yêu cầu rút hồ sơ trước khi rà soát." : reason,
                RequestedBy = actor.Id, RequestedAt = clock.GetUtcNow().UtcDateTime, Status = ChangeRequestStatus.Pending }, ct);
            await contracts.NotifyAsync(round.Steps.OrderBy(s => s.Order).First().AssigneeId!.Value, d.Id, $"Người phụ trách yêu cầu rút hồ sơ {code}. {reason}", ct);
            await Audit(actor, d, "WITHDRAWAL_REQUESTED", id, reason, ct);
            return new JsonObject { ["requestId"] = id.ToString(), ["replayed"] = false };
        }, ct);
    public Task<JsonObject> Confirm(Actor actor, string code, Guid id, ConfirmWithdrawal input, string key, CancellationToken ct) =>
        contracts.IdempotentAsync(actor, $"contracts:{code}:withdraw:{id}:decision", ContractService.Key(key), input, async () =>
        {
            var d = await management.LockLifecycleAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
            if (!await management.CanCancelAsync(actor, true, ct)) throw new BusinessException("FORBIDDEN", 403);
            ContractRules.RequireVersion(d.Version, input.BaseVersion);
            var r = (await repository.RequestsAsync(d.Id, ct)).SingleOrDefault(r => r.RequestId == id && r.Status == ChangeRequestStatus.Pending)
                ?? throw new BusinessException("STEP_DONE");
            var round = Eligible(d) ?? throw new BusinessException("WITHDRAWAL_TOO_LATE");
            if (round.Id != input.RoundId) throw new BusinessException("STEP_DONE");
            if (actor.Role != "SalesManager" || actor.ManagedDepartmentId != d.OwningDepartmentId || round.Steps.OrderBy(s => s.Order).First().AssigneeId != actor.Id)
                throw new BusinessException("NOT_ASSIGNEE", 403);
            if (await contracts.HasPendingCancellationAsync(d.Id, ct)) throw new BusinessException("CANCELLATION_PENDING");
            var comment = input.Approve ? (input.Comment ?? "").Trim() : ContractValidator.Reason(input.Comment);
            if (comment.Length > 4000) throw new BusinessException("VALIDATION", 422);
            await repository.DecideAsync(id, actor.Id, input.Approve, comment, ct);
            if (input.Approve) await repository.ReturnDraftAsync(d.Id, round.Id, ct);
            await contracts.NotifyAsync(r.RequestedBy, d.Id, $"Yêu cầu rút {code}: {(input.Approve ? "đã hoàn trả về Dự thảo" : "không chấp thuận")}. {comment}", ct);
            await Audit(actor, d, input.Approve ? "WITHDRAWAL_RETURNED" : "WITHDRAWAL_DECLINED", id, comment, ct);
            return new JsonObject { ["replayed"] = false };
        }, ct);
    private Task Audit(Actor actor, ContractRecord d, string action, Guid id, string note, CancellationToken ct) =>
        contracts.AuditAsync(d.Id, action, actor.Id, d.Status, action == "WITHDRAWAL_RETURNED" ? "Draft" : d.Status, null,
            JsonSerializer.SerializeToNode(new { requestId = id, actor.Name })!.AsObject(), note, ct);
}
