using QTKD.Domain.Contracts;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Customers;
using QTKD.Domain.Identity;
using QTKD.Application.Features.Drafts;
using static QTKD.Application.Features.Customers.CustomerValidator;

namespace QTKD.Application.Features.Customers;

public sealed partial class CustomerService(ICustomerRepository repository, ICustomerStatusSource statusSource,
    IDocumentDraftRepository? drafts = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Json)));
    private static string Code(string code) => Regex.IsMatch(code, "^KH-[0-9]{6,19}$", RegexOptions.CultureInvariant)
        ? code : throw new BusinessException("NOT_FOUND", 404);
    private static string Status(string value) => value == "Active" ? "active" : "suspended";
    private async Task<CustomerActor> Actor(Guid id, CancellationToken ct) =>
        await repository.Actor(id, ct) ?? throw new BusinessException("FORBIDDEN", 403);
    private async Task<CustomerActor> Authorize(Guid id, Guid session, string permission, CancellationToken ct, bool exclusive = false)
    {
        var actor = await repository.AuthorizeMutation(id, session, permission, exclusive, ct)
            ?? throw new BusinessException("FORBIDDEN", 403);
        if (!await repository.SessionValid(id, session, ct)) throw new BusinessException("SESSION_ENDED", 401);
        return actor;
    }
    private async Task<CustomerRecord> Find(CustomerActor actor, string code, CancellationToken ct, bool locked = false) =>
        await repository.Find(actor, Code(code), locked, ct) ?? throw new BusinessException("NOT_FOUND", 404);
    private async Task<CustomerRecord> Find(CustomerActor actor, Guid id, CancellationToken ct) =>
        await repository.Find(actor, id, ct) ?? throw new BusinessException("NOT_FOUND", 404);
    /// <summary>Version of a customer the actor may edit, for keeping a draft of one of its edit forms.</summary>
    public async Task<int> EditDraftVersion(Guid actorId, string code, CancellationToken ct)
    {
        var actor = await Actor(actorId, ct);
        var row = await Find(actor, Code(code), ct);
        MayEdit(actor, row);
        return row.Version;
    }

    private Task DeleteDraft(Guid actorId, string formKey, CancellationToken ct) =>
        drafts?.DeleteAsync(actorId, formKey, ct) ?? Task.CompletedTask;

    private static void MayEdit(CustomerActor actor, CustomerRecord row)
    {
        if (actor.Role != UserRole.SalesManager && row.OwnerId != actor.Id) throw new BusinessException("FORBIDDEN", 403);
    }
    private async Task<CustomerView> View(CustomerRecord row, CancellationToken ct)
    {
        var history = (await repository.History(row.Id, ct))
            .Select(ReadHistory).ToArray();
        var decisions = (await repository.Decisions(row.Id, ct))
            .Select(d => new CustomerDecisionView(d.Type, d.Reason, d.Basis, d.Plan, d.By, d.At)).ToArray();
        return new(row.Code, row.Name, row.TaxCode, row.Address, row.Representative, row.ContactName, row.ContactTitle,
            row.Phone, row.Email, row.Group, row.Services, Status(row.Status), row.OwnerId, row.OwnerName, row.Version,
            row.CreatedAt, row.CreatedBy, history, row.LegacyInterestedServices, decisions);
    }
    private async Task<T?> Replay<T>(Guid actor, string operation, string key, string hash, Guid? customer, CancellationToken ct)
        where T : class
    {
        var receipt = await repository.Receipt(actor, operation, key, ct);
        if (receipt is null) return null;
        if (receipt.Hash != hash || customer is { } id && id != receipt.CustomerId)
            throw new BusinessException("IDEMPOTENCY_KEY_REUSED", 409);
        return JsonSerializer.Deserialize<T>(receipt.Response, Json)!;
    }
    private static CustomerValues Values(CustomerDraft d) => new(d.Name!, d.TaxCode!, d.Address!, d.Representative!,
        d.ContactName!, d.ContactTitle!, d.Phone!, d.Email!, d.CustomerGroup!, d.ServiceGroups!);
    private Task Receipt(Guid actor, string operation, string key, string hash, Guid customer, object response, CancellationToken ct) =>
        repository.SaveReceipt(actor, operation, key, hash, customer, JsonSerializer.Serialize(response, Json), ct);
    private static string Snapshot(CustomerRecord row, object? decision = null) => JsonSerializer.Serialize(new
    {
        row.Code, row.Name, row.TaxCode, row.Address, row.Representative, row.ContactName, row.ContactTitle,
        row.Phone, row.Email, customerGroup = row.Group, serviceGroups = row.Services, row.OwnerId, row.Version, decision
    }, Json);
    private Task Audit(Guid actor, string action, CustomerRecord? before, CustomerRecord after,
        string? reason, CancellationToken ct, object? decision = null) =>
        repository.Audit(new(actor, after.Id, "Customer", action, before?.Status, after.Status,
            before is null ? null : Snapshot(before), Snapshot(after, decision), reason), ct);
    internal static CustomerHistory ReadHistory(CustomerAuditRecord record)
    {
        using var afterDocument = JsonDocument.Parse(record.ValueAfter!);
        var after = afterDocument.RootElement;
        // Existing append-only rows keep their original payload; new rows use the shared audit schema.
        if (after.TryGetProperty("action", out _) && after.TryGetProperty("by", out _))
            return JsonSerializer.Deserialize<CustomerHistory>(after, Json)!;
        using var beforeDocument = record.ValueBefore is null ? null : JsonDocument.Parse(record.ValueBefore);
        var before = beforeDocument?.RootElement;
        var changes = new List<CustomerChange>();
        if (before is { } previous)
            foreach (var field in new[] { "name", "address", "representative", "contactName", "contactTitle", "phone", "email", "customerGroup", "serviceGroups" })
            {
                var oldValue = previous.TryGetProperty(field, out var old) ? old.Clone() : (JsonElement?)null;
                var newValue = after.TryGetProperty(field, out var next) ? next.Clone() : (JsonElement?)null;
                if (oldValue is null && newValue is null) continue;
                if (oldValue is not null && newValue is not null && JsonElement.DeepEquals(oldValue.Value, newValue.Value)) continue;
                changes.Add(new(field, oldValue ?? JsonSerializer.SerializeToElement<object?>(null),
                    newValue ?? JsonSerializer.SerializeToElement<object?>(null)));
            }
        string Value(JsonElement? value, string key) => value is { ValueKind: JsonValueKind.Object } obj &&
            obj.TryGetProperty(key, out var element) ? element.GetString() ?? "" : "";
        string note = record.Note ?? "";
        if (record.Action == "CUSTOMER_TAX_CHANGED")
        {
            changes.Add(new("taxCode", Value(before, "taxCode"), Value(after, "taxCode")));
            note += " · Căn cứ đối chiếu: " + Value(after, "basis");
        }
        if (record.Action == "CONTACT_PRIMARY")
            changes.Add(new("contactName", Value(before, "primary"), Value(after, "primary")));
        if (record.Action is "CONTACT_ADDED" or "CONTACT_EDITED" or "CONTACT_REMOVED")
        {
            var oldPerson = before is { } b1 && b1.TryGetProperty("person", out var p1) ? p1 : (JsonElement?)null;
            var newPerson = after.TryGetProperty("person", out var p2) ? p2 : (JsonElement?)null;
            foreach (var (key, field) in new[] { ("name","personName"), ("title","contactTitle"), ("role","workRole"), ("email","email"), ("phone","phone") })
                if (Value(oldPerson, key) != Value(newPerson, key))
                    changes.Add(new(field, Value(oldPerson, key), Value(newPerson, key)));
        }
        var label = record.Action switch
        {
            "CUSTOMER_CREATED" => "Tạo hồ sơ khách hàng", "CUSTOMER_TAX_CHANGED" => "Thay đổi mã số thuế",
            "CONTACT_ADDED" => "Thêm người liên hệ", "CONTACT_EDITED" => "Sửa người liên hệ",
            "CONTACT_REMOVED" => "Loại người liên hệ", "CONTACT_PRIMARY" => "Đặt người liên hệ chính",
            _ => "Cập nhật thông tin"
        };
        return new(label,
            record.ActorName ?? "Không rõ", record.ActedAt, after.GetProperty("version").GetInt32(),
            before is { } b && b.TryGetProperty("version", out var version) ? version.GetInt32() : null,
            note, changes.Count == 0 ? null : changes.ToArray());
    }
    internal static string Fold(string value) => new string(value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
        .Select(c => c == 'đ' ? 'd' : c).ToArray()).Normalize(NormalizationForm.FormC);

    public async Task<CustomerView> Get(Guid actorId, string code, CancellationToken ct) =>
        await View(await Find(await Actor(actorId, ct), code, ct), ct);

    /// <summary>Identity and contact only, without history or status decisions.</summary>
    public async Task<CustomerView> GetForContractReader(QTKD.Domain.Contracts.Actor reader, string code, CancellationToken ct)
    {
        var row = await repository.FindForContractReader(reader, Code(code), ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return new(row.Code, row.Name, row.TaxCode, row.Address, row.Representative, row.ContactName, row.ContactTitle,
            row.Phone, row.Email, row.Group, row.Services, Status(row.Status), row.OwnerId, row.OwnerName, row.Version,
            row.CreatedAt, row.CreatedBy, [], row.LegacyInterestedServices, []);
    }

    public async Task<CustomerSearchResult> Search(Guid actorId, string? keyword, string? status, string? sort, int page, int size, CancellationToken ct)
    {
        if (page < 1 || !new[] { 8, 10, 20, 50 }.Contains(size) || !new[] { "all", "active", "suspended" }.Contains(status)
            || !new[] { "updated-desc", "name-asc", "code-asc", "updated-asc", "name-desc", "code-desc", "taxCode-asc", "taxCode-desc", "status-asc", "status-desc" }.Contains(sort) || (keyword?.Length ?? 0) > 200)
            throw new BusinessException("INVALID_QUERY", 400);
        var actor = await Actor(actorId, ct);
        await using var tx = await repository.Begin(ct, repeatableRead: true);
        var result = await repository.Search(actor, Fold(keyword ?? ""), status!, sort!, page, size, ct);
        await tx.Commit(ct);
        return new(result.Items.Select(r => new CustomerListItem(r.Code, r.Name, r.Address, r.TaxCode, Status(r.Status), r.UpdatedAt)).ToArray(),
            result.Total, page, size);
    }

    /// <summary>UC-CHUNG-07 A2: latest suspend/reactivate decisions of customers visible to the actor, one query.</summary>
    public async Task<CustomerRecentDecisionResult> RecentStatusDecisions(Guid actorId, int size, CancellationToken ct)
    {
        if (size is < 1 or > 20) throw new BusinessException("INVALID_QUERY", 400);
        var actor = await Actor(actorId, ct);
        var rows = await repository.RecentDecisions(actor, size, ct);
        return new(rows.Select(r => new CustomerRecentDecisionView(r.CustomerCode, r.CustomerName, r.Type, r.Reason, r.By, r.At)).ToArray());
    }

    public async Task<CreateCustomerResult> Create(Guid actorId, Guid sessionId, string key, CreateCustomerRequest request, CancellationToken ct)
    {
        Key(key); var hash = Hash(request);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.create", ct);
        await repository.LockRequest(actorId, "create", key, ct);
        var replay = await Replay<CreateCustomerResult>(actorId, "create", key, hash, null, ct);
        if (replay is not null)
        {
            // Recheck visibility before replaying a previously stored response.
            await Find(actor, replay.Customer.Code, ct);
            await tx.Commit(ct); return replay with { Replayed = true };
        }
        var inserted = await repository.Insert(actor, Values(Validate(request.Draft)), ct);
        if (inserted.Id is not { } id)
        {
            var duplicate = inserted.Duplicate;
            var existing = duplicate is null ? null : new DuplicateCustomerReference(duplicate.Code, duplicate.Name, duplicate.TaxCode, Status(duplicate.Status));
            throw new BusinessException("DUPLICATE_TAX_CODE", 409, new { existing });
        }
        var row = await Find(actor, id, ct);
        await Audit(actorId, "CUSTOMER_CREATED", null, row, null, ct);
        await DeleteDraft(actorId, DraftKeys.CustomerNew, ct);
        var response = new CreateCustomerResult(await View(row, ct), false);
        await Receipt(actorId, "create", key, hash, id, response, ct);
        await tx.Commit(ct); return response;
    }

    public async Task<UpdateCustomerResult> Update(Guid actorId, Guid sessionId, string code, string key, UpdateCustomerRequest request, CancellationToken ct)
    {
        Key(key); var customerCode = Code(code); var hash = Hash(request);
        if (request.Draft?.TaxCode is not null) throw new BusinessException("IMMUTABLE_FIELD", 400);
        await using var tx = await repository.Begin(ct);
        var actor = await Authorize(actorId, sessionId, "customers.update", ct);
        await repository.LockRequest(actorId, "update", key, ct);
        var row = await Find(actor, customerCode, ct, locked: true); MayEdit(actor, row);
        var replay = await Replay<UpdateCustomerResult>(actorId, "update", key, hash, row.Id, ct);
        if (replay is not null) { await tx.Commit(ct); return replay with { Replayed = true }; }
        if (request.BaseVersion != row.Version)
            throw new BusinessException("CONFLICT", 409, new { latest = await View(row, ct) });
        var reason = RequiredReason(request.Reason);
        var draft = request.Draft;
        var needsPersonChannel = string.IsNullOrWhiteSpace(draft?.Phone) && string.IsNullOrWhiteSpace(draft?.Email);
        var d = Validate(draft, row.TaxCode, row.Group, needsPersonChannel &&
            (await repository.Contacts(row.Id, ct)).Any(c => c.Phone != "" || c.Email != ""));
        if (row.ContactName != d.ContactName || row.ContactTitle != d.ContactTitle)
            throw new BusinessException("CONTACT_DIRECTORY_REQUIRED", 400);
        var changes = new List<CustomerChange>();
        void Change(string field, string before, string after) { if (before != after) changes.Add(new(field, before, after)); }
        Change("name", row.Name, d.Name!); Change("address", row.Address, d.Address!); Change("representative", row.Representative, d.Representative!);
        Change("contactName", row.ContactName, d.ContactName!); Change("contactTitle", row.ContactTitle, d.ContactTitle!);
        Change("phone", row.Phone, d.Phone!); Change("email", row.Email, d.Email!); Change("customerGroup", row.Group, d.CustomerGroup!);
        if (!row.Services.SequenceEqual(d.ServiceGroups!)) changes.Add(new("serviceGroups", row.Services, d.ServiceGroups!));
        if (changes.Count == 0) throw new BusinessException("NO_CHANGES", 400);
        await repository.Update(row.Id, Values(d), ct);
        await DeleteDraft(actorId, DraftKeys.EditCustomer(row.Code, "edit"), ct);
        var updated = await Find(actor, row.Id, ct);
        await Audit(actorId, "CUSTOMER_UPDATED", row, updated, reason, ct);
        var response = new UpdateCustomerResult(await View(updated, ct), changes.Select(c => c.Field).ToArray(), false);
        await Receipt(actorId, "update", key, hash, row.Id, response, ct);
        await tx.Commit(ct); return response;
    }
}
