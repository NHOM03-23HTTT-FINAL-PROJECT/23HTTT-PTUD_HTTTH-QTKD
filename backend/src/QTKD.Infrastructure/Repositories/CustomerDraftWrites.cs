using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;
using QTKD.Domain.Entities;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class CustomerRepository
{
    private IQueryable<Customer> Drafts(Guid owner) =>
        db.Set<Customer>().IgnoreQueryFilters().Where(c => c.IsDraft && c.CreatedBy == owner && c.AccountManagerId == owner);

    private static void AssignDraft(Customer entity, CustomerDraftValues v)
    {
        entity.CustomerName = v.Name; entity.TaxCode = v.TaxCode!; entity.Address = v.Address!; entity.LegalRepresentative = v.Representative!;
        entity.ContactName = v.ContactName; entity.ContactTitle = v.ContactTitle; entity.Phone = v.Phone; entity.Email = v.Email;
        entity.CustomerGroup = v.Group; entity.ServiceGroups = v.Services;
    }

    public async Task<(string Code, int Version)> SaveDraft(CustomerActor owner, string? code, int? baseVersion, CustomerDraftValues values, CancellationToken ct)
    {
        await db.Database.AdvisoryLockAsync($"customer-draft:{owner.Id}", ct);
        var now = await Now(ct);
        Customer entity;
        if (code is null)
        {
            // One create draft per user: a second tab must reopen the existing one.
            if (await Drafts(owner.Id).AnyAsync(ct)) throw new BusinessException("DRAFT_CHANGED", 409);
            entity = new Customer { CustomerCode = null!, IsDraft = true, AccountManagerId = owner.Id, CreatedBy = owner.Id,
                CreatedAt = now, CustomerUpdatedAt = now, ProfileUpdatedAt = now };
            AssignDraft(entity, values);
            db.Add(entity);
        }
        else
        {
            entity = await Drafts(owner.Id).SingleOrDefaultAsync(c => c.CustomerCode == code, ct)
                ?? throw new BusinessException("NOT_FOUND", 404);
            if (entity.Version != baseVersion) throw new BusinessException("DRAFT_CHANGED", 409);
            AssignDraft(entity, values);
            entity.CustomerUpdatedAt = now;
        }
        await db.SaveChangesAsync(ct);
        await db.Entry(entity).ReloadAsync(ct);
        return (entity.CustomerCode, entity.Version);
    }

    public async Task<CustomerDraftRecord?> FindDraft(Guid owner, CancellationToken ct)
    {
        var c = await Drafts(owner).AsNoTracking().OrderByDescending(c => c.CustomerUpdatedAt).FirstOrDefaultAsync(ct);
        return c is null ? null : new(c.CustomerCode, c.Version, c.CustomerUpdatedAt, new(c.CustomerName, c.TaxCode, c.Address,
            c.LegalRepresentative, c.ContactName ?? "", c.ContactTitle ?? "", c.Phone ?? "", c.Email ?? "", c.CustomerGroup, c.ServiceGroups));
    }

    public async Task DeleteDraft(Guid owner, string code, CancellationToken ct)
    {
        if (await Drafts(owner).Where(c => c.CustomerCode == code).ExecuteDeleteAsync(ct) == 0)
            throw new BusinessException("NOT_FOUND", 404);
    }

    public async Task<CustomerInsert> CompleteDraft(CustomerActor owner, string code, int baseVersion, CustomerValues values, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("A customer write requires a transaction.");
        var entity = await Drafts(owner.Id).SingleOrDefaultAsync(c => c.CustomerCode == code, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        if (entity.Version != baseVersion) throw new BusinessException("DRAFT_CHANGED", 409);
        await transaction.CreateSavepointAsync("customer_complete", ct);
        var now = await Now(ct);
        Assign(entity, values);
        entity.TaxCode = values.TaxCode; entity.IsDraft = false;
        entity.CreatedAt = entity.CustomerUpdatedAt = entity.ProfileUpdatedAt = now;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "customer_tax_code_key" })
        {
            await transaction.RollbackToSavepointAsync("customer_complete", ct);
            db.ChangeTracker.Clear();
            return new(null, await Records(Scoped(owner).Where(c => c.TaxCode == values.TaxCode)).SingleOrDefaultAsync(ct));
        }
        return new(entity.CustomerId, null);
    }

    public async Task<string> EditDrafts(Guid customer, Guid user, CancellationToken ct) =>
        await Customers.Where(c => c.CustomerId == customer)
            .Select(c => c.EditDrafts).SingleOrDefaultAsync(ct) is { } all
            && System.Text.Json.JsonDocument.Parse(all).RootElement.TryGetProperty(user.ToString(), out var mine)
            ? mine.GetRawText() : "{}";

    public Task SaveEditDraft(Guid customer, Guid user, string form, string payload, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE qtkd.customer SET edit_drafts = jsonb_set(edit_drafts || jsonb_build_object({user.ToString()}::text,
                coalesce(edit_drafts -> {user.ToString()}, {"{}"}::jsonb)), ARRAY[{user.ToString()}, {form}], {payload}::jsonb)
            WHERE customer_id = {customer} AND NOT is_draft
            """, ct);

    public Task ClearEditDraft(Guid customer, Guid user, string form, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE qtkd.customer SET edit_drafts = edit_drafts #- ARRAY[{user.ToString()}, {form}] WHERE customer_id = {customer} AND edit_drafts -> {user.ToString()} ? {form}", ct);
}
