using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PriceLookupAccountingTests
{
    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    public async Task Accounting_lookup_reads_applied_prices_and_hides_drafts(string role)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        await using var db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();

        var customer = new Customer { CustomerId = Guid.NewGuid(), CustomerCode = "KH-1", CustomerName = "Test customer" };
        db.Add(customer);
        var appliedScope = AddScope(db, customer.CustomerId, "HD-1", "LIFT");
        var draftScope = AddScope(db, customer.CustomerId, "HD-2", "WAREHOUSE");
        var applied = AddPrice(db, "BG-1", appliedScope, PriceListStatus.Superseded);
        AddPrice(db, "BG-2", appliedScope, PriceListStatus.Draft, applied);
        AddPrice(db, "BG-3", draftScope, PriceListStatus.Draft);
        await db.SaveChangesAsync();

        var lookup = new PriceLookupService(new PriceLookupRepository(db, TimeProvider.System));
        var actor = new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "Accounting tester");
        var filter = new PriceLookupFilter(customer.CustomerCode, null, null, null, null, null, new DateOnly(2026, 6, 1), null);

        var options = await lookup.Options(actor, default);
        Assert.Equal(appliedScope.ServiceId, Assert.Single(options.Services).Id);
        Assert.Equal("BG-1", Assert.Single((await lookup.List(actor, filter, default)).Items).Code);

        var coverage = Assert.Single(await lookup.Coverage(actor, filter, default));
        Assert.Equal("Applied", coverage.Status);
        Assert.Equal("BG-1", Assert.Single(coverage.Prices).Code);

        var history = await lookup.History(actor, "BG-1", default);
        Assert.Equal("BG-1", Assert.Single(history.Versions).Code);
        var denied = await Assert.ThrowsAsync<BusinessException>(() => lookup.History(actor, "BG-2", default));
        Assert.Equal(404, denied.Status);
    }

    private static ContractItem AddScope(QtkdDbContext db, Guid customerId, string code, string serviceCode)
    {
        var contract = new Contract
        {
            ContractId = Guid.NewGuid(), ContractCode = code, Title = code, ContractType = "Logistics",
            SourceMode = "blank", DocumentType = ContractDocumentType.Contract, CustomerId = customerId,
            CustomerSnapshot = "{}", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31),
            PaymentTerms = "30 days", Content = "Terms", Status = ContractStatus.Active
        };
        var service = new Service { ServiceId = Guid.NewGuid(), ServiceCode = serviceCode, ServiceName = serviceCode, Unit = "cont" };
        var item = new ContractItem { ItemId = Guid.NewGuid(), ContractId = contract.ContractId, ServiceId = service.ServiceId };
        db.AddRange(contract, service, item);
        return item;
    }

    private static Guid AddPrice(QtkdDbContext db, string code, ContractItem item, PriceListStatus status, Guid? parent = null)
    {
        var periodStart = new DateOnly(2026, 1, 1);
        var periodEnd = new DateOnly(2026, 6, 30);
        var list = new PriceList
        {
            PriceListId = Guid.NewGuid(), PriceListCode = code, ContractId = item.ContractId, Status = status,
            EffectiveFrom = periodStart, EffectiveTo = periodEnd, ParentPriceListId = parent,
            VersionNo = parent.HasValue ? 2 : 1,
            AppliedFrom = status == PriceListStatus.Superseded ? periodStart : null,
            AppliedTo = status == PriceListStatus.Superseded ? periodEnd : null
        };
        db.AddRange(list, new PriceListLine
        {
            LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractItemId = item.ItemId,
            ContractId = item.ContractId, ServiceId = item.ServiceId, UnitPrice = 100, Unit = "cont", TaxRate = 8
        });
        return list.PriceListId;
    }
}
