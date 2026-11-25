using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;

namespace QTKD.Application.Features.Customers;

public sealed record CoordinationReplyRequest(string? Reply);

public sealed partial class CustomerService
{
    /// <summary>Requests addressed to the signed-in user's department, from any department.</summary>
    public async Task<CustomerCoordination[]> CoordinationInbox(Guid actorId, CancellationToken ct)
    {
        var user = await repository.ActiveDepartment(actorId, ct) ?? throw new BusinessException("FORBIDDEN", 403);
        return await repository.Coordinations(null, user.Department, ct);
    }

    /// <summary>Coordination of the customer's latest suspension, for the sales side that can open the customer.</summary>
    public async Task<CustomerCoordination[]> CustomerCoordination(Guid actorId, string code, CancellationToken ct)
    {
        var row = await Find(await Actor(actorId, ct), code, ct);
        var all = await repository.Coordinations(row.Id, null, ct);
        var latest = all.FirstOrDefault()?.DecisionId;
        return all.Where(c => c.DecisionId == latest).ToArray();
    }

    public async Task<CustomerCoordination> ReplyCoordination(Guid actorId, Guid id, CoordinationReplyRequest request, CancellationToken ct)
    {
        var reply = (request.Reply ?? "").Trim();
        if (reply.Length is 0 or > 4000) throw new BusinessException("VALIDATION", 400);
        await using var tx = await repository.Begin(ct);
        var user = await repository.ActiveDepartment(actorId, ct) ?? throw new BusinessException("FORBIDDEN", 403);
        await repository.LockRequest(actorId, "coordination", id.ToString("N"), ct);
        var item = (await repository.Coordinations(null, null, ct)).SingleOrDefault(c => c.Id == id)
            ?? throw new BusinessException("NOT_FOUND", 404);
        if (item.Department != user.Department) throw new BusinessException("FORBIDDEN", 403);
        if (item.Reply is not null) throw new BusinessException("ALREADY_REPLIED", 409);
        var updated = item with { Reply = reply, RepliedBy = user.Name, RepliedAt = await repository.Now(ct) };
        await repository.AddCoordination(actorId, updated, true, ct);
        await tx.Commit(ct);
        return updated;
    }
}
