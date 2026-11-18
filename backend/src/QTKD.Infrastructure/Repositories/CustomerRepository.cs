using System.Data;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Npgsql;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Customers;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using DbUser = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.Infrastructure.Repositories;

/// <summary>
/// Customer persistence through the request-scoped QtkdDbContext. SQL is limited
/// to PostgreSQL locks and the database clock; CRUD, scope and paging use EF LINQ.
/// </summary>
public sealed partial class CustomerRepository(QtkdDbContext db, IOptionsMonitor<TokenOptions> tokens, IHttpContextAccessor? http = null) : ICustomerRepository
{
    private IQueryable<DbUser> Users => db.Set<DbUser>().AsNoTracking();
    private IQueryable<Customer> Customers => db.Set<Customer>().AsNoTracking();
    private IQueryable<Customer> Scoped(Guid department) =>
        Customers.Where(c => Users.Any(u => u.UserId == c.AccountManagerId && u.DepartmentId == department));
    private sealed class Transaction(QtkdDbContext context, IDbContextTransaction transaction) : ICustomerTransaction
    {
        public Task Commit(CancellationToken ct) => transaction.CommitAsync(ct);
        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            context.ChangeTracker.Clear();
        }
    }
    public async Task<ICustomerTransaction> Begin(CancellationToken ct, bool repeatableRead = false) =>
        new Transaction(db, await db.Database.BeginTransactionAsync(repeatableRead ? IsolationLevel.RepeatableRead : IsolationLevel.ReadCommitted, ct));
    public Task<DateTime> Now(CancellationToken ct) => db.Database.IsNpgsql()
        ? db.Database.SqlQuery<DateTime>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync(ct)
        : Task.FromResult(DateTime.UtcNow);
    public Task<CustomerActor?> Actor(Guid id, CancellationToken ct) =>
        (from u in Users join d in db.Set<Department>() on u.DepartmentId equals d.DepartmentId
         where u.UserId == id && u.Status == UserStatus.Active && d.Code == "KD"
         select new CustomerActor(u.UserId, u.DepartmentId, u.Role, u.FullName)).SingleOrDefaultAsync(ct);
    public Task<bool> HasPermission(UserRole role, string permission, CancellationToken ct) =>
        db.Set<RolePermission>().AnyAsync(p => p.Role == role && p.PermissionCode == permission, ct);
    public async Task<CustomerActor?> AuthorizeMutation(Guid id, Guid session, string permission, bool exclusive, CancellationToken ct)
    {
        // Same lock and user-lock order as Identity administration/logout.
        if (db.Database.IsNpgsql())
        {
            if (exclusive) await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(22023)", ct);
            else await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(22023)", ct);
            await db.Set<DbUser>().FromSqlInterpolated($"SELECT * FROM qtkd.user_account WHERE user_id={id} FOR UPDATE")
                .AsNoTracking().ToListAsync(ct);
        }
        var now = await Now(ct);
        return await (from u in Users join d in db.Set<Department>() on u.DepartmentId equals d.DepartmentId
                      where u.UserId == id && u.Status == UserStatus.Active && !u.MustChangePassword && d.Code == "KD"
                        && (u.LockedUntil == null || u.LockedUntil <= now)
                        && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == permission)
                        && db.Set<RolePermission>().Any(p => p.Role == u.Role && p.PermissionCode == "customers.view")
                      select new CustomerActor(u.UserId, u.DepartmentId, u.Role, u.FullName)).SingleOrDefaultAsync(ct);
    }
    public async Task<bool> SessionValid(Guid id, Guid session, CancellationToken ct)
    {
        var now = await Now(ct); var idle = tokens.CurrentValue.IdleMinutes;
        return await db.Set<LoginSession>().AnyAsync(s => s.SessionId == session && s.UserId == id && !s.IsRevoked
            && s.ExpiresAt > now && s.LastActivityAt.AddMinutes(idle) > now, ct);
    }
    public Task LockRequest(Guid actor, string operation, string key, CancellationToken ct) => db.Database.IsNpgsql()
        ? db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"customer:{actor}:{operation}:{key}"}, 0))", ct)
        : Task.CompletedTask;
    private static string ReceiptOperation(string operation) => "customer:" + operation;
    public async Task<CustomerReceipt?> Receipt(Guid actor, string operation, string key, CancellationToken ct)
    {
        var receipt = await db.Set<IdempotencyRequest>().AsNoTracking()
            .SingleOrDefaultAsync(r => r.ActorId == actor && r.Operation == ReceiptOperation(operation) && r.Key == key, ct);
        if (receipt is null) return null;
        using var document = JsonDocument.Parse(receipt.Response);
        return new(document.RootElement.GetProperty("customerId").GetGuid(), receipt.Fingerprint,
            document.RootElement.GetProperty("result").GetRawText());
    }
    public async Task SaveReceipt(Guid actor, string operation, string key, string hash, Guid customer, string response, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(response);
        db.Add(new IdempotencyRequest { ActorId = actor, Operation = ReceiptOperation(operation), Key = key, Fingerprint = hash,
            Response = JsonSerializer.Serialize(new { customerId = customer, result = document.RootElement }), CreatedAt = await Now(ct) });
        await db.SaveChangesAsync(ct);
    }
    private IQueryable<CustomerRecord> Records(IQueryable<Customer> source) =>
        from c in source
        join owner in Users on c.AccountManagerId equals owner.UserId
        join creator in Users on c.CreatedBy equals (Guid?)creator.UserId into creators
        from creator in creators.DefaultIfEmpty()
        select new CustomerRecord(c.CustomerId, c.CustomerName, c.TaxCode, c.Address, c.LegalRepresentative,
            c.ContactName ?? "", c.ContactTitle ?? "", c.Phone ?? "", c.Email ?? "", c.CustomerGroup ?? "",
            c.ServiceGroups, c.Status == ActiveStatus.Active ? "Active" : "Suspended",
            c.AccountManagerId, owner.FullName, c.Version, c.CreatedAt,
            creator == null ? null : creator.FullName, c.CustomerUpdatedAt, c.CustomerCode, c.InterestedServices);
    public async Task<CustomerRecord?> Find(Guid department, string code, bool forUpdate, CancellationToken ct)
    {
        if (forUpdate && db.Database.IsNpgsql())
            await db.Set<Customer>().FromSqlInterpolated($"""
                SELECT c.* FROM qtkd.customer c JOIN qtkd.user_account owner ON owner.user_id=c.account_manager_id
                WHERE c.customer_code={code} AND owner.department_id={department} FOR UPDATE OF c
                """).AsNoTracking().ToListAsync(ct);
        return await Records(Scoped(department).Where(c => c.CustomerCode == code)).SingleOrDefaultAsync(ct);
    }
    public Task<CustomerRecord?> Find(Guid department, Guid id, CancellationToken ct) =>
        Records(Scoped(department).Where(c => c.CustomerId == id)).SingleOrDefaultAsync(ct);

    // Built as LINQ string.Replace calls so PostgreSQL can filter/sort folded text
    // without a new DB extension, function, client-side scan or schema migration.
    private static Expression Folded(Expression value)
    {
        const string accents = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ";
        var plain = new string('a', 17) + new string('e', 11) + new string('i', 5) + new string('o', 17) + new string('u', 11) + new string('y', 5) + "d";
        value = Expression.Call(value, nameof(string.ToLower), Type.EmptyTypes);
        for (var i = 0; i < accents.Length; i++)
            value = Expression.Call(value, nameof(string.Replace), Type.EmptyTypes, Expression.Constant(accents[i].ToString()), Expression.Constant(plain[i].ToString()));
        return value;
    }
    public async Task<(CustomerRecord[] Items, int Total)> Search(Guid department, string term, string status, string sort, int page, int size, CancellationToken ct)
    {
        var query = Scoped(department);
        if (status != "all") query = query.Where(c => c.Status == (status == "active" ? ActiveStatus.Active : ActiveStatus.Suspended));
        var parameter = Expression.Parameter(typeof(Customer), "c");
        if (term.Length > 0)
        {
            Expression Contains(Expression value) => Expression.Call(value, nameof(string.Contains), Type.EmptyTypes, Expression.Constant(term));
            var predicate = Expression.OrElse(Contains(Folded(Expression.Property(parameter, nameof(Customer.CustomerName)))),
                Expression.OrElse(Contains(Folded(Expression.Property(parameter, nameof(Customer.Address)))),
                    Expression.OrElse(Contains(Expression.Property(parameter, nameof(Customer.TaxCode))),
                        Contains(Expression.Call(Expression.Property(parameter, nameof(Customer.CustomerCode)), nameof(string.ToLower), Type.EmptyTypes)))));
            query = query.Where(Expression.Lambda<Func<Customer, bool>>(predicate, parameter));
        }
        var total = await query.CountAsync(ct);
        var ordered = sort switch
        {
            "code-asc" => query.OrderBy(c => c.CustomerCode),
            "name-asc" => query.OrderBy(Expression.Lambda<Func<Customer, string>>(Folded(Expression.Property(parameter, nameof(Customer.CustomerName))), parameter)).ThenBy(c => c.CustomerCode),
            _ => query.OrderBy(c => c.CustomerUpdatedAt == null).ThenByDescending(c => c.CustomerUpdatedAt).ThenBy(c => c.CustomerCode)
        };
        var ids = await ordered.Skip((page - 1) * size).Take(size).Select(c => c.CustomerId).ToArrayAsync(ct);
        var records = await Records(Scoped(department).Where(c => ids.Contains(c.CustomerId))).ToDictionaryAsync(c => c.Id, ct);
        return (ids.Select(id => records[id]).ToArray(), total);
    }
    public Task<CustomerAuditRecord[]> History(Guid customer, CancellationToken ct) =>
        (from a in db.Set<AuditLog>().AsNoTracking()
         from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
         where a.EntityType == "Customer" && a.EntityId == customer
            && (a.Action == "CUSTOMER_CREATED" || a.Action == "CUSTOMER_UPDATED") && a.ValueAfter != null
         orderby a.ActedAt, a.LogId
         select new CustomerAuditRecord(a.Action, u == null ? null : u.FullName, a.ActedAt,
             a.ValueBefore, a.ValueAfter, a.Note)).ToArrayAsync(ct);
    public Task<CustomerDecision[]> Decisions(Guid customer, CancellationToken ct) =>
        (from d in db.Set<CustomerStatusDecision>().AsNoTracking() join u in Users on d.ConfirmedBy equals u.UserId
         where d.CustomerId == customer orderby d.DecidedAt, d.DecisionId
         select new CustomerDecision(d.DecisionType == CustomerDecisionType.Suspend ? "Suspend" : "Reactivate",
             d.Reason, d.Basis, d.FollowUpPlan, u.FullName, d.DecidedAt, d.ReviewMetadata)).ToArrayAsync(ct);
    public Task<CustomerRecentDecision[]> RecentDecisions(Guid department, int size, CancellationToken ct) =>
        (from d in db.Set<CustomerStatusDecision>().AsNoTracking()
         join c in Scoped(department) on d.CustomerId equals c.CustomerId
         join u in Users on d.ConfirmedBy equals u.UserId
         orderby d.DecidedAt descending, d.DecisionId
         select new CustomerRecentDecision(c.CustomerCode, c.CustomerName,
             d.DecisionType == CustomerDecisionType.Suspend ? "Suspend" : "Reactivate", d.Reason, u.FullName, d.DecidedAt))
        .Take(size).ToArrayAsync(ct);
    private static void Assign(Customer entity, CustomerValues v)
    {
        entity.CustomerName = v.Name; entity.Address = v.Address; entity.LegalRepresentative = v.Representative;
        entity.ContactName = v.ContactName; entity.ContactTitle = v.ContactTitle; entity.Phone = v.Phone; entity.Email = v.Email; entity.CustomerGroup = v.Group;
        entity.ServiceGroups = v.Services;
    }
    public async Task<CustomerInsert> Insert(CustomerActor actor, CustomerValues values, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("A customer write requires a transaction.");
        await transaction.CreateSavepointAsync("customer_insert", ct);
        var now = await Now(ct);
        var entity = new Customer { CustomerCode = null!, TaxCode = values.TaxCode, AccountManagerId = actor.Id,
            CustomerUpdatedAt = now, CreatedAt = now, CreatedBy = actor.Id, ProfileUpdatedAt = now };
        Assign(entity, values); db.Add(entity);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "customer_tax_code_key" })
        {
            await transaction.RollbackToSavepointAsync("customer_insert", ct);
            db.ChangeTracker.Clear();
            return new(null, await Records(Scoped(actor.DepartmentId).Where(c => c.TaxCode == values.TaxCode)).SingleOrDefaultAsync(ct));
        }
        return new(entity.CustomerId, null);
    }
    public async Task Update(Guid customer, CustomerValues values, CancellationToken ct)
    {
        var entity = await db.Set<Customer>().SingleAsync(c => c.CustomerId == customer, ct);
        Assign(entity, values); entity.CustomerUpdatedAt = await Now(ct); entity.FlowRevision++;
        entity.ProfileUpdatedAt = entity.CustomerUpdatedAt;
        await db.SaveChangesAsync(ct);
        // The existing DB trigger owns version increments. Refresh before building history/response.
        await db.Entry(entity).ReloadAsync(ct);
    }
    public async Task SetStatus(Guid customer, string status, CancellationToken ct)
    {
        var entity = await db.Set<Customer>().SingleAsync(c => c.CustomerId == customer, ct);
        entity.Status = status switch { "Active" => ActiveStatus.Active, "Suspended" => ActiveStatus.Suspended,
            _ => throw new ArgumentOutOfRangeException(nameof(status)) };
        entity.CustomerUpdatedAt = await Now(ct); entity.FlowRevision++;
        await db.SaveChangesAsync(ct); await db.Entry(entity).ReloadAsync(ct);
    }
    private static CustomerDecisionType DecisionType(string action) => action switch
    { "suspend" => CustomerDecisionType.Suspend, "reactivate" => CustomerDecisionType.Reactivate, _ => throw new ArgumentOutOfRangeException(nameof(action)) };
    public async Task<Guid> AddDecision(Guid customer, Guid actor, string action, string reason, string? basis, string? plan, string metadata, CancellationToken ct)
    {
        var entity = new CustomerStatusDecision { CustomerId = customer, DecisionType = DecisionType(action),
            Reason = reason, Basis = basis, FollowUpPlan = plan, ConfirmedBy = actor, DecidedAt = await Now(ct), ReviewMetadata = metadata };
        db.Add(entity); await db.SaveChangesAsync(ct); return entity.DecisionId;
    }
    public async Task Audit(CustomerAuditEntry entry, CancellationToken ct)
    {
        db.Add(new AuditLog { EntityType = entry.EntityType, EntityId = entry.EntityId, Action = entry.Action, ActorId = entry.ActorId,
            ActedAt = await Now(ct), StatusBefore = entry.StatusBefore, StatusAfter = entry.StatusAfter,
            ValueBefore = entry.ValueBefore, ValueAfter = entry.ValueAfter, Note = entry.Note,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString() });
        await db.SaveChangesAsync(ct);
    }
}
