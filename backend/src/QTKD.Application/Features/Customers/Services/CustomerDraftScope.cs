using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Customers;

/// <summary>Drafts of the customer create form and of the edit forms of one customer.</summary>
public sealed class CustomerDraftScope(CustomerService customers) : IDraftScope
{
    public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.CustomerNew, DraftKeys.CustomerEdit];

    public string Policy(string kind) => kind == DraftKeys.CustomerNew ? "customers.create" : "customers.update";

    public async Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct) =>
        key.Kind == DraftKeys.CustomerNew ? null : await customers.EditDraftVersion(actor.Id, key.Code, ct);
}
