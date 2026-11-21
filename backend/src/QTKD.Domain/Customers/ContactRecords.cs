namespace QTKD.Domain.Customers;

public sealed record ContactPerson(Guid Id, string Name, string Title, string Role, string Email, string Phone, bool IsPrimary);
public sealed record ContactValues(string Name, string Title, string Role, string Email, string Phone);
