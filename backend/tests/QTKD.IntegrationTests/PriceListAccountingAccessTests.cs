using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using RolePermission = QTKD.Domain.Identity.RolePermission;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PriceListAccountingAccessTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), department = Guid.NewGuid(), customer = Guid.NewGuid(), contract = Guid.NewGuid();

    public PriceListAccountingAccessTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount { UserId = owner, Username = "owner", CompanyEmail = "owner@example.invalid", FullName = "Owner",
            DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only" });
        db.Add(new Customer { CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "0123456789",
            Address = "Address", LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner });
        db.Add(new Contract { ContractId = contract, ContractCode = "HD-1", Title = "Title", ContractType = "Logistics", SourceMode = "blank",
            DocumentType = ContractDocumentType.Contract, CustomerId = customer, CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = department,
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2027, 1, 1), PaymentTerms = "30 days", Content = "Terms",
            Status = ContractStatus.Active, CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch });
    }

    private void AddList(string code, PriceListStatus status, bool officialToAccounting)
    {
        var id = Guid.NewGuid();
        db.Add(new PriceList { PriceListId = id, PriceListCode = code, ContractId = contract, Status = status, CreatedBy = owner, OwnerId = owner,
            EffectiveFrom = new DateOnly(2026, 12, 20), EffectiveTo = new DateOnly(2027, 1, 1), CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch });
        if (officialToAccounting)
            db.Add(new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.PriceList, PriceListId = id, Purpose = "PriceListOfficial",
                Party = "accounting", State = "Sent", Recipient = "KTOAN", Channel = "Internal", Subject = "s", Body = "b", CreatedAt = DateTime.UnixEpoch });
        db.SaveChanges();
    }

    private PriceListRepository Repository() => new(db, TimeProvider.System);
    private static Actor Accounting(string role = "AccountingManager") => new(Guid.NewGuid(), role, Guid.NewGuid(), "Kế toán");

    [Fact]
    public async Task Accounting_opens_the_version_sent_to_it_before_it_takes_effect()
    {
        AddList("BG-APPROVED-SENT", PriceListStatus.Approved, true);
        AddList("BG-APPROVED-UNSENT", PriceListStatus.Approved, false);
        db.Add(new RolePermission { Role = UserRole.AccountingManager, PermissionCode = "prices.view" });
        db.SaveChanges();

        Assert.NotNull(await Repository().NotifiedAsync(Accounting(), "BG-APPROVED-SENT", default));
        Assert.Null(await Repository().NotifiedAsync(Accounting(), "BG-APPROVED-UNSENT", default));
    }

    [Fact]
    public async Task Accounting_without_prices_view_reads_nothing()
    {
        AddList("BG-1", PriceListStatus.Effective, true);
        db.Add(new RolePermission { Role = UserRole.AccountingManager, PermissionCode = "areas.view" });
        db.SaveChanges();

        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<BusinessException>(() => Repository().ViewableAsync(Accounting(), default))).Code);
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<BusinessException>(() => Repository().NotifiedAsync(Accounting(), "BG-1", default))).Code);
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<BusinessException>(() => Repository().ViewableAsync(Accounting("Accountant"), default))).Code);
    }

    [Fact]
    public async Task Accounting_with_prices_view_reads_effective_lists_only()
    {
        AddList("BG-EFFECTIVE", PriceListStatus.Effective, true);
        AddList("BG-APPROVED", PriceListStatus.Approved, true);
        db.Add(new RolePermission { Role = UserRole.AccountingManager, PermissionCode = "prices.view" });
        db.SaveChanges();

        Assert.Equal(["BG-EFFECTIVE"], (await Repository().ViewableAsync(Accounting(), default)).Select(l => l.Code));
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
