using QTKD.Domain.Customers;

namespace QTKD.Application.Features.Customers;

public sealed record CustomerEditContext(CustomerView Customer, ContactPerson[] Contacts, bool CanUpdate, bool CanChangeTax);
public sealed record TaxChangeRequest(string? ExpectedTaxCode, string? NewTaxCode, string? Reason, string? Basis, bool SameEntity);
public sealed record PersonRequest(int BaseVersion, Guid? ExpectedPrimary, ContactValues? Person,
    bool MakePrimary, Guid[]? ConfirmedMatches);
public sealed record RemovePersonRequest(int BaseVersion, Guid? ExpectedPrimary, string? Reason);
public sealed record PrimaryRequest(int BaseVersion, Guid? ExpectedPrimary, Guid ContactId);
public sealed record DirectoryResult(CustomerView Customer, ContactPerson[] Contacts, bool Unchanged = false);
