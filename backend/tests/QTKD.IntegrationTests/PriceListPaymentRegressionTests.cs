using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Service = QTKD.Domain.Entities.Service;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PriceListPaymentRegressionTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), service = Guid.NewGuid(), customer = Guid.NewGuid();

    public PriceListPaymentRegressionTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new Service { ServiceId = service, ServiceCode = "LIFT", ServiceName = "Lift", Unit = "cont" });
        db.Add(new Customer { CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "1", Address = "Address",
            LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner });
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private Contract Contract(ContractStatus status)
    {
        var contract = new Contract { ContractId = Guid.NewGuid(), ContractCode = "HD-1", Title = "HD-1", ContractType = "Logistics", SourceMode = "blank",
            DocumentType = ContractDocumentType.Contract, CustomerId = customer, CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = Guid.NewGuid(),
            StartDate = new(2026, 1, 1), EndDate = new(2026, 9, 30), ContractValue = 1000, PaymentTerms = "30 days", Content = "Terms", Status = status,
            CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch };
        db.Add(contract);
        return contract;
    }

    private (PriceList List, PriceListLine Line) Price(Guid contract, PriceListStatus status, int versionNo = 1, int version = 1)
    {
        var item = new ContractItem { ItemId = Guid.NewGuid(), ContractId = contract, ServiceId = service, EstimatedQuantity = 10 };
        var list = new PriceList { PriceListId = Guid.NewGuid(), PriceListCode = "BG-1", ContractId = contract, VersionNo = versionNo, Version = version,
            EffectiveFrom = new(2026, 1, 1), EffectiveTo = new(2026, 9, 30), Status = status, CreatedBy = owner, OwnerId = owner };
        var line = new PriceListLine { LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractItemId = item.ItemId, ContractId = contract,
            ServiceId = service, UnitPrice = 200, Unit = "cont", TaxRate = 0 };
        db.AddRange(item, list, line);
        return (list, line);
    }

    private (VolumePeriod Period, VolumeLine Line) Volume(Guid contract)
    {
        var period = new VolumePeriod { VolumePeriodId = Guid.NewGuid(), ContractId = contract, BillingPeriod = "2026-09", Status = VolumeStatus.Locked,
            LockedBy = owner, LockedAt = DateTime.UnixEpoch, Revision = 1 };
        var line = new VolumeLine { VolumeLineId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, ServiceId = service, Quantity = 10, Unit = "cont",
            PublicCode = "SL-1" };
        db.AddRange(period, line, new VolumePeriodVersion { VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, Revision = 1,
            Snapshot = "{}", LockedBy = owner, LockedAt = DateTime.UnixEpoch });
        return (period, line);
    }

    private async Task Save() { await db.SaveChangesAsync(); db.ChangeTracker.Clear(); }

    [Theory]
    [InlineData(ContractStatus.Draft, 2000)]
    [InlineData(ContractStatus.RevisionRequested, 2000)]
    [InlineData(ContractStatus.Active, 1000)]
    public async Task Agreed_price_list_reprices_only_an_editable_contract(ContractStatus status, int expected)
    {
        var contract = Contract(status).ContractId;
        var list = Price(contract, PriceListStatus.Draft).List.PriceListId;
        await Save();

        await ContractPriceBundle.RefreshValueAsync(db, list, default);

        Assert.Equal(expected, await db.Contracts.Where(c => c.ContractId == contract).Select(c => c.ContractValue).SingleAsync());
    }

    [Fact]
    public async Task Last_period_of_an_expired_contract_keeps_its_price()
    {
        var contract = Contract(ContractStatus.Expired).ContractId;
        Price(contract, PriceListStatus.Expired);
        Volume(contract);
        await Save();

        var sources = await new PaymentRepository(db, new AppendixEffectivity(db, TimeProvider.System)).SourcesAsync([(contract, "2026-09")], default);

        Assert.Equal(200, Assert.Single(sources[(contract, "2026-09")].Lines).Price?.UnitPrice);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 3)]
    public async Task Approved_statement_stays_current_for_any_price_list_version(int versionNo, int contentVersion)
    {
        var contract = Contract(ContractStatus.Active).ContractId;
        var (list, priceLine) = Price(contract, PriceListStatus.Effective, versionNo, contentVersion);
        var (period, volumeLine) = Volume(contract);
        var payment = new PaymentStatement { StatementId = Guid.NewGuid(), Code = "BTT-1", ContractId = contract, BillingPeriod = "2026-09",
            PriceListId = list.PriceListId, VolumePeriodId = period.VolumePeriodId, VolumeRevision = 1, Status = PaymentStatus.Approved,
            CustomerNameSnapshot = "Customer", TaxCodeSnapshot = "1", AddressSnapshot = "Address", RepresentativeSnapshot = "Representative",
            Subtotal = 2000, TotalAmount = 2000, CreatedBy = owner, CreatedAt = DateTime.UnixEpoch };
        var line = new PaymentStatementLine { LineId = Guid.NewGuid(), StatementId = payment.StatementId, PriceListLineId = priceLine.LineId,
            VolumeLineId = volumeLine.VolumeLineId, Quantity = 10, UnitPrice = 200, Amount = 2000 };
        var snapshot = JsonSerializer.Serialize(new
        {
            payment.StatementId, payment.ContractId, payment.BillingPeriod, payment.Subtotal, payment.TaxAmount, payment.TotalAmount,
            PriceList = new { list.PriceListId, list.VersionNo },
            Volume = new { period.VolumePeriodId, VolumeRevision = 1 },
            Customer = new { Name = "Customer", TaxCode = "1", Address = "Address", Representative = "Representative" },
            Lines = new[] { new { line.LineId, line.PriceListLineId, line.VolumeLineId, line.Quantity, line.UnitPrice, line.Amount, line.IsMandatory } }
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        db.AddRange(payment, line, new ApprovalRound { RoundId = Guid.NewGuid(), StatementId = payment.StatementId, RoundNo = 1, RecordVersion = 1,
            RecordType = DocumentRecordType.PaymentStatement, Result = ApprovalResult.Completed, SubmittedBy = owner,
            SubmittedAt = DateTime.UnixEpoch.AddDays(1), EndedAt = DateTime.UnixEpoch.AddDays(2), RecordSnapshot = snapshot });
        await Save();

        var source = await new PaymentWorkflowRepository(db, TimeProvider.System).SigningSource(payment.StatementId, default);

        Assert.True(source.SourcesCurrent);
        Assert.Equal(versionNo, source.Document.PriceVersion);
    }
}
