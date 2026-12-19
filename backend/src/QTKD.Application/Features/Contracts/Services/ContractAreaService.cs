using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

public sealed class ContractAreaService(IContractAreaRepository repository)
{
    public Task<ContractAreaQueue> Pending(Actor actor, CancellationToken ct)
    {
        RequireManager(actor);
        return repository.PendingAsync(ct);
    }

    public Task Assign(Actor actor, string code, AssignContractAreas request, CancellationToken ct)
    {
        RequireManager(actor);
        if (request.Assignments is not { Length: > 0 and <= 500 } rows || rows.Any(r => r is null || string.IsNullOrWhiteSpace(r.AreaCode) || r.AreaCode.Length > 80) ||
            rows.DistinctBy(r => r.ItemId).Count() != rows.Length)
            throw new BusinessException("VALIDATION", 422, new { message = "Chọn khu vực cho ít nhất một dịch vụ." });
        return repository.AssignAsync(actor, code, request, ct);
    }

    private static void RequireManager(Actor actor)
    {
        if (!actor.IsOperationsManager || actor.ManagedDepartmentId != actor.DepartmentId) throw new BusinessException("FORBIDDEN", 403);
    }
}
