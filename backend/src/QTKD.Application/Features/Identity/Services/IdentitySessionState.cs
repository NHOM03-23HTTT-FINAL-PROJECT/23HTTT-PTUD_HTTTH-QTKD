using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Identity;

internal static class IdentitySessionState
{
    public static void Revoke(LoginSession session, SessionEndReason reason, string detail)
    {
        session.IsRevoked = true;
        session.EndReason = reason;
        session.RevocationReason = detail;
    }

    public static async Task RevokeSessions(this IIdentityRepository repository, Guid userId, string reason,
        CancellationToken ct, Guid? except = null)
    {
        foreach (var session in await repository.ListRevocableSessions(userId, except, ct))
            Revoke(session, SessionEndReason.Revoked, reason);
    }
}
