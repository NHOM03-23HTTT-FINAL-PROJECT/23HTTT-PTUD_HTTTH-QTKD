using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Customers;

public sealed partial class CustomerService
{
    private async Task<bool> CanChangeStatus(CustomerActor actor, CancellationToken ct) =>
        actor.Role == UserRole.SalesManager && await repository.HasPermission(actor.Role, "customers.change-status", ct);

    private async Task RequireStatusPermission(CustomerActor actor, CancellationToken ct)
    {
        if (!await CanChangeStatus(actor, ct)) throw new BusinessException("FORBIDDEN", 403);
    }

    public async Task<CustomerStatusPermissions> GetStatusPermissions(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        await Find(actor, code, ct);
        var allowed = await CanChangeStatus(actor, ct);
        return new(allowed, allowed);
    }
}
