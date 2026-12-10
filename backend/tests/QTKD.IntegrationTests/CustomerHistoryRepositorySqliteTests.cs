using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class CustomerHistoryRepositorySqliteTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid sales = Guid.NewGuid(), operations = Guid.NewGuid(), admin = Guid.NewGuid(), legal = Guid.NewGuid();
    private readonly Guid manager = Guid.NewGuid(), staff = Guid.NewGuid(), peer = Guid.NewGuid(), outsider = Guid.NewGuid(),
        sysadmin = Guid.NewGuid(), lawyer = Guid.NewGuid();
    private readonly Guid customer;
    private static readonly string[] All = ["CUSTOMER_CREATED", "CUSTOMER_UPDATED", "CUSTOMER_SUSPENDED"];

    public CustomerHistoryRepositorySqliteTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var (id, code) in new[] { (sales, "KD"), (operations, "KT"), (admin, "QTHT"), (legal, "PC") })
            db.Add(new Department { DepartmentId = id, Code = code, DepartmentName = code });
        foreach (var (id, dept, role) in new[] { (manager, sales, UserRole.SalesManager), (staff, sales, UserRole.SalesStaff),
                     (peer, sales, UserRole.SalesStaff), (outsider, operations, UserRole.SalesManager),
                     (sysadmin, admin, UserRole.SystemAdmin), (lawyer, legal, UserRole.LegalStaff) })
            db.Add(new UserAccount { UserId = id, DepartmentId = dept, Username = id.ToString(), CompanyEmail = id + "@example.invalid",
                FullName = "Người " + role, Role = role, Status = UserStatus.Active });
        customer = Guid.NewGuid();
        db.Add(new Customer { CustomerId = customer, CustomerCode = "KH-000001", CustomerName = "Khách", TaxCode = "0100000001",
            Address = "Địa chỉ", LegalRepresentative = "Đại diện", AccountManagerId = staff, Status = ActiveStatus.Suspended, Version = 3 });
        Log("CUSTOMER_CREATED", staff, new DateTime(2026, 11, 1, 2, 0, 0, DateTimeKind.Utc));
        Log("CUSTOMER_UPDATED", manager, new DateTime(2026, 11, 10, 2, 0, 0, DateTimeKind.Utc));
        Log("CUSTOMER_SUSPENDED", manager, new DateTime(2026, 11, 20, 2, 0, 0, DateTimeKind.Utc));
        Log("COORDINATION_REQUESTED", manager, new DateTime(2026, 11, 21, 2, 0, 0, DateTimeKind.Utc));
        db.SaveChanges(); db.ChangeTracker.Clear();
    }

    private void Log(string action, Guid actor, DateTime at) => db.Add(new AuditLog { LogId = Guid.NewGuid(), EntityType = "Customer",
        EntityId = customer, Action = action, ActorId = actor, ActedAt = at, ValueAfter = """{"version":1}""" });

    public void Dispose() { db.Dispose(); connection.Dispose(); }
    private CustomerHistoryRepository Repository() => new(db);

    [Theory]
    [InlineData("manager", true)]
    [InlineData("staff", true)]
    [InlineData("peer", false)]
    [InlineData("outsider", false)]
    [InlineData("sysadmin", true)]
    [InlineData("lawyer", false)]
    public async Task Visibility_follows_sales_scope_and_admin_sees_all(string who, bool visible)
    {
        var user = who switch { "manager" => manager, "staff" => staff, "peer" => peer, "outsider" => outsider, "sysadmin" => sysadmin, _ => lawyer };
        Assert.Equal(visible, await Repository().FindVisible(user, "KH-000001", default) is not null);
    }

    [Fact]
    public async Task List_is_newest_first_and_ignores_other_actions()
    {
        var (items, total) = await Repository().List(customer, new(null, null, null, All, 1, 20), default);
        Assert.Equal(3, total);
        Assert.Equal(["CUSTOMER_SUSPENDED", "CUSTOMER_UPDATED", "CUSTOMER_CREATED"], items.Select(i => i.Action));
        Assert.Equal("Người SalesManager", items[0].ActorName);
    }

    [Fact]
    public async Task List_filters_by_time_actor_and_action_and_pages()
    {
        var repository = Repository();
        var window = await repository.List(customer, new(new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 20, 2, 0, 0, DateTimeKind.Utc), null, All, 1, 20), default);
        Assert.Equal("CUSTOMER_UPDATED", Assert.Single(window.Items).Action);
        var byActor = await repository.List(customer, new(null, null, staff, All, 1, 20), default);
        Assert.Equal("CUSTOMER_CREATED", Assert.Single(byActor.Items).Action);
        var page2 = await repository.List(customer, new(null, null, null, All, 2, 2), default);
        Assert.Equal((3, "CUSTOMER_CREATED"), (page2.Total, Assert.Single(page2.Items).Action));
    }

    [Fact]
    public async Task Actors_and_find_are_limited_to_history_actions()
    {
        var repository = Repository();
        Assert.Equal(2, (await repository.Actors(customer, All, default)).Length);
        var coordination = await db.Set<AuditLog>().SingleAsync(a => a.Action == "COORDINATION_REQUESTED");
        Assert.Null(await repository.Find(customer, coordination.LogId, All, default));
    }
}
