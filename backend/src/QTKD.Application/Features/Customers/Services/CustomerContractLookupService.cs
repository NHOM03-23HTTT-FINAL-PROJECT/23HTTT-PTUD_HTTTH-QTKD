using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Customers;

/// <summary>Read-only lookup of a customer's contracts and appendices within the actor's contract scope.</summary>
public sealed class CustomerContractLookupService(ICustomerContractLookupRepository repository)
{
    public const int MaxContentLength = 2000;
    private static readonly int[] Sizes = [10, 20, 50];

    public async Task<ContractCustomerPage> Customers(Actor actor, string? keyword, int? page, int? size, CancellationToken ct, string[]? statuses = null, string? sort = null, bool descending = false)
    {
        var term = CustomerService.Fold(keyword ?? "");
        var (p, s) = (page ?? 1, size ?? 20);
        if (p < 1 || !Sizes.Contains(s) || term.Length > 200) throw new BusinessException("INVALID_QUERY", 400);
        if (statuses is { } selected && (selected.Length > 2 || selected.Any(status => status is not ("active" or "suspended"))) ||
            sort is not (null or "" or "code" or "name" or "tax" or "contracts" or "status"))
            throw new BusinessException("INVALID_QUERY", 400);
        var (items, total) = await repository.CustomersAsync(actor, term, p, s, ct, statuses, sort, descending);
        return new(items.Select(i => new ContractCustomerItem(i.Code, i.Name, i.TaxCode, Status(i.Status), i.Contracts)).ToArray(), total, p, s);
    }

    public async Task<ContractCustomerView> Customer(Actor actor, string code, CancellationToken ct)
    {
        var c = await Find(actor, code, ct);
        return new(c.Code, c.Name, c.TaxCode, c.Address, c.Representative, Status(c.Status), c.StatusReason, c.StatusSince);
    }

    public async Task<CustomerContractList> Contracts(Actor actor, string code, CustomerContractQuery query, CancellationToken ct)
    {
        var filter = Filter(query);
        var customer = await Find(actor, code, ct);
        var rows = await repository.ContractsAsync(actor, customer.Id, filter, ct);
        return new(rows.Select(r => new CustomerContractItem(r.Code, r.Title, r.Start, r.End, r.Status.ToString(), r.Appendices)).ToArray());
    }

    public async Task<CustomerAppendixList> Appendices(Actor actor, string code, string contractCode, CancellationToken ct)
    {
        var contract = await Contract(actor, code, contractCode, ct);
        var rows = await repository.AppendicesAsync(contract.Id, ct);
        return new(contract.Code, rows.Select(r => new CustomerAppendixItem(r.Code, r.Title, Types(r.AdjustmentTypes),
            r.EffectiveFrom, r.ApplicableUntil, r.Status.ToString())).ToArray());
    }

    public async Task<SupplementRequestResult> RequestSupplement(Actor actor, string code, SupplementRequest request, CancellationToken ct)
    {
        var content = request.Content?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(request.ContractCode))
            throw new BusinessException("VALIDATION", 400, new { field = "contractCode", message = "Vui lòng chọn hợp đồng." });
        if (content.Length == 0 || content.Length > MaxContentLength)
            throw new BusinessException("VALIDATION", 400, new { field = "content", message = "Vui lòng nhập nội dung cần làm rõ (tối đa 2000 ký tự)." });
        var contract = await Contract(actor, code, request.ContractCode, ct);
        var document = string.IsNullOrWhiteSpace(request.AppendixCode)
            ? await repository.DocumentAsync(contract.Id, ct)
            : await repository.AppendixAsync(contract.Id, request.AppendixCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        var at = await repository.AddSupplementRequestAsync(actor, document, content, ct);
        return new(document.Code, at);
    }

    public static ContractPeriodFilter Filter(CustomerContractQuery query)
    {
        ContractStatus? status = null;
        if (!string.IsNullOrEmpty(query.Status))
            status = Enum.GetNames<ContractStatus>().FirstOrDefault(n => n.Equals(query.Status, StringComparison.OrdinalIgnoreCase)) is { } name
                && Enum.TryParse<ContractStatus>(name, out var value)
                ? value : throw new BusinessException("INVALID_QUERY", 400);
        var from = Date(query.From);
        var to = Date(query.To);
        if (from is { } start && to is { } end && start > end) throw new BusinessException("INVALID_DATE_RANGE", 400);
        return new(status, from, to);
    }

    private async Task<LookupCustomer> Find(Actor actor, string code, CancellationToken ct) =>
        Regex.IsMatch(code, "^KH-[0-9]{6,19}$", RegexOptions.CultureInvariant)
            ? await repository.CustomerAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404)
            : throw new BusinessException("NOT_FOUND", 404);

    private async Task<LookupContractRow> Contract(Actor actor, string code, string contractCode, CancellationToken ct)
    {
        var customer = await Find(actor, code, ct);
        return await repository.ContractAsync(actor, customer.Id, contractCode, ct) ?? throw new BusinessException("NOT_FOUND", 404);
    }

    private static DateOnly? Date(string? value) =>
        string.IsNullOrEmpty(value) ? null
        : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date
        : throw new BusinessException("INVALID_QUERY", 400);

    private static string Status(string value) => value == "Active" ? "active" : "suspended";

    private static string[] Types(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return []; }
    }
}
