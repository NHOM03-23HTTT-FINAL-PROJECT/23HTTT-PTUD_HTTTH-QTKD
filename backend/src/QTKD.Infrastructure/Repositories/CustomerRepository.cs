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
    private IQueryable<Customer> Scoped(CustomerActor viewer) => viewer.Role == UserRole.SalesManager
        ? Customers.Where(c => Users.Any(u => u.UserId == c.AccountManagerId && u.DepartmentId == viewer.DepartmentId))
        : Customers.Where(c => c.AccountManagerId == viewer.Id);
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
    public Task<DateTime> Now(CancellationToken ct) => db.ClockTimestampAsync(ct);
    public Task<CustomerActor?> Actor(Guid id, CancellationToken ct) =>
        (from u in Users join d in db.Set<Department>() on u.DepartmentId equals d.DepartmentId
         where u.UserId == id && u.Status == UserStatus.Active && d.Code == "KD"
         select new CustomerActor(u.UserId, u.DepartmentId, u.Role, u.FullName)).SingleOrDefaultAsync(ct);
    public Task<bool> HasPermission(UserRole role, string permission, CancellationToken ct) =>
        db.Set<RolePermission>().AnyAsync(p => p.Role == role && p.PermissionCode == permission, ct);
    public async Task<CustomerActor?> AuthorizeMutation(Guid id, Guid session, string permission, bool exclusive, CancellationToken ct)
    {
        // Same lock and user-lock order as Identity administration/logout.
        await db.Database.AdvisoryLockAsync(RowLocks.AdministrationKey, shared: !exclusive, ct);
        await Users.Where(u => u.UserId == id).Select(u => u.UserId).ForUpdate().ToListAsync(ct);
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
    public Task LockRequest(Guid actor, string operation, string key, CancellationToken ct) =>
        db.Database.AdvisoryLockAsync($"customer:{actor}:{operation}:{key}", ct);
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
    public async Task<CustomerRecord?> Find(CustomerActor viewer, string code, bool forUpdate, CancellationToken ct)
    {
        if (forUpdate)
        {
            var visible = Scoped(viewer).Where(c => c.CustomerCode == code).Select(c => c.CustomerId);
            await db.Set<Customer>().Where(c => visible.Contains(c.CustomerId))
                .Select(c => c.CustomerId).ForUpdate().ToListAsync(ct);
        }
        return await Records(Scoped(viewer).Where(c => c.CustomerCode == code)).SingleOrDefaultAsync(ct);
    }
    public Task<CustomerRecord?> Find(CustomerActor viewer, Guid id, CancellationToken ct) =>
        Records(Scoped(viewer).Where(c => c.CustomerId == id)).SingleOrDefaultAsync(ct);

    public async Task<CustomerRecord?> FindForContractReader(QTKD.Domain.Contracts.Actor reader, string code, CancellationToken ct)
    {
        var contracts = reader.Role switch
        {
            "LegalStaff" or "LegalManager" or "BoardMember" or "BoardChair" => ContractReadScope.Query(db, reader),
            _ => null
        };
        return contracts is null ? null : await Records(Customers.Where(c => c.CustomerCode == code &&
            contracts.Any(x => x.CustomerId == c.CustomerId))).SingleOrDefaultAsync(ct);
    }

    // Built as LINQ string.Replace calls so PostgreSQL can filter/sort folded text
    // without a new DB extension, function, client-side scan or schema migration.
    internal static Expression Folded(Expression value)
    {
        const string accents = "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ";
        var plain = new string('a', 17) + new string('e', 11) + new string('i', 5) + new string('o', 17) + new string('u', 11) + new string('y', 5) + "d";
        value = Expression.Call(value, nameof(string.ToLower), Type.EmptyTypes);
        for (var i = 0; i < accents.Length; i++)
            value = Expression.Call(value, nameof(string.Replace), Type.EmptyTypes, Expression.Constant(accents[i].ToString()), Expression.Constant(plain[i].ToString()));
        return value;
    }
    public async Task<(CustomerRecord[] Items, int Total)> Search(CustomerActor viewer, string term, string status, string sort, int page, int size, CancellationToken ct)
    {
        var query = Scoped(viewer);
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
            "code-desc" => query.OrderByDescending(c => c.CustomerCode),
            "name-desc" => query.OrderByDescending(Expression.Lambda<Func<Customer, string>>(Folded(Expression.Property(parameter, nameof(Customer.CustomerName))), parameter)).ThenBy(c => c.CustomerCode),
            "taxCode-asc" => query.OrderBy(c => c.TaxCode).ThenBy(c => c.CustomerCode),
            "taxCode-desc" => query.OrderByDescending(c => c.TaxCode).ThenBy(c => c.CustomerCode),
            "status-asc" => query.OrderBy(c => c.Status).ThenBy(c => c.CustomerCode),
            "status-desc" => query.OrderByDescending(c => c.Status).ThenBy(c => c.CustomerCode),
            "updated-asc" => query.OrderBy(c => c.CustomerUpdatedAt == null).ThenBy(c => c.CustomerUpdatedAt).ThenBy(c => c.CustomerCode),
            "name-asc" => query.OrderBy(Expression.Lambda<Func<Customer, string>>(Folded(Expression.Property(parameter, nameof(Customer.CustomerName))), parameter)).ThenBy(c => c.CustomerCode),
            _ => query.OrderBy(c => c.CustomerUpdatedAt == null).ThenByDescending(c => c.CustomerUpdatedAt).ThenBy(c => c.CustomerCode)
        };
        var ids = await ordered.Skip((page - 1) * size).Take(size).Select(c => c.CustomerId).ToArrayAsync(ct);
        var records = await Records(Scoped(viewer).Where(c => ids.Contains(c.CustomerId))).ToDictionaryAsync(c => c.Id, ct);
        return (ids.Select(id => records[id]).ToArray(), total);
    }
    public Task<CustomerAuditRecord[]> History(Guid customer, CancellationToken ct) =>
        (from a in db.Set<AuditLog>().AsNoTracking()
         from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
         where a.EntityType == "Customer" && a.EntityId == customer
            && (a.Action == "CUSTOMER_CREATED" || a.Action == "CUSTOMER_UPDATED" || a.Action == "CUSTOMER_TAX_CHANGED"
                || a.Action.StartsWith("CONTACT_")) && a.ValueAfter != null
         orderby a.ActedAt, a.LogId
         select new CustomerAuditRecord(a.Action, u == null ? null : u.FullName, a.ActedAt,
             a.ValueBefore, a.ValueAfter, a.Note)).ToArrayAsync(ct);
    public async Task<CustomerDecision[]> Decisions(Guid customer, CancellationToken ct)
    {
        var current = await (from c in db.Set<Customer>().AsNoTracking() join u in Users on c.StatusConfirmedBy equals u.UserId
            where c.CustomerId == customer && c.StatusDecisionType != null
            select new { c.StatusDecisionId, Decision = new CustomerDecision(c.StatusDecisionType == CustomerDecisionType.Suspend ? "Suspend" : "Reactivate",
                c.StatusReason!, c.StatusBasis, c.StatusFollowUpPlan, u.FullName, c.StatusDecidedAt!.Value, c.StatusReviewMetadata) }).SingleOrDefaultAsync(ct);
        var audits = await (from a in db.Set<AuditLog>().AsNoTracking()
            from u in Users.Where(u => u.UserId == a.ActorId).DefaultIfEmpty()
            where a.EntityType == "Customer" && a.EntityId == customer && (a.Action == "CUSTOMER_SUSPENDED" || a.Action == "CUSTOMER_REACTIVATED")
            orderby a.ActedAt, a.LogId
            select new { a.Action, a.Note, a.ValueAfter, a.ActedAt, By = u == null ? "" : u.FullName }).ToListAsync(ct);
        var history = new List<CustomerDecision>();
        foreach (var audit in audits)
        {
            using var payload = JsonDocument.Parse(audit.ValueAfter ?? "{}");
            var root = payload.RootElement;
            var detail = root.TryGetProperty("decision", out var nested) && nested.ValueKind == JsonValueKind.Object ? nested : root;
            var id = Field(detail, "id") ?? Field(root, "decisionId");
            var type = audit.Action == "CUSTOMER_SUSPENDED" ? "Suspend" : "Reactivate";
            if (current != null && (Guid.TryParse(id, out var savedId) && savedId == current.StatusDecisionId ||
                id == null && current.Decision.Type == type && current.Decision.At == audit.ActedAt)) continue;
            var plan = Field(detail, "followUpPlan");
            if (plan == null && detail.TryGetProperty("plan", out var items) && items.ValueKind == JsonValueKind.Array && items.GetArrayLength() > 0)
                plan = string.Join("\n", items.EnumerateArray().Select(item => $"{Field(item, "code")}: {Field(item, "option")}"));
            history.Add(new(type, audit.Note ?? "", Field(detail, "basis") ?? Field(detail, "coordinationNote"), plan, audit.By, audit.ActedAt, null));
        }
        if (current != null) history.Add(current.Decision);
        return history.OrderBy(d => d.At).ToArray();

        static string? Field(JsonElement value, string key) => value.ValueKind == JsonValueKind.Object &&
            value.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }
    public Task<CustomerRecentDecision[]> RecentDecisions(CustomerActor viewer, int size, CancellationToken ct) =>
        (from c in Scoped(viewer).AsNoTracking()
         join u in Users on c.StatusConfirmedBy equals u.UserId
         where c.StatusDecisionType != null
         orderby c.StatusDecidedAt descending, c.CustomerId
         select new CustomerRecentDecision(c.CustomerCode, c.CustomerName,
             c.StatusDecisionType == CustomerDecisionType.Suspend ? "Suspend" : "Reactivate", c.StatusReason!, u.FullName, c.StatusDecidedAt!.Value))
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
            return new(null, await Records(Scoped(actor).Where(c => c.TaxCode == values.TaxCode)).SingleOrDefaultAsync(ct));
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
        var entity = await db.Set<Customer>().SingleAsync(c => c.CustomerId == customer, ct);
        entity.StatusDecisionId = Guid.NewGuid(); entity.StatusDecisionType = DecisionType(action);
        entity.StatusReason = reason; entity.StatusBasis = basis; entity.StatusFollowUpPlan = plan;
        entity.StatusConfirmedBy = actor; entity.StatusDecidedAt = await Now(ct); entity.StatusReviewMetadata = metadata;
        await db.SaveChangesAsync(ct); return entity.StatusDecisionId.Value;
    }
    public async Task Audit(CustomerAuditEntry entry, CancellationToken ct)
    {
        if (entry.Action == "CUSTOMER_TAX_CHANGED" && db.Database.IsNpgsql())
        {
            // The guard compares the audit row's xmin to the top-level transaction ID.
            // SaveChanges creates an internal savepoint with its own transaction ID.
            var ip = http?.HttpContext?.Connection.RemoteIpAddress?.ToString();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO qtkd.audit_log(entity_type,entity_id,action,actor_id,acted_at,status_before,status_after,value_before,value_after,note,ip_address)
                VALUES ({entry.EntityType},{entry.EntityId},{entry.Action},{entry.ActorId},clock_timestamp(),{entry.StatusBefore},
                    {entry.StatusAfter},{entry.ValueBefore}::jsonb,{entry.ValueAfter}::jsonb,{entry.Note},{ip})
                """, ct);
            return;
        }
        db.Add(new AuditLog { EntityType = entry.EntityType, EntityId = entry.EntityId, Action = entry.Action, ActorId = entry.ActorId,
            ActedAt = await Now(ct), StatusBefore = entry.StatusBefore, StatusAfter = entry.StatusAfter,
            ValueBefore = entry.ValueBefore, ValueAfter = entry.ValueAfter, Note = entry.Note,
            IpAddress = http?.HttpContext?.Connection.RemoteIpAddress?.ToString() });
        await db.SaveChangesAsync(ct);
    }
}
