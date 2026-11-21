using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>
/// SYS-CTR-04 through EF Core LINQ on QtkdDbContext. Every read is filtered by the contract or by the actor's scope.
/// Writes join the transaction opened by IdempotentAsync.
/// </summary>
public partial class ContractRepository(QtkdDbContext db, TimeProvider? clock = null, IHttpContextAccessor? http = null) : IContractRepository, IContractManagementRepository
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private IQueryable<UserAccount> Users => db.Set<UserAccount>().AsNoTracking();

    private IQueryable<ApprovalRound> Rounds => db.Set<ApprovalRound>().AsNoTracking();

    private IQueryable<ApprovalStep> Steps => db.Set<ApprovalStep>().AsNoTracking();

    private IQueryable<ContractItem> Items => db.Set<ContractItem>().AsNoTracking();

    private IQueryable<Area> Areas => db.Set<Area>().AsNoTracking();

    private IQueryable<Service> Services => db.Set<Service>().AsNoTracking();

    private IQueryable<ContractCancellationRequest> CancellationRequests => db.Set<ContractCancellationRequest>().AsNoTracking();

    public async Task<JsonObject> IdempotentAsync(Actor actor, string operation, string key, object payload, Func<Task<JsonObject>> action, CancellationToken ct)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, Web))));
        while (true)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var stored = await db.Set<IdempotencyRequest>().AsNoTracking()
                .SingleOrDefaultAsync(r => r.ActorId == actor.Id && r.Operation == operation && r.Key == key, ct);
            if (stored is not null)
            {
                if (stored.Fingerprint != fingerprint)
                {
                    throw new BusinessException("IDEMPOTENCY_CONFLICT");
                }

                var response = JsonNode.Parse(stored.Response)!.AsObject();
                response["replayed"] = true;
                await tx.CommitAsync(ct);
                return response;
            }

            // The key row is written first: a concurrent request with the same key waits on it until this one ends,
            // then reads the stored response on its next pass.
            var request = new IdempotencyRequest { ActorId = actor.Id, Operation = operation, Key = key, Fingerprint = fingerprint, Response = "{}" };
            db.Add(request);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                await tx.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                continue;
            }

            var result = await action();
            request.Response = result.ToJsonString();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
    }
}
