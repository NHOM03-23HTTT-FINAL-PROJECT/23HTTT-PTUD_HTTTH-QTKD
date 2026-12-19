using Microsoft.EntityFrameworkCore;
using Npgsql;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;
using QTKD.Domain.Entities;

namespace QTKD.Infrastructure.Repositories;

public sealed partial class CustomerRepository
{
    private IQueryable<CustomerContactPerson> ActivePeople(Guid customer) =>
        db.Set<CustomerContactPerson>().Where(c => c.CustomerId == customer && c.RemovedAt == null);

    public Task<ContactPerson[]> Contacts(Guid customer, CancellationToken ct) =>
        ActivePeople(customer).OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new ContactPerson(c.Id, c.Name, c.Title, c.Role, c.Email, c.Phone, c.IsPrimary)).ToArrayAsync(ct);

    public async Task SavePerson(Guid customer, Guid id, ContactValues values, bool insert, CancellationToken ct)
    {
        var person = insert ? db.Add(new CustomerContactPerson { Id = id, CustomerId = customer }).Entity
            : await ActivePeople(customer).SingleAsync(c => c.Id == id, ct);
        person.Name = values.Name;
        person.Title = values.Title;
        person.Role = values.Role;
        person.Email = values.Email;
        person.Phone = values.Phone;
        await db.SaveChangesAsync(ct);
    }

    public async Task RemovePerson(Guid customer, Guid id, CancellationToken ct)
    {
        var person = await ActivePeople(customer).SingleAsync(c => c.Id == id, ct);
        person.IsPrimary = false;
        person.RemovedAt = await Now(ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPrimary(Guid customer, Guid id, CancellationToken ct)
    {
        // Release the unique slot first, under the customer row lock.
        await ActivePeople(customer).Where(c => c.IsPrimary).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsPrimary, false), ct);
        await ActivePeople(customer).Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsPrimary, true), ct);
    }

    public async Task TouchDirectory(Guid customer, CancellationToken ct)
    {
        var primary = await ActivePeople(customer).Where(c => c.IsPrimary)
            .Select(c => new { c.Name, c.Title }).SingleOrDefaultAsync(ct);
        string? name = primary?.Name, title = primary?.Title;
        var now = await Now(ct);
        // Preserve the primary display for legacy readers without changing company email or phone.
        await db.Set<Customer>().Where(c => c.CustomerId == customer).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.ContactName, name).SetProperty(c => c.ContactTitle, title)
            .SetProperty(c => c.CustomerUpdatedAt, now).SetProperty(c => c.FlowRevision, c => c.FlowRevision + 1), ct);
    }

    public Task<bool> TaxCodeExists(string taxCode, CancellationToken ct) =>
        db.Set<Customer>().AnyAsync(c => c.TaxCode == taxCode, ct);

    public async Task ChangeTax(Guid customer, string taxCode, CancellationToken ct)
    {
        var now = await Now(ct);
        try
        {
            await db.Set<Customer>().Where(c => c.CustomerId == customer).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.TaxCode, taxCode).SetProperty(c => c.CustomerUpdatedAt, now), ct);
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation && e.ConstraintName == "customer_tax_code_key")
        {
            throw new BusinessException("DUPLICATE_TAX_CODE", 409);
        }
    }
}
