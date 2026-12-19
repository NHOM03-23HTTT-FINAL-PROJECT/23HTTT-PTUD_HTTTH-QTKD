using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Application.Common;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;
using QTKD.Application.Features.Drafts;
using static QTKD.Application.Features.Customers.CustomerValidator;

namespace QTKD.Application.Features.Customers;

public sealed partial class CustomerService
{
    public async Task<ContactPerson[]> CurrentContacts(Guid actorId, string code, CancellationToken ct) =>
        await repository.Contacts((await Find(await Actor(actorId, ct), code, ct)).Id, ct);

    private const string TaxPermission = "customers.change-tax";
    private const string DirectoryPermission = "customers.update";

    public async Task<CustomerEditContext> EditContext(Guid actorId, Guid session, string code, bool taxOnly, bool contactsOnly, CancellationToken ct)
    {
        await using var tx = await repository.Begin(ct);
        var actor = await Actor(actorId, ct);
        var canUpdate = await repository.HasPermission(actor.Role, DirectoryPermission, ct);
        actor = await Authorize(actorId, session, taxOnly || !canUpdate && !contactsOnly ? TaxPermission : DirectoryPermission, ct);
        var row = await Find(actor, code, ct, locked: true);
        MayEdit(actor, row);
        var result = new CustomerEditContext(await View(row, ct), await repository.Contacts(row.Id, ct),
            await repository.HasPermission(actor.Role, DirectoryPermission, ct), await repository.HasPermission(actor.Role, TaxPermission, ct));
        await tx.Commit(ct);
        return result;
    }

