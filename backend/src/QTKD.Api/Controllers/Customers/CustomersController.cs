using QTKD.Domain.Contracts;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QTKD.Api.Filters;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Application.Features.Identity;

namespace QTKD.Api.Controllers.Customers;

[ApiController]
[Route("api/v1/customers")]
[Authorize(Policy = "customers.view")]
[TypeFilter(typeof(CustomerPersistenceExceptionFilter))]
public sealed class CustomersController(CustomerService service, ICurrentActor currentActor, IIdentityService identity,
    QTKD.Application.Features.Prices.PriceVersionService prices) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] CreateFields = ["name", "taxCode", "address", "representative", "contactName", "contactTitle", "phone", "email", "customerGroup", "serviceGroups"];
    private static readonly string[] UpdateFields = CreateFields.Where(x => x != "taxCode").ToArray();
    private string Key => Request.Headers["Idempotency-Key"].ToString();
    private Guid Session => Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : throw new BusinessException("SESSION_ENDED", 401);
    private async Task<Guid> Actor(CancellationToken ct) => (await currentActor.Get(ct)).Id;

    // Reject attempts to write server-owned fields rather than silently dropping them.
    private static T Parse<T>(JsonElement body, string[] outer, string[] draftFields)
    {
        if (body.ValueKind != JsonValueKind.Object || body.EnumerateObject().Any(p => !outer.Contains(p.Name)))
            throw new BusinessException("IMMUTABLE_FIELD", 400);
        if (body.TryGetProperty("draft", out var draft) && (draft.ValueKind != JsonValueKind.Object || draft.EnumerateObject().Any(p => !draftFields.Contains(p.Name))))
            throw new BusinessException("IMMUTABLE_FIELD", 400);
        try { return JsonSerializer.Deserialize<T>(body, Json) ?? throw new BusinessException("VALIDATION", 400); }
        catch (JsonException) { throw new BusinessException("VALIDATION", 400); }
    }

    [HttpGet]
    public async Task<CustomerSearchResult> Search(CancellationToken ct, string? keyword, string? status, string? sort, int? page, int? size) =>
        await service.Search(await Actor(ct), keyword, status ?? "active", sort ?? "updated-desc", page ?? 1, size ?? 8, ct);

    [HttpGet("status-decisions")]
    public async Task<CustomerRecentDecisionResult> RecentStatusDecisions(CancellationToken ct, int? size) =>
        await service.RecentStatusDecisions(await Actor(ct), size ?? 5, ct);

    [HttpGet("form-options")]
    public object FormOptions() => new
    {
        // Provisional Sprint 1 options, pending the shared catalog integration.
        customerGroups = new[] { new { code = "XNK", label = "Doanh nghiệp xuất nhập khẩu" }, new { code = "HANG_TAU", label = "Hãng tàu / đại lý hãng tàu" }, new { code = "SAN_XUAT", label = "Doanh nghiệp sản xuất" }, new { code = "FORWARDER", label = "Công ty logistics / forwarder" }, new { code = "THUONG_MAI", label = "Doanh nghiệp thương mại" } },
        serviceGroups = new[] { new { code = "LUU_KHO", label = "Lưu kho" }, new { code = "BOC_XEP", label = "Bốc xếp" }, new { code = "VAN_CHUYEN_ND", label = "Vận chuyển nội địa" }, new { code = "KHAI_THAC_CANG", label = "Khai thác cảng" }, new { code = "VAN_HANH_TB", label = "Vận hành thiết bị" } }
    };

    [HttpGet("{code}")]
    public async Task<CustomerView> Get(string code, CancellationToken ct) => await service.Get(await Actor(ct), code, ct);

    [HttpPost, RequireCsrf, Authorize(Policy = "customers.create")]
    public async Task<CreateCustomerResult> Create(JsonElement body, CancellationToken ct) =>
        await service.Create(await Actor(ct), Session, Key, Parse<CreateCustomerRequest>(body, ["draft", "draftCode", "draftVersion"], CreateFields), ct);

    [HttpGet("draft"), Authorize(Policy = "customers.create")]
    public async Task<object> CurrentDraft(CancellationToken ct) => new { draft = await service.CurrentDraft(await Actor(ct), ct) };

    [HttpPut("draft"), RequireCsrf, Authorize(Policy = "customers.create")]
    public async Task<CustomerDraftSaved> AutosaveDraft(JsonElement body, CancellationToken ct) =>
        await service.AutosaveDraft(await Actor(ct), Session, Parse<AutosaveCustomerRequest>(body, ["code", "baseVersion", "draft"], CreateFields), ct);

    [HttpDelete("draft/{code}"), RequireCsrf, Authorize(Policy = "customers.create")]
    public async Task<IActionResult> DiscardDraft(string code, CancellationToken ct)
    {
        await service.DiscardDraft(await Actor(ct), Session, code, ct);
        return NoContent();
    }

    [HttpGet("{code}/edit-drafts")]
    public async Task<JsonElement> EditDrafts(string code, CancellationToken ct) => await service.EditDrafts(await Actor(ct), code, ct);

    [HttpPut("{code}/edit-drafts/{form}"), RequireCsrf]
    public async Task<IActionResult> SaveEditDraft(string code, string form, SaveEditDraftRequest body, CancellationToken ct)
    {
        await service.SaveEditDraft(await Actor(ct), Session, code, form, body, ct);
        return NoContent();
    }

    [HttpDelete("{code}/edit-drafts/{form}"), RequireCsrf]
    public async Task<IActionResult> DiscardEditDraft(string code, string form, CancellationToken ct)
    {
        await service.DiscardEditDraft(await Actor(ct), Session, code, form, ct);
        return NoContent();
    }

    [HttpPatch("{code}"), RequireCsrf, Authorize(Policy = "customers.update")]
    public async Task<UpdateCustomerResult> Update(string code, JsonElement body, CancellationToken ct) =>
        await service.Update(await Actor(ct), Session, code, Key, Parse<UpdateCustomerRequest>(body, ["baseVersion", "draft", "reason"], UpdateFields), ct);

    [HttpGet("{code}/contacts")]
    public async Task<QTKD.Domain.Customers.ContactPerson[]> Contacts(string code, CancellationToken ct) =>
        await service.CurrentContacts(await Actor(ct), code, ct);

    [HttpGet("{code}/edit-context")]
    public async Task<CustomerEditContext> EditContext(string code, CancellationToken ct, bool taxOnly = false, bool contactsOnly = false) =>
        await service.EditContext(await Actor(ct), Session, code, taxOnly, contactsOnly, ct);

    [HttpGet("{code}/receipts/{operation}")]
    public async Task<object> Receipt(string code, string operation, CancellationToken ct) =>
        new { result = await service.DirectoryReceipt(await Actor(ct), Session, code, operation, Key, ct) };

    [HttpPost("{code}/tax-code"), RequireCsrf, Authorize(Policy = "customers.change-tax")]
    public async Task<DirectoryResult> Tax(string code, TaxChangeRequest body, CancellationToken ct) =>
        await service.ChangeTax(await Actor(ct), Session, code, Key, body, ct);

    [HttpPost("{code}/contacts"), RequireCsrf, Authorize(Policy = "customers.update")]
    public async Task<DirectoryResult> AddPerson(string code, PersonRequest body, CancellationToken ct) =>
        await service.SavePerson(await Actor(ct), Session, code, null, Key, body, ct);

    [HttpPut("{code}/contacts/{id:guid}"), RequireCsrf, Authorize(Policy = "customers.update")]
    public async Task<DirectoryResult> EditPerson(string code, Guid id, PersonRequest body, CancellationToken ct) =>
        await service.SavePerson(await Actor(ct), Session, code, id, Key, body, ct);

    [HttpPost("{code}/contacts/{id:guid}/remove"), RequireCsrf, Authorize(Policy = "customers.update")]
    public async Task<DirectoryResult> RemovePerson(string code, Guid id, RemovePersonRequest body, CancellationToken ct) =>
        await service.RemovePerson(await Actor(ct), Session, code, id, Key, body, ct);

    [HttpPost("{code}/contacts/primary"), RequireCsrf, Authorize(Policy = "customers.update")]
    public async Task<DirectoryResult> Primary(string code, PrimaryRequest body, CancellationToken ct) =>
        await service.ChoosePrimary(await Actor(ct), Session, code, Key, body, ct);

    [HttpGet("{code}/coordination")]
    public async Task<QTKD.Domain.Customers.CustomerCoordination[]> Coordination(string code, CancellationToken ct) =>
        await service.CustomerCoordination(await Actor(ct), code, ct);

    [HttpGet("{code}/status-permissions")]
    public async Task<CustomerStatusPermissions> Permissions(string code, CancellationToken ct) => await service.GetStatusPermissions(await Actor(ct), code, ct);

    [HttpGet("{code}/reactivation-context")]
    public async Task<ReactivationContext> ReactivationContext(string code, CancellationToken ct) => await service.GetReactivationContext(await Actor(ct), code, ct);

    [HttpPost("{code}/reactivate"), RequireCsrf]
    public async Task<StatusChangeResult> Reactivate(string code, ReactivateCustomerRequest request, CancellationToken ct) =>
        await service.Reactivate(await Actor(ct), Session, code, Key, request, ct);

    [HttpGet("suspension-reason-groups")]
    public SuspensionReasonGroup[] SuspensionReasons() => CustomerService.SuspensionReasons;

    [HttpGet("{code}/suspension-review")]
    public async Task<SuspensionReview> SuspensionReview(string code, CancellationToken ct) =>
        await service.GetSuspensionReview(await Actor(ct), code, ct);

    [HttpPost("{code}/suspend"), RequireCsrf]
    public async Task<StatusChangeResult> Suspend(string code, JsonElement body, CancellationToken ct) =>
        await service.Suspend(await Actor(ct), Session, code, Key, Parse<SuspendCustomerRequest>(body,
            ["baseVersion", "reasonGroup", "reason", "evidence", "plan", "coordinationNote", "reviewToken"], []), ct);

    [HttpGet("{code}/records/{group}")]
    public async Task<object> Records(string code, string group, [FromServices] IContractRepository contracts, CancellationToken ct)
    {
        var actor = await Actor(ct);
        await service.Get(actor, code, ct);
        if (group == "priceLists") return await prices.List(actor, code, ct);
        var permission = group switch { "contracts" => "contracts.view", "payments" => "payments.view", _ => throw new BusinessException("NOT_FOUND", 404) };
        if (!await identity.HasPermission(actor, permission, ct)) throw new BusinessException("FORBIDDEN", 403);
        if (group == "contracts") return await contracts.CustomerContractsAsync(await currentActor.Get(ct), code, ct);
        throw new BusinessException("SOURCE_UNAVAILABLE", 503);
    }
}
