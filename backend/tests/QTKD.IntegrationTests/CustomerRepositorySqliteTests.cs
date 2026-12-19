using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QTKD.Application.Features.Identity;
using QTKD.Domain.Identity;
using QTKD.Domain.Customers;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Repositories;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

// These tests exercise actual EF LINQ, not the PG enum/row-lock behavior, which is
// verified separately by CustomerReactivationPostgresTests and the business script.
public sealed class CustomerRepositorySqliteTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid department = Guid.NewGuid(), own = Guid.NewGuid(), peer = Guid.NewGuid(), outside = Guid.NewGuid();
    private sealed class Monitor : IOptionsMonitor<TokenOptions>
    {
        public TokenOptions CurrentValue { get; } = new();
        public TokenOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<TokenOptions, string?> listener) => null;
    }
    public CustomerRepositorySqliteTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var (id, dept) in new[] { (own, department), (peer, department), (outside, Guid.NewGuid()) })
            db.Add(new UserAccount { UserId = id, DepartmentId = dept, Username = id.ToString(), CompanyEmail = id + "@example.invalid",
                FullName = "Người thử", Role = UserRole.SalesStaff, Status = UserStatus.Active });
        db.SaveChanges(); db.ChangeTracker.Clear();
    }
    private Customer Add(int number, Guid owner, string name, ActiveStatus status = ActiveStatus.Active)
    {
        var c = new Customer { CustomerId = Guid.NewGuid(), CustomerCode = "KH-" + number.ToString("D6"), CustomerName = name,
            TaxCode = number.ToString("D10"), Address = "Địa chỉ", LegalRepresentative = "Người thử", AccountManagerId = owner, Status = status, Version = 1 };
        db.Add(c); db.SaveChanges(); db.ChangeTracker.Clear(); return c;
    }
    private CustomerActor Manager => new(own, department, UserRole.SalesManager, "Trưởng phòng");
    private CustomerActor Staff => new(own, department, UserRole.SalesStaff, "Nhân viên");
    private CustomerRepository Repository() => new(db, new Monitor());
    public void Dispose() { db.Dispose(); connection.Dispose(); }

    [Fact]
    public async Task Audit_persists_shared_before_after_status_ip_and_customer_code()
    {
        var customer = Add(3, own, "Khách audit");
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("127.0.0.77");
        var repository = new CustomerRepository(db, new Monitor(), new Microsoft.AspNetCore.Http.HttpContextAccessor { HttpContext = context });
        await repository.Audit(new(own, customer.CustomerId, "Customer", "CUSTOMER_UPDATED", "Active", "Active",
            """{"name":"Tên cũ","version":1}""", """{"name":"Tên mới","version":2}""", "Đổi tên"), default);
        var stored = await db.Set<AuditLog>().SingleAsync();
        Assert.Equal(("Active", "Active", "127.0.0.77"), (stored.StatusBefore, stored.StatusAfter, stored.IpAddress));
        var reader = new AuditLogRepository(db);
        var audit = await reader.FindAsync(stored.LogId, default);
        Assert.Equal(customer.CustomerCode, audit!.EntityCode);
        var changes = QTKD.Application.Features.Audit.AuditLogService.Changes(audit.StatusBefore, audit.StatusAfter,
            System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(audit.ValueBefore!),
            System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(audit.ValueAfter!));
        Assert.Contains(changes, c => c.Field == "name" && c.Before!.Value.GetString() == "Tên cũ" && c.After!.Value.GetString() == "Tên mới");
    }

    [Fact]
    public async Task Manager_sees_the_department_but_hides_other_departments_and_preserves_unknown_legacy_metadata()
    {
        var visible = Add(1, peer, "Đồng nghiệp"); var hidden = Add(2, outside, "Ngoài phòng");
        var record = await Repository().Find(Manager, visible.CustomerCode, false, default);
        Assert.NotNull(record); Assert.Null(record.CreatedAt); Assert.Null(record.CreatedBy); Assert.Empty(record.Services);
        Assert.Null(await Repository().Find(Manager, hidden.CustomerCode, false, default));
        Assert.Null(await Repository().Find(Manager, hidden.CustomerId, default));
    }

    [Fact]
    public async Task Staff_sees_only_customers_they_manage()
    {
        var mine = Add(4, own, "Khách của tôi"); var peers = Add(5, peer, "Khách đồng nghiệp");
        Assert.NotNull(await Repository().Find(Staff, mine.CustomerCode, false, default));
        Assert.Null(await Repository().Find(Staff, peers.CustomerCode, false, default));
        Assert.Null(await Repository().Find(Staff, peers.CustomerId, default));
        Assert.Equal([mine.CustomerCode], (await Repository().Search(Staff, "", "all", "code-asc", 1, 8, default)).Items.Select(c => c.Code));
        Assert.Equal(2, (await Repository().Search(Manager, "", "all", "code-asc", 1, 8, default)).Total);
    }
    [Fact]
    public async Task Duplicate_tax_codes_are_found_outside_the_viewer_scope_and_only_for_roles_that_set_tax_codes()
    {
        db.Add(new Department { DepartmentId = department, Code = "KD", DepartmentName = "Kinh doanh" });
        Add(7, outside, "Khách của phòng khác", ActiveStatus.Suspended);
        var service = new QTKD.Application.Features.Customers.CustomerService(Repository(), null!);

        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<QTKD.Domain.Contracts.BusinessException>(() => service.TaxCodeTaken(own, "0000000007", default))).Code);
        db.Add(new RolePermission { Role = UserRole.SalesStaff, PermissionCode = "customers.create" });
        await db.SaveChangesAsync();

        Assert.True(await service.TaxCodeTaken(own, " 0000000007 ", default));
        Assert.False(await service.TaxCodeTaken(own, "0000000007-001", default));
        Assert.Equal("INVALID_TAX_CODE", (await Assert.ThrowsAsync<QTKD.Domain.Contracts.BusinessException>(() => service.TaxCodeTaken(own, "123", default))).Code);
    }

    [Fact]
    public async Task Profile_fields_are_read_from_customer_and_edit_keeps_creation_metadata_and_legacy_services()
    {
        var customer = Add(21, own, "Khách có thông tin tạo");
        var created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var stored = await db.Set<Customer>().SingleAsync(c => c.CustomerId == customer.CustomerId);
        stored.CreatedAt = created; stored.CreatedBy = own; stored.ServiceGroups = ["LOGISTICS"];
        stored.InterestedServices = "Dịch vụ cũ chưa chuẩn hóa";
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var repository = Repository();
        await repository.Update(customer.CustomerId, new("Tên cập nhật", customer.TaxCode, "Địa chỉ", "Người thử",
            "", "", "0900000000", "", "", ["WAREHOUSE"]), default);
        var result = await repository.Find(Manager, customer.CustomerCode, false, default);
        Assert.Equal(created, result!.CreatedAt); Assert.Equal("Người thử", result.CreatedBy);
        Assert.Equal(["WAREHOUSE"], result.Services); Assert.Equal("Dịch vụ cũ chưa chuẩn hóa", result.LegacyInterestedServices);
        stored = await db.Set<Customer>().SingleAsync(c => c.CustomerId == customer.CustomerId);
        Assert.Equal(own, stored.CreatedBy); Assert.Equal(stored.CustomerUpdatedAt, stored.ProfileUpdatedAt);
    }
    [Fact]
    public async Task Customer_receipts_share_idempotency_table_without_colliding_with_other_operations()
    {
        var customer = Add(22, own, "Khách chống gửi lặp");
        db.Add(new IdempotencyRequest { ActorId = own, Operation = "create", Key = "same-key",
            Fingerprint = "contract-hash", Response = "{\"source\":\"contract\"}", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var repository = Repository();
        Assert.Null(await repository.Receipt(own, "create", "same-key", default));
        await repository.SaveReceipt(own, "create", "same-key", "customer-hash", customer.CustomerId,
            "{\"customer\":{\"code\":\"KH-000022\"},\"replayed\":false}", default);
        var receipt = await repository.Receipt(own, "create", "same-key", default);
        Assert.Equal(customer.CustomerId, receipt!.CustomerId); Assert.Equal("customer-hash", receipt.Hash);
        Assert.Contains("KH-000022", receipt.Response);
        Assert.Null(await repository.Receipt(peer, "create", "same-key", default));
        Assert.Null(await repository.Receipt(own, "update", "same-key", default));
        Assert.Equal(2, await db.Set<IdempotencyRequest>().CountAsync());
        Assert.Equal("{\"source\":\"contract\"}", (await db.Set<IdempotencyRequest>().SingleAsync(r => r.Operation == "create")).Response);
        Assert.Equal("customer:create", (await db.Set<IdempotencyRequest>().SingleAsync(r => r.Fingerprint == "customer-hash")).Operation);
    }
    [Fact]
    public async Task Folded_search_accepts_unaccented_vietnamese_and_keeps_injection_text_literal()
    {
        // SQLite LOWER is ASCII-only; PG's Unicode case folding is exercised
        // separately with "Ánh Dương" in customer-flow-postgres.mjs.
        Add(1, own, "Công ty ánh dương"); Add(2, outside, "Công ty ánh dương ngoài phòng");
        var result = await Repository().Search(Manager, "anh duong", "all", "name-asc", 1, 8, default);
        Assert.Equal(1, result.Total); Assert.Equal("KH-000001", Assert.Single(result.Items).Code);
        Assert.Empty((await Repository().Search(Manager, "' OR 1=1 --", "all", "code-asc", 1, 8, default)).Items);
    }
    [Fact]
    public async Task Filtering_and_paging_are_stable_and_do_not_drop_or_repeat_customer_rows()
    {
        for (var i = 1; i <= 10; i++) Add(i, own, "Khách " + i);
        Add(11, peer, "Tạm ngưng", ActiveStatus.Suspended); Add(12, outside, "Ngoài phòng");
        var first = await Repository().Search(Manager, "", "active", "code-asc", 1, 8, default);
        var second = await Repository().Search(Manager, "", "active", "code-asc", 2, 8, default);
        Assert.Equal((10, 10, 8, 2), (first.Total, second.Total, first.Items.Length, second.Items.Length));
        Assert.Equal(Enumerable.Range(1, 10).Select(i => "KH-" + i.ToString("D6")), first.Items.Concat(second.Items).Select(i => i.Code));
        Assert.Equal("KH-000011", Assert.Single((await Repository().Search(Manager, "", "suspended", "code-asc", 1, 8, default)).Items).Code);
    }
}
