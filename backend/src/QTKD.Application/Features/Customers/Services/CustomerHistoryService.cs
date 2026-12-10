using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Customers;

namespace QTKD.Application.Features.Customers;

/// <summary>Read-only change history of one customer, newest first.</summary>
public sealed class CustomerHistoryService(ICustomerHistoryRepository repository)
{
    public const int DefaultSize = 20;
    public const int MaxSize = 100;
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly Dictionary<string, string[]> Groups = new(StringComparer.Ordinal)
    {
        ["created"] = ["CUSTOMER_CREATED"],
        ["updated"] = ["CUSTOMER_UPDATED"],
        ["tax-code"] = ["CUSTOMER_TAX_CHANGED"],
        ["suspended"] = ["CUSTOMER_SUSPENDED"],
        ["reactivated"] = ["CUSTOMER_REACTIVATED"],
        ["contacts"] = ["CONTACT_ADDED", "CONTACT_EDITED", "CONTACT_REMOVED", "CONTACT_PRIMARY"],
    };
    private static readonly string[] AllActions = Groups.Values.SelectMany(a => a).ToArray();

    public async Task<CustomerHistoryPage> List(Guid actorId, string code, CustomerHistoryQuery query, CancellationToken ct)
    {
        var filter = Filter(query);
        var customer = await Customer(actorId, code, ct);
        var (rows, total) = await repository.List(customer.Id, filter, ct);
        var actors = await repository.Actors(customer.Id, AllActions, ct);
        return new(customer.Code, customer.Name, Status(customer.Status)!, rows.Select(Entry).ToArray(), total, filter.Page, filter.Size,
            actors.Select(a => new CustomerHistoryActor(a.Id, a.Name)).ToArray());
    }

    public async Task<CustomerHistoryDetail> Get(Guid actorId, string code, Guid id, CancellationToken ct)
    {
        var customer = await Customer(actorId, code, ct);
        var row = await repository.Find(customer.Id, id, AllActions, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return new(Entry(row), Json(row.ValueBefore), Json(row.ValueAfter));
    }

    public static CustomerHistoryFilter Filter(CustomerHistoryQuery query)
    {
        var from = Date(query.From);
        var to = Date(query.To);
        if (from is { } start && to is { } end && start > end) throw new BusinessException("INVALID_DATE_RANGE", 400);
        string[] actions = AllActions;
        if (!string.IsNullOrEmpty(query.Action) && !Groups.TryGetValue(query.Action, out actions!))
            throw new BusinessException("INVALID_QUERY", 400);
        var page = query.Page ?? 1;
        var size = query.Size ?? DefaultSize;
        if (page < 1 || size is < 1 or > MaxSize) throw new BusinessException("INVALID_QUERY", 400);
        return new(Utc(from), Utc(to?.AddDays(1)), query.ActorId, actions, page, size);
    }

    private async Task<HistoryCustomer> Customer(Guid actorId, string code, CancellationToken ct) =>
        Regex.IsMatch(code, "^KH-[0-9]{6,19}$", RegexOptions.CultureInvariant)
            ? await repository.FindVisible(actorId, code, ct) ?? throw new BusinessException("NOT_FOUND", 404)
            : throw new BusinessException("NOT_FOUND", 404);

    private static DateOnly? Date(string? value) =>
        string.IsNullOrEmpty(value) ? null
        : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
        : throw new BusinessException("INVALID_QUERY", 400);

    private static DateTime? Utc(DateOnly? date) =>
        date is { } d ? DateTime.SpecifyKind(d.ToDateTime(TimeOnly.MinValue) - VietnamOffset, DateTimeKind.Utc) : null;

    private static string? Status(string? value) => value switch { "Active" => "active", "Suspended" => "suspended", _ => value };

    private static JsonElement? Json(string? value)
    {
        if (value is null) return null;
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    public static CustomerHistoryEntry Entry(CustomerHistoryRow row)
    {
        string? reason = row.Note;
        CustomerChange[]? changes = null;
        if (row.Action is "CUSTOMER_SUSPENDED" or "CUSTOMER_REACTIVATED")
            changes = [new("status", Status(row.StatusBefore) ?? "", Status(row.StatusAfter) ?? "")];
        else if (row.ValueAfter is not null)
        {
            var history = CustomerService.ReadHistory(new CustomerAuditRecord(row.Action, row.ActorName, row.At, row.ValueBefore, row.ValueAfter, row.Note));
            reason = history.Reason; changes = history.Changes;
        }
        return new(row.Id, row.Action, Label(row.Action), row.ActorId, row.ActorName ?? "Không rõ", row.At,
            Status(row.StatusBefore), Status(row.StatusAfter), string.IsNullOrEmpty(reason) ? null : reason, changes);
    }

    private static string Label(string action) => action switch
    {
        "CUSTOMER_CREATED" => "Tạo hồ sơ khách hàng",
        "CUSTOMER_UPDATED" => "Cập nhật thông tin",
        "CUSTOMER_TAX_CHANGED" => "Thay đổi mã số thuế",
        "CUSTOMER_SUSPENDED" => "Tạm ngưng hợp tác",
        "CUSTOMER_REACTIVATED" => "Kích hoạt lại",
        "CONTACT_ADDED" => "Thêm người liên hệ",
        "CONTACT_EDITED" => "Sửa người liên hệ",
        "CONTACT_REMOVED" => "Loại người liên hệ",
        "CONTACT_PRIMARY" => "Đặt người liên hệ chính",
        _ => action
    };
}
