using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Customers;

public sealed class CustomerHistoryServiceTests
{
    private sealed class Repository : ICustomerHistoryRepository
    {
        public HistoryCustomer? Customer = new(Guid.NewGuid(), "KH-000001", "Khách", "Suspended");
        public CustomerHistoryFilter? Filter;
        public CustomerHistoryRow[] Rows = [];
        public Task<HistoryCustomer?> FindVisible(Guid userId, string code, CancellationToken ct) => Task.FromResult(Customer);
        public Task<(CustomerHistoryRow[] Items, int Total)> List(Guid customer, CustomerHistoryFilter filter, CancellationToken ct)
        { Filter = filter; return Task.FromResult((Rows, Rows.Length)); }
        public Task<(Guid Id, string Name)[]> Actors(Guid customer, string[] actions, CancellationToken ct) =>
            Task.FromResult(new[] { (Guid.NewGuid(), "Trưởng phòng") });
        public Task<CustomerHistoryRow?> Find(Guid customer, Guid id, string[] actions, CancellationToken ct) =>
            Task.FromResult(Rows.SingleOrDefault(r => r.Id == id));
    }

    private static CustomerHistoryRow Row(string action, string? before, string? after, string? note = null,
        string? statusBefore = "Active", string? statusAfter = "Active") =>
        new(Guid.NewGuid(), action, Guid.NewGuid(), "Người sửa", new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc),
            statusBefore, statusAfter, before, after, note);

    [Fact]
    public void Dates_are_vietnam_days_and_the_end_day_is_included()
    {
        var filter = CustomerHistoryService.Filter(new() { From = "2026-12-01", To = "2026-12-03" });
        Assert.Equal(new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc), filter.From);
        Assert.Equal(new DateTime(2026, 12, 3, 17, 0, 0, DateTimeKind.Utc), filter.To);
        Assert.Equal(1, filter.Page);
        Assert.Equal(CustomerHistoryService.DefaultSize, filter.Size);
    }

    [Fact]
    public void Start_after_end_is_rejected()
    {
        var error = Assert.Throws<BusinessException>(() => CustomerHistoryService.Filter(new() { From = "2026-12-05", To = "2026-12-01" }));
        Assert.Equal("INVALID_DATE_RANGE", error.Code);
    }

    [Theory]
    [InlineData("01/12/2026", null, null, null)]
    [InlineData(null, "deleted", null, null)]
    [InlineData(null, null, 0, null)]
    [InlineData(null, null, null, 101)]
    public void Invalid_query_is_rejected(string? from, string? action, int? page, int? size)
    {
        var error = Assert.Throws<BusinessException>(() => CustomerHistoryService.Filter(new() { From = from, Action = action, Page = page, Size = size }));
        Assert.Equal("INVALID_QUERY", error.Code);
    }

    [Fact]
    public void Action_group_selects_its_audit_actions()
    {
        Assert.Equal(["CONTACT_ADDED", "CONTACT_EDITED", "CONTACT_REMOVED", "CONTACT_PRIMARY"],
            CustomerHistoryService.Filter(new() { Action = "contacts" }).Actions);
        Assert.Contains("CUSTOMER_SUSPENDED", CustomerHistoryService.Filter(new()).Actions);
    }

    [Fact]
    public void Update_shows_changed_fields_with_saved_values()
    {
        var entry = CustomerHistoryService.Entry(Row("CUSTOMER_UPDATED",
            """{"name":"Tên cũ","address":"A","version":1}""", """{"name":"Tên mới","address":"A","version":2}""", "Sửa tên"));
        Assert.Equal("Cập nhật thông tin", entry.Label);
        Assert.Equal("Sửa tên", entry.Reason);
        var change = Assert.Single(entry.Changes!);
        Assert.Equal("name", change.Field);
        Assert.Equal("Tên cũ", change.Before.ToString());
        Assert.Equal("Tên mới", change.After.ToString());
    }

    [Fact]
    public void Suspension_shows_status_change_and_reason()
    {
        var entry = CustomerHistoryService.Entry(Row("CUSTOMER_SUSPENDED", null, """{"version":3}""", "Nợ quá hạn", "Active", "Suspended"));
        Assert.Equal("Tạm ngưng hợp tác", entry.Label);
        Assert.Equal("Nợ quá hạn", entry.Reason);
        Assert.Equal("suspended", entry.StatusAfter);
        var change = Assert.Single(entry.Changes!);
        Assert.Equal(("status", "active", "suspended"), (change.Field, change.Before.ToString(), change.After.ToString()));
    }

    [Fact]
    public async Task Customer_outside_scope_is_not_found()
    {
        var service = new CustomerHistoryService(new Repository { Customer = null });
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.List(Guid.NewGuid(), "KH-000001", new(), default));
        Assert.Equal(404, error.Status);
    }

    [Fact]
    public async Task Detail_returns_stored_before_and_after()
    {
        var row = Row("CUSTOMER_TAX_CHANGED", """{"taxCode":"0100000001","version":1}""",
            """{"taxCode":"0100000002","basis":"Giấy phép","version":2}""");
        var service = new CustomerHistoryService(new Repository { Rows = [row] });
        var detail = await service.Get(Guid.NewGuid(), "KH-000001", row.Id, default);
        Assert.Equal("0100000001", detail.Before!.Value.GetProperty("taxCode").GetString());
        Assert.Equal("0100000002", detail.After!.Value.GetProperty("taxCode").GetString());
        Assert.Contains(detail.Entry.Changes!, c => c.Field == "taxCode");
    }

    [Fact]
    public async Task List_returns_page_customer_and_actor_options()
    {
        var repository = new Repository { Rows = [Row("CUSTOMER_CREATED", null, """{"version":1}""")] };
        var page = await new CustomerHistoryService(repository).List(Guid.NewGuid(), "KH-000001", new() { Size = 10 }, default);
        Assert.Equal(("KH-000001", "suspended", 1, 10), (page.CustomerCode, page.CustomerStatus, page.Total, page.Size));
        Assert.Single(page.Actors);
        Assert.Equal("Tạo hồ sơ khách hàng", Assert.Single(page.Items).Label);
    }
}
