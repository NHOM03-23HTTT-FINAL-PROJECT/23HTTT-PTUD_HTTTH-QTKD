using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class AreaContractRepositoryTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 11, 15);
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), department = Guid.NewGuid(), customer = Guid.NewGuid(),
        areaA = Guid.NewGuid(), colleague = Guid.NewGuid(), areaB = Guid.NewGuid(), service = Guid.NewGuid();

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 15, 5, 0, 0, TimeSpan.Zero);
    }

    public AreaContractRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount
        {
            UserId = owner, Username = "owner", CompanyEmail = "owner@example.invalid", FullName = "Owner",
            DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only"
        });
        db.Add(new UserAccount
        {
            UserId = colleague, Username = "colleague", CompanyEmail = "colleague@example.invalid", FullName = "Colleague",
            DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only"
        });
        db.Add(new Customer
        {
            CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "0123456789",
            Address = "Address", LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner
        });
        foreach (var (id, code) in new[] { (areaA, "KV-A"), (areaB, "KV-B") })
            db.Add(new Area { AreaId = id, AreaCode = code, AreaName = code, AreaType = "BAI_CY", Level = 1, HierarchyPath = "/" + code });
        db.Add(new Service { ServiceId = service, ServiceCode = "DV-1", ServiceName = "Storage", Unit = "day" });
    }

    private Task<IReadOnlyList<AreaLinkedContract>> Linked(Guid area, Actor? actor = null) =>
        new ContractRepository(db, clock: new Clock()).LinkedAsync(actor ?? new Actor(owner, "SalesStaff", department, "owner"), [area], default);

    private Guid Add(string code, ContractStatus status = ContractStatus.Active, Guid? area = null, Guid? parent = null,
        Guid? by = null, AppendixDetails? details = null, int endsIn = 10)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(new Contract
        {
            ContractId = id, ContractCode = code, Title = "Title " + code, ContractType = "Logistics", SourceMode = "blank",
            DocumentType = parent is null ? ContractDocumentType.Contract : ContractDocumentType.Appendix, ParentContractId = parent,
            CustomerId = customer, CustomerSnapshot = "{}", OwnerId = by ?? owner, OwningDepartmentId = department,
            StartDate = Today.AddDays(-100), EndDate = Today.AddDays(endsIn), PaymentTerms = "30 days", Content = "Terms",
            Status = status, CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch
        });
        if (area is not null) db.Add(new ContractItem { ItemId = Guid.NewGuid(), ContractId = id, ServiceId = service, AreaId = area });
        if (details is not null)
        {
            details.ContractId = id;
            db.Add(details);
        }
        db.SaveChanges();
        return id;
    }

    [Fact]
    public async Task Returns_contract_data_with_scope_and_without_rejected_cancelled_or_appendix_rows()
    {
        var mine = Add("HD-1", area: areaA);
        Add("HD-OTHER", area: areaA, by: colleague);
        Add("HD-REJECTED", ContractStatus.Rejected, areaA);
        Add("HD-CANCELLED", ContractStatus.Cancelled, areaA);
        Add("PL-1", ContractStatus.Draft, areaA, parent: mine);
        Add("HD-ELSEWHERE", area: areaB);

        var rows = (await Linked(areaA)).OrderBy(r => r.Code).ToList();

        Assert.Equal([("HD-1", true), ("HD-OTHER", false)], rows.Select(r => (r.Code, r.InScope)));
        var row = rows[0];
        Assert.Equal(("Active", "Customer", "KH-1", "0123456789", "Owner", "Logistics", "none"),
            (row.Status, row.CustomerName, row.CustomerCode, row.TaxCode, row.OwnerName, row.ContractType, row.RenewalStatus));
        Assert.Equal([("Storage", "KV-A")], row.Services.Select(s => (s.ServiceName, s.AreaCode)));
    }

    [Theory]
    [InlineData("BoardMember")]
    [InlineData("BoardChair")]
    [InlineData("LegalManager")]
    public async Task The_board_and_the_legal_manager_read_every_document_without_an_assignment(string role)
    {
        var contract = Add("HD-1", area: areaA, by: colleague);
        Add("PL-1", ContractStatus.Draft, parent: contract, by: colleague, details: new AppendixDetails { EffectiveFrom = Today });
        var board = new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "board");

        var row = Assert.Single(await Linked(areaA, board));

        Assert.True(row.InScope);
        var repository = new ContractRepository(db, clock: new Clock());
        Assert.NotNull(await repository.FindAsync(board, "HD-1", default));
        Assert.Equal(2, (await repository.ListAsync(board, new QTKD.Application.Features.Contracts.ContractQuery { DocumentType = "all" }, default)).Total);
        Assert.False((await Linked(areaA, new Actor(Guid.NewGuid(), "LegalStaff", department, "legal")))[0].InScope);
    }

    [Theory]
    [InlineData("BoardMember", true)]
    [InlineData("BoardChair", true)]
    [InlineData("LegalManager", true)]
    [InlineData("LegalStaff", false)]
    [InlineData("SalesStaff", false)]
    [InlineData("Accountant", false)]
    public async Task Contract_readers_open_only_customers_of_contracts_they_may_see(string role, bool expected)
    {
        Add("HD-1", area: areaA, by: colleague);
        var code = db.Set<Customer>().Single().CustomerCode!;

        var found = await new QTKD.Infrastructure.Repositories.CustomerRepository(db, null!)
            .FindForContractReader(new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "viewer"), code, default);

        Assert.Equal(expected, found is not null);
    }

    [Fact]
    public async Task Active_contracts_follow_the_signed_appendices_that_apply_today()
    {
        var moved = Add("HD-1", area: areaA);
        Add("PL-1", parent: moved, details: new AppendixDetails
        {
            EffectiveFrom = Today.AddDays(-1),
            ServiceChanges = """[{"serviceCode":"DV-1","areaCode":"KV-A","operation":"remove"},{"serviceCode":"DV-1","areaCode":"KV-B","operation":"add"}]"""
        });

        Assert.Empty(await Linked(areaA));
        Assert.Equal([("Storage", "KV-B")], Assert.Single(await Linked(areaB)).Services.Select(s => (s.ServiceName, s.AreaCode)));
    }

    [Fact]
    public async Task Reports_the_current_end_date_and_renewal_status()
    {
        var drafting = Add("DRAFTING", area: areaA);
        Add("PL-1", ContractStatus.Draft, parent: drafting, details: new AppendixDetails
        { EffectiveFrom = Today, OriginalEndDate = Today.AddDays(10), NewContractEndDate = Today.AddDays(400) });
        var renewed = Add("RENEWED", area: areaA);
        Add("PL-2", parent: renewed, details: new AppendixDetails
        { EffectiveFrom = Today.AddDays(-1), OriginalEndDate = Today.AddDays(10), NewContractEndDate = Today.AddDays(400) });

        var rows = (await Linked(areaA)).OrderBy(r => r.Code).ToList();

        Assert.Equal([("DRAFTING", Today.AddDays(10), "appendix-in-progress"), ("RENEWED", Today.AddDays(400), "renewed")],
            rows.Select(r => (r.Code, r.EndDate, r.RenewalStatus)));
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
