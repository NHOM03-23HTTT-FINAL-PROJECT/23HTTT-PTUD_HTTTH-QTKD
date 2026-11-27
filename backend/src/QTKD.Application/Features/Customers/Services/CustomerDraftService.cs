using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;

namespace QTKD.Application.Features.Customers;

public sealed record AutosaveCustomerRequest(string? Code, int? BaseVersion, CustomerDraft? Draft);
public sealed record CustomerDraftSaved(string Code, int Version);
public sealed record CustomerDraftView(string Code, int Version, DateTime? SavedAt, CustomerDraft Draft);
public sealed record SaveEditDraftRequest(int BaseVersion, JsonElement Values);

public sealed partial class CustomerService
{
    private static readonly Regex EditForm = new("^(edit|tax|add-person|edit-person:[0-9a-f-]{36})$", RegexOptions.CultureInvariant);

    /// <summary>Keeps whatever was typed: values too long or malformed are stored empty, nothing else is checked.</summary>
    private static CustomerDraftValues DraftValues(CustomerDraft? d)
    {
        static string Text(string? s, int max) => (s ?? "").Trim() is var t && t.Length <= max ? t : "";
        static string? Optional(string? s, int max) => Text(s, max) is { Length: > 0 } t ? t : null;
        var tax = Text(d?.TaxCode, 13);
        var phone = Text(d?.Phone, 30);
        var email = Text(d?.Email, 254);
        var group = Text(d?.CustomerGroup, 100);
        var services = (d?.ServiceGroups ?? []).Where(s => s is not null && CustomerValidator.Services.Contains(s)).Distinct(StringComparer.Ordinal).ToArray();
        return new(Text(d?.Name, 250), Regex.IsMatch(tax, "^(?:[0-9]{10}|[0-9]{13})$") ? tax : null,
            Optional(d?.Address, 5000), Optional(d?.Representative, 200), Text(d?.ContactName, 200), Text(d?.ContactTitle, 150),
            Regex.IsMatch(phone, "^\\+?[0-9]+$") ? phone : "", Regex.IsMatch(email, "^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$") ? email : "",
            CustomerValidator.Groups.Contains(group) ? group : null, services);
    }

    private static bool IsEmpty(CustomerDraftValues v) => v.Name.Length == 0 && v.TaxCode is null && v.Address is null
        && v.Representative is null && v.ContactName.Length == 0 && v.ContactTitle.Length == 0 && v.Phone.Length == 0
        && v.Email.Length == 0 && v.Group is null && v.Services.Length == 0;

    public async Task<CustomerDraftSaved> AutosaveDraft(Guid actorId, Guid sessionId, AutosaveCustomerRequest request, CancellationToken ct)
    {
        var values = DraftValues(request.Draft);
        if (request.Code is null && IsEmpty(values)) throw new BusinessException("VALIDATION", 400);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.create", ct);
        var (code, version) = await repository.SaveDraft(actor, request.Code, request.BaseVersion, values, ct);
        await tx.Commit(ct);
        return new(code, version);
    }

    public async Task<CustomerDraftView?> CurrentDraft(Guid actorId, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        if (!await repository.HasPermission(actor.Role, "customers.create", ct)) throw new BusinessException("FORBIDDEN", 403);
        var draft = await repository.FindDraft(actor.Id, ct);
        if (draft is null) return null;
        var v = draft.Values;
        return new(draft.Code, draft.Version, draft.SavedAt, new(v.Name, v.TaxCode ?? "", v.Address ?? "", v.Representative ?? "",
            v.ContactName, v.ContactTitle, v.Phone, v.Email, v.Group ?? "", v.Services));
    }

    public async Task DiscardDraft(Guid actorId, Guid sessionId, string code, CancellationToken ct)
    {
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.create", ct);
        await repository.DeleteDraft(actor.Id, Code(code), ct);
        await tx.Commit(ct);
    }

    public async Task<JsonElement> EditDrafts(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        var row = await Find(actor, code, ct);
        return JsonSerializer.Deserialize<JsonElement>(await repository.EditDrafts(row.Id, actor.Id, ct));
    }

    public async Task SaveEditDraft(Guid actorId, Guid sessionId, string code, string form, SaveEditDraftRequest request, CancellationToken ct)
    {
        var payload = request.Values.ValueKind == JsonValueKind.Object ? request.Values.GetRawText() : null;
        if (!EditForm.IsMatch(form) || payload is null || payload.Length > 20_000) throw new BusinessException("VALIDATION", 400);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.update", ct);
        var row = await Find(actor, code, ct); MayEdit(actor, row);
        var savedAt = await repository.Now(ct);
        await repository.SaveEditDraft(row.Id, actor.Id, form,
            JsonSerializer.Serialize(new { baseVersion = request.BaseVersion, savedAt, values = request.Values }, Json), ct);
        await tx.Commit(ct);
    }

    public async Task DiscardEditDraft(Guid actorId, Guid sessionId, string code, string form, CancellationToken ct)
    {
        if (!EditForm.IsMatch(form)) throw new BusinessException("VALIDATION", 400);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.view", ct);
        var row = await Find(actor, code, ct);
        await repository.ClearEditDraft(row.Id, actor.Id, form, ct);
        await tx.Commit(ct);
    }
}