    public async Task<DirectoryResult?> DirectoryReceipt(Guid actorId, Guid session, string code, string operation, string key, CancellationToken ct)
    {
        Key(key);
        if (operation is not ("tax" or "add-person" or "edit-person" or "remove-person" or "primary"))
            throw new BusinessException("NOT_FOUND", 404);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, session, operation == "tax" ? TaxPermission : DirectoryPermission, ct);
        await repository.LockRequest(actorId, operation, key, ct);
        var row = await Find(actor, code, ct, locked: true);
        MayEdit(actor, row);
        var receipt = await repository.Receipt(actorId, operation, key, ct);
        await tx.Commit(ct);
        return receipt?.CustomerId == row.Id ? JsonSerializer.Deserialize<DirectoryResult>(receipt.Response, Json) : null;
    }

    private async Task<DirectoryResult> DirectoryWrite(Guid actorId, Guid session, string code, string key, string operation,
        object request, Func<CustomerRecord, ContactPerson[], Task> write, CancellationToken ct, string? draftForm = null)
    {
        Key(key);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, session, operation == "tax" ? TaxPermission : DirectoryPermission, ct);
        await repository.LockRequest(actorId, operation, key, ct);
        var row = await Find(actor, code, ct, locked: true);
        MayEdit(actor, row);
        var hash = Hash(request);
        var result = await Replay<DirectoryResult>(actorId, operation, key, hash, row.Id, ct);
        if (result is null)
        {
            await write(row, await repository.Contacts(row.Id, ct));
            if (draftForm is not null) await DeleteDraft(actorId, DraftKeys.EditCustomer(row.Code, draftForm), ct);
            var updated = await Find(actor, row.Id, ct);
            result = new(await View(updated, ct), await repository.Contacts(row.Id, ct), updated.Version == row.Version);
            await Receipt(actorId, operation, key, hash, row.Id, result, ct);
        }
        await tx.Commit(ct);
        return result;
    }

    private Task DirectoryAudit(Guid actor, CustomerRecord row, string action, object before, object after, string? note, CancellationToken ct) =>
        repository.Audit(new(actor, row.Id, "Customer", action, row.Status, row.Status,
            JsonSerializer.Serialize(before, Json), JsonSerializer.Serialize(after, Json), note), ct);

    public Task<DirectoryResult> ChangeTax(Guid actor, Guid session, string code, string key, TaxChangeRequest request, CancellationToken ct) =>
        DirectoryWrite(actor, session, code, key, "tax", request, async (row, _) =>
        {
            if (request.ExpectedTaxCode != row.TaxCode) throw new BusinessException("TAX_CHANGED", 409);
            if (!request.SameEntity) throw new BusinessException("LEGAL_ACCOUNTING_REVIEW", 400);
            var taxCode = NormalizeTaxCode(request.NewTaxCode) ?? throw new BusinessException("INVALID_TAX_CODE", 400);
            var reason = RequiredReason(request.Reason);
            var basis = RequiredReason(request.Basis);
            if (taxCode == row.TaxCode) throw new BusinessException("NO_CHANGES", 400);
            await DirectoryAudit(actor, row, "CUSTOMER_TAX_CHANGED", new { row.Version, row.TaxCode },
                new { version = row.Version + 1, taxCode, basis }, reason, ct);
            await repository.ChangeTax(row.Id, taxCode, ct);
        }, ct, "tax");

    /// <summary>Lets the create and tax-change forms warn about a duplicate before saving; the write still checks again.</summary>
    public async Task<bool> TaxCodeTaken(Guid actorId, string? taxCode, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        if (!await repository.HasPermission(actor.Role, "customers.create", ct) && !await repository.HasPermission(actor.Role, TaxPermission, ct))
            throw new BusinessException("FORBIDDEN", 403);
        var code = NormalizeTaxCode(taxCode) ?? throw new BusinessException("INVALID_TAX_CODE", 400);
        return await repository.TaxCodeExists(code, ct);
    }

    private static ContactValues ValidatePerson(ContactValues? raw)
    {
        var person = new ContactValues(raw?.Name?.Trim() ?? "", raw?.Title?.Trim() ?? "", raw?.Role?.Trim() ?? "",
            raw?.Email?.Trim() ?? "", raw?.Phone?.Trim() ?? "");
        if (person.Name.Length is 0 or > 200 || person.Title.Length > 150 || person.Role.Length > 150)
            throw new BusinessException("INVALID_CONTACT_NAME_ROLE", 400);
        if (person.Email.Length == 0 && person.Phone.Length == 0) throw new BusinessException("CONTACT_CHANNEL_REQUIRED", 400);
        if (person.Email.Length > 0 && !EmailRules.IsValid(person.Email))
            throw new BusinessException("INVALID_EMAIL", 400);
        if (person.Phone.Length > 30 || person.Phone.Length > 0 && !Regex.IsMatch(person.Phone, @"^\+?[0-9]+$"))
            throw new BusinessException("INVALID_PHONE", 400);
        return person;
    }

    private static void CheckDirectory(CustomerRecord row, ContactPerson[] contacts, int version, Guid? primary)
    {
        if (version != row.Version || primary != contacts.SingleOrDefault(p => p.IsPrimary)?.Id)
            throw new BusinessException("DIRECTORY_CHANGED", 409);
    }
    private static ContactPerson Person(ContactPerson[] contacts, Guid id) =>
        contacts.SingleOrDefault(p => p.Id == id) ?? throw new BusinessException("CONTACT_NOT_ACTIVE", 409);

    private Task PrimaryAudit(Guid actor, CustomerRecord row, ContactPerson? old, ContactPerson? next, CancellationToken ct) =>
        DirectoryAudit(actor, row, "CONTACT_PRIMARY", new { row.Version, primary = old?.Name ?? "Chưa có", contactId = old?.Id },
            new { version = row.Version + 1, primary = next?.Name ?? "Chưa có", contactId = next?.Id }, null, ct);

    public Task<DirectoryResult> SavePerson(Guid actor, Guid session, string code, Guid? id, string key, PersonRequest request, CancellationToken ct) =>
        DirectoryWrite(actor, session, code, key, id.HasValue ? "edit-person" : "add-person", new { id, request }, async (row, contacts) =>
        {
            var old = id.HasValue ? Person(contacts, id.Value) : null;
            CheckDirectory(row, contacts, request.BaseVersion, request.ExpectedPrimary);
            var p = ValidatePerson(request.Person);
            var matches = contacts.Where(c => c.Id != id && (p.Email != "" && string.Equals(c.Email, p.Email, StringComparison.OrdinalIgnoreCase)
                || p.Phone != "" && c.Phone == p.Phone)).ToArray();
            if (!matches.Select(c => c.Id).ToHashSet().SetEquals(request.ConfirmedMatches ?? []))
                throw new BusinessException("CONTACT_MATCHES", 409, new { matches });
            var personId = id ?? Guid.NewGuid();
            var next = new ContactPerson(personId, p.Name, p.Title, p.Role, p.Email, p.Phone, old?.IsPrimary ?? false);
            if (old == next && (!request.MakePrimary || next.IsPrimary)) throw new BusinessException("NO_CHANGES", 400);
            await repository.SavePerson(row.Id, personId, p, old is null, ct);
            await DirectoryAudit(actor, row, old is null ? "CONTACT_ADDED" : "CONTACT_EDITED",
                new { row.Version, person = old }, new { version = row.Version + 1, person = next }, null, ct);
            if (request.MakePrimary && !next.IsPrimary)
            {
                await repository.SetPrimary(row.Id, personId, ct);
                await PrimaryAudit(actor, row, contacts.SingleOrDefault(c => c.IsPrimary), next, ct);
            }
            await repository.TouchDirectory(row.Id, ct);
        }, ct, id.HasValue ? "edit-person:" + id.Value.ToString("D") : "add-person");

    public Task<DirectoryResult> RemovePerson(Guid actor, Guid session, string code, Guid id, string key, RemovePersonRequest request, CancellationToken ct) =>
        DirectoryWrite(actor, session, code, key, "remove-person", new { id, request }, async (row, contacts) =>
        {
            var person = Person(contacts, id);
            CheckDirectory(row, contacts, request.BaseVersion, request.ExpectedPrimary);
            var reason = RequiredReason(request.Reason);
            await repository.RemovePerson(row.Id, id, ct);
            await DirectoryAudit(actor, row, "CONTACT_REMOVED", new { row.Version, person },
                new { version = row.Version + 1, removed = person.Name }, reason, ct);
            if (person.IsPrimary) await PrimaryAudit(actor, row, person, null, ct);
            await repository.TouchDirectory(row.Id, ct);
        }, ct);

    public Task<DirectoryResult> ChoosePrimary(Guid actor, Guid session, string code, string key, PrimaryRequest request, CancellationToken ct) =>
        DirectoryWrite(actor, session, code, key, "primary", request, async (row, contacts) =>
        {
            var person = Person(contacts, request.ContactId);
            if (person.IsPrimary) return;
            CheckDirectory(row, contacts, request.BaseVersion, request.ExpectedPrimary);
            await repository.SetPrimary(row.Id, person.Id, ct);
            await PrimaryAudit(actor, row, contacts.SingleOrDefault(c => c.IsPrimary), person, ct);
            await repository.TouchDirectory(row.Id, ct);
        }, ct);
}
