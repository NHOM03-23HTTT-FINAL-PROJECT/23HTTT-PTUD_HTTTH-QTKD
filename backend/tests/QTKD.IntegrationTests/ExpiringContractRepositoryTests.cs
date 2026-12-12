using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ExpiringContractRepositoryTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 11, 15);
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), colleague = Guid.NewGuid(), department = Guid.NewGuid(), customer = Guid.NewGuid();

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 15, 5, 0, 0, TimeSpan.Zero);
    }

    public ExpiringContractRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var (id, name) in new[] { (owner, "owner"), (colleague, "colleague") })
            db.Add(new UserAccount
            {
                UserId = id, Username = name, CompanyEmail = name + "@example.invalid", FullName = name,
                DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only"
            });
        db.Add(new Customer
        {
            CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "0123456789",
            Address = "Address", LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner
        });
    }

    private ContractRepository Contracts => new(db, clock: new Clock());
    private Actor Staff => new(owner, "SalesStaff", department, "owner");
    private Actor Manager => new(Guid.NewGuid(), "SalesManager", department, "manager", department);

    private Guid Add(string code, int endsIn, Guid? by = null, ContractStatus status = ContractStatus.Active,
        Guid? parent = null, DateOnly? newEnd = null, Guid? departmentId = null)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(new Contract
        {
            ContractId = id, ContractCode = code, Title = code, ContractType = "Logistics", SourceMode = "blank",
            DocumentType = parent is null ? ContractDocumentType.Contract : ContractDocumentType.Appendix, ParentContractId = parent,
            CustomerId = customer, CustomerSnapshot = "{}", OwnerId = by ?? owner, OwningDepartmentId = departmentId ?? department,
            StartDate = Today.AddDays(-100), EndDate = Today.AddDays(endsIn), PaymentTerms = "30 days", Content = "Terms",
            Status = status, CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch
        });
        if (newEnd is not null) db.Add(new AppendixDetails { ContractId = id, NewContractEndDate = newEnd });
        db.SaveChanges();
        return id;
    }

    private Task<Application.Common.Interfaces.ContractPage> Expiring(Actor actor) =>
        Contracts.ListAsync(actor, new ContractQuery { Status = "expiring" }, default);

    [Fact]
    public async Task Selected_statuses_are_combined_and_sorting_precedes_paging_inside_the_viewer_scope()
    {
        Add("HD-003", 5, status: ContractStatus.Draft);
        Add("HD-001", 10, status: ContractStatus.Active);
        Add("HD-002", 15, status: ContractStatus.Signed);
        Add("HD-004", 20, by: colleague, status: ContractStatus.Active);

        var filter = new ContractQuery { Statuses = ["draft", "active"], Sort = "code", Descending = true, Size = 1 };
        var first = await Contracts.ListAsync(Staff, filter, default);
        filter.Page = 2;
        var second = await Contracts.ListAsync(Staff, filter, default);

        Assert.Equal(2, first.Total);
        Assert.Equal("HD-003", Assert.Single(first.Items).Code);
        Assert.Equal("HD-001", Assert.Single(second.Items).Code);
    }

    [Fact]
    public async Task Staff_sees_own_contracts_and_manager_sees_the_department()
    {
        Add("OWN", 10);
        Add("COLLEAGUE", 5, by: colleague);
        Add("OTHER", 5, by: Guid.NewGuid(), departmentId: Guid.NewGuid());

        Assert.Equal(["OWN"], (await Expiring(Staff)).Items.Select(c => c.Code));
        Assert.Equal(["COLLEAGUE", "OWN"], (await Expiring(Manager)).Items.Select(c => c.Code));
        Assert.Empty((await Expiring(new Actor(Guid.NewGuid(), "SalesManager", department, "unassigned"))).Items);
    }

    [Fact]
    public async Task Keeps_active_contracts_ending_within_thirty_days_nearest_first()
    {
        Add("DAY-30", 30);
        Add("DAY-31", 31);
        Add("TODAY", 0);
        Add("PAST", -1);
        Add("SIGNED", 5, status: ContractStatus.Signed);

        var page = await Expiring(Staff);

        Assert.Equal(2, page.Total);
        Assert.Equal([("TODAY", 0), ("DAY-30", 30)], page.Items.Select(c => (c.Code, c.DaysRemaining!.Value)));
    }

    [Fact]
    public async Task Reports_renewal_status_from_extension_appendices()
    {
        Add("NONE", 1);
        var drafting = Add("DRAFTING", 2);
        Add("PL-1", 2, status: ContractStatus.Draft, parent: drafting, newEnd: Today.AddDays(400));
        var cancelled = Add("CANCELLED", 3);
        Add("PL-2", 3, status: ContractStatus.Cancelled, parent: cancelled, newEnd: Today.AddDays(400));
        var renewed = Add("RENEWED", -5);
        Add("PL-3", -5, status: ContractStatus.Active, parent: renewed, newEnd: Today.AddDays(20));

        var page = await Expiring(Staff);

        Assert.Equal([("NONE", "none"), ("DRAFTING", "appendix-in-progress"), ("CANCELLED", "none"), ("RENEWED", "renewed")],
            page.Items.Select(c => (c.Code, c.RenewalStatus!)));
        var unrenewed = await Contracts.ListAsync(Staff, new ContractQuery { Status = "expiring", RenewalStatus = "none" }, default);
        Assert.Equal(["NONE", "CANCELLED"], unrenewed.Items.Select(c => c.Code));
        Assert.Equal(2, unrenewed.Total);
        Assert.Equal(["owner"], (await Contracts.FiltersAsync(Staff, default)).Owners.Select(o => o.Name));
    }

    [Fact]
    public async Task Volumes_use_the_latest_snapshot_of_locked_periods_only()
    {
        var contract = Add("HD-1", 10);
        void Period(string billing, VolumeStatus status, params (int Revision, decimal Quantity)[] versions)
        {
            var id = Guid.NewGuid();
            db.Add(new VolumePeriod { VolumePeriodId = id, ContractId = contract, BillingPeriod = billing, Status = status });
            foreach (var (revision, quantity) in versions)
                db.Add(new VolumePeriodVersion
                {
                    VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = id, Revision = revision, LockedAt = DateTime.UnixEpoch,
                    Snapshot = $$"""{"groups":[{"service":"Storage","unit":"day","quantity":{{quantity}}},{"service":"Storage","unit":"day","quantity":1},{"service":"Storage","unit":"ton","quantity":2}]}"""
                });
            db.SaveChanges();
        }
        Period("2026-09", VolumeStatus.Locked, (1, 5), (2, 7));
        Period("2026-10", VolumeStatus.Locked, (1, 3));
        Period("2026-11", VolumeStatus.Draft);
        var service = new ContractVolumeService(Contracts, new ContractVolumeRepository(db));

        var periods = (await service.Get(Staff, "HD-1", default)).Periods;

        Assert.Equal(["2026-10", "2026-09"], periods.Select(p => p.BillingPeriod));
        Assert.Equal([("Storage", "day", 8m), ("Storage", "ton", 2m)], periods[1].Lines.Select(l => (l.Service, l.Unit, l.Quantity)));
        await Assert.ThrowsAsync<BusinessException>(() => service.Get(new Actor(colleague, "SalesStaff", department, "c"), "HD-1", default));
        await Assert.ThrowsAsync<BusinessException>(() => service.Get(new Actor(owner, "LegalStaff", department, "legal"), "HD-1", default));
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
