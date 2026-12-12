using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Customers;

public sealed class CustomerContractLookupServiceTests
{
    private sealed class Repository : ICustomerContractLookupRepository
    {
        public LookupCustomer? Customer = new(Guid.NewGuid(), "KH-000001", "Khách", "0100000001", "Địa chỉ", "Đại diện", "Active", null, null);
        public LookupContractRow? Contract = new(Guid.NewGuid(), "HD-001", "Hợp đồng", new(2026, 1, 1), new(2026, 12, 31), ContractStatus.Active, 1);
        public LookupDocument? Appendix;
        public (LookupDocument Document, string Content)? Saved;
        public Task<(LookupCustomerRow[] Items, int Total)> CustomersAsync(Actor actor, string term, int page, int size, CancellationToken ct, string[]? statuses = null, string? sort = null, bool descending = false) =>
            Task.FromResult((new[] { new LookupCustomerRow("KH-000001", "Khách", "0100000001", "Suspended", 2) }, 1));
        public Task<LookupCustomer?> CustomerAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult(Customer);
        public Task<LookupContractRow[]> ContractsAsync(Actor actor, Guid customer, ContractPeriodFilter filter, CancellationToken ct) =>
            Task.FromResult(Contract is null ? Array.Empty<LookupContractRow>() : [Contract]);
        public Task<LookupContractRow?> ContractAsync(Actor actor, Guid customer, string contractCode, CancellationToken ct) => Task.FromResult(Contract);
        public Task<LookupAppendixRow[]> AppendicesAsync(Guid contract, CancellationToken ct) =>
            Task.FromResult(new[] { new LookupAppendixRow("PL-001", "Phụ lục", """["term","price"]""", new(2026, 6, 1), null, ContractStatus.Active) });
        public Task<LookupDocument?> AppendixAsync(Guid contract, string appendixCode, CancellationToken ct) => Task.FromResult(Appendix);
        public Task<LookupDocument> DocumentAsync(Guid contract, CancellationToken ct) =>
            Task.FromResult(new LookupDocument(contract, "HD-001", "Hợp đồng", Guid.NewGuid()));
        public Task<DateTime> AddSupplementRequestAsync(Actor actor, LookupDocument document, string content, CancellationToken ct)
        { Saved = (document, content); return Task.FromResult(DateTime.UnixEpoch); }
    }

    private static readonly Actor Lawyer = new(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Luật sư");

    [Fact]
    public void Filter_accepts_status_name_and_dates()
    {
        var filter = CustomerContractLookupService.Filter(new() { Status = "signed", From = "2026-01-01", To = "2026-06-30" });
        Assert.Equal((ContractStatus.Signed, new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)), (filter.Status, filter.From, filter.To));
    }

    [Theory]
    [InlineData("Unknown", null, null, "INVALID_QUERY")]
    [InlineData("5", null, null, "INVALID_QUERY")]
    [InlineData(null, "2026/01/01", null, "INVALID_QUERY")]
    [InlineData(null, "2026-06-01", "2026-01-01", "INVALID_DATE_RANGE")]
    public void Filter_rejects_invalid_values(string? status, string? from, string? to, string code) =>
        Assert.Equal(code, Assert.Throws<BusinessException>(() => CustomerContractLookupService.Filter(new() { Status = status, From = from, To = to })).Code);

    [Fact]
    public async Task Customer_outside_contract_scope_is_not_found()
    {
        var service = new CustomerContractLookupService(new Repository { Customer = null });
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(() => service.Customer(Lawyer, "KH-000001", default))).Status);
    }

    [Fact]
    public async Task Customers_reject_unsupported_page_size()
    {
        var service = new CustomerContractLookupService(new Repository());
        await Assert.ThrowsAsync<BusinessException>(() => service.Customers(Lawyer, null, 1, 7, default));
        Assert.Equal("suspended", Assert.Single((await service.Customers(Lawyer, " Khách ", null, null, default)).Items).Status);
    }

    [Fact]
    public async Task Appendices_list_adjustment_types()
    {
        var list = await new CustomerContractLookupService(new Repository()).Appendices(Lawyer, "KH-000001", "HD-001", default);
        Assert.Equal(["term", "price"], Assert.Single(list.Items).AdjustmentTypes);
    }

    [Theory]
    [InlineData(null, "Nội dung", "contractCode")]
    [InlineData("HD-001", "   ", "content")]
    public async Task Supplement_request_requires_contract_and_content(string? contract, string content, string field)
    {
        var repository = new Repository();
        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            new CustomerContractLookupService(repository).RequestSupplement(Lawyer, "KH-000001", new(contract, null, content), default));
        Assert.Equal("VALIDATION", error.Code);
        Assert.Contains(field, error.Details!.ToString());
        Assert.Null(repository.Saved);
    }

    [Fact]
    public async Task Supplement_request_targets_contract_or_appendix()
    {
        var repository = new Repository();
        var service = new CustomerContractLookupService(repository);
        var result = await service.RequestSupplement(Lawyer, "KH-000001", new("HD-001", null, "  Thiếu phụ lục giá  "), default);
        Assert.Equal(("HD-001", "Thiếu phụ lục giá"), (result.DocumentCode, repository.Saved!.Value.Content));

        await Assert.ThrowsAsync<BusinessException>(() => service.RequestSupplement(Lawyer, "KH-000001", new("HD-001", "PL-404", "Nội dung"), default));
        repository.Appendix = new(Guid.NewGuid(), "PL-001", "Phụ lục", Guid.NewGuid());
        Assert.Equal("PL-001", (await service.RequestSupplement(Lawyer, "KH-000001", new("HD-001", "PL-001", "Nội dung"), default)).DocumentCode);
    }
}
