using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Service = QTKD.Domain.Entities.Service;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

// Real EF Core LINQ against SQLite; the contract list (LATERAL) and the FOR UPDATE path need PostgreSQL and are not covered here.
public sealed class PaymentOptionsRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly CommandCounter commands = new();
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), service = Guid.NewGuid();

    public PaymentOptionsRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).AddInterceptors(commands).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount { UserId = owner, Username = "ops", CompanyEmail = "ops@example.invalid", FullName = "Locker", DepartmentId = Guid.NewGuid(),
            Role = UserRole.OperationsManager, Status = UserStatus.Active, PasswordHash = "test-only" });
        db.Add(new Service { ServiceId = service, ServiceCode = "LIFT", ServiceName = "Lift", Unit = "cont" });
        db.SaveChanges();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private PaymentRepository Repository() => new(db, new AppendixEffectivity(db, TimeProvider.System));

    private Contract Document(string code, ContractDocumentType type, ContractStatus status, Guid customer, Guid? parent = null)
    {
        var contract = new Contract { ContractId = Guid.NewGuid(), ContractCode = code, Title = code, ContractType = "Logistics", SourceMode = "blank",
            DocumentType = type, ParentContractId = parent, CustomerId = customer, CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = Guid.NewGuid(),
            StartDate = new(2026, 1, 1), EndDate = new(2026, 10, 31), PaymentTerms = "30 days", Content = "Terms", Status = status,
            CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch };
        db.Add(contract);
        return contract;
    }

    private Guid Contract(string code, decimal price)
    {
        var customer = Guid.NewGuid();
        db.Add(new Customer { CustomerId = customer, CustomerCode = "KH-" + code, CustomerName = "Customer " + code, TaxCode = code, Address = "Address",
            LegalRepresentative = "Representative", Email = code + "@example.invalid", AccountManagerId = owner });
        var contract = Document(code, ContractDocumentType.Contract, ContractStatus.Active, customer).ContractId;
        var list = Guid.NewGuid();
        db.Add(new PriceList { PriceListId = list, PriceListCode = "BG-" + code, ContractId = contract, EffectiveFrom = new(2026, 1, 1), EffectiveTo = new(2026, 12, 31),
            Status = PriceListStatus.Effective, CreatedBy = owner, OwnerId = owner });
        db.Add(new PriceListLine { LineId = Guid.NewGuid(), PriceListId = list, ContractItemId = Guid.NewGuid(), ContractId = contract, ServiceId = service,
            UnitPrice = price, Unit = "cont", TaxRate = 8 });
        return contract;
    }

    private void Period(Guid contract, string period, int revision, decimal quantity)
    {
        var id = Guid.NewGuid();
        db.Add(new VolumePeriod { VolumePeriodId = id, ContractId = contract, BillingPeriod = period, Status = VolumeStatus.Locked, LockedBy = owner,
            LockedAt = DateTime.UnixEpoch, Revision = revision });
        for (var r = 1; r <= revision; r++)
            db.Add(new VolumePeriodVersion { VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = id, Revision = r, Snapshot = "{}", LockedBy = owner,
                LockedAt = DateTime.UnixEpoch });
        db.Add(new VolumeLine { VolumeLineId = Guid.NewGuid(), VolumePeriodId = id, ServiceId = service, Quantity = quantity, Unit = "cont",
            PublicCode = Guid.NewGuid().ToString("N") });
    }

    private async Task Save() { await db.SaveChangesAsync(); db.ChangeTracker.Clear(); }

    [Fact]
    public async Task Sources_keep_each_contract_and_period_apart()
    {
        Guid extended = Contract("HD-1", 100), terminated = Contract("HD-2", 200);
        Period(extended, "2026-09", 1, 10);
        Period(extended, "2026-11", 3, 11);
        Period(terminated, "2026-09", 2, 20);
        var appendix = Document("PL-1", ContractDocumentType.Appendix, ContractStatus.Signed, Guid.NewGuid(), extended);
        db.Add(new AppendixDetails { ContractId = appendix.ContractId, CreatedBy = owner, EffectiveFrom = new(2026, 10, 1), OriginalEndDate = new(2026, 10, 31),
            NewContractEndDate = new(2026, 12, 31), AdjustmentTypes = "[\"extension\"]", ServiceChanges = "[]", Reason = "Extend" });
        var record = Document("BB-1", ContractDocumentType.CancellationAgreement, ContractStatus.Signed, Guid.NewGuid(), terminated);
        db.Add(new ContractExitCase { Id = Guid.NewGuid(), Code = "BB-1", ContractId = terminated, DocumentId = record.ContractId, Kind = "termination",
            EffectiveOn = new(2026, 8, 15), OwnerId = owner });
        db.Add(new PaymentStatement { StatementId = Guid.NewGuid(), Code = "BTT-1", ContractId = extended, BillingPeriod = "2026-09", PriceListId = Guid.NewGuid(),
            VolumePeriodId = Guid.NewGuid(), Status = PaymentStatus.Draft, CreatedBy = owner, CreatedAt = DateTime.UnixEpoch });
        await Save();

        var sources = await Repository().SourcesAsync(
            [(extended, "2026-09"), (extended, "2026-11"), (terminated, "2026-09"), (terminated, "2026-11"), (Guid.NewGuid(), "2026-09")], default);

        Assert.Equal(4, sources.Count);
        Assert.Equal(new("HD-1", new(2026, 10, 31), 1, 10, 100, "BTT-1"), Facts(sources[(extended, "2026-09")]));
        Assert.Equal(new("HD-1", new(2026, 12, 31), 3, 11, 100, null), Facts(sources[(extended, "2026-11")]));
        Assert.Equal(new("HD-2", new(2026, 8, 15), 2, 20, 200, null), Facts(sources[(terminated, "2026-09")]));
        Assert.Equal(new("HD-2", new(2026, 8, 15), null, null, null, null), Facts(sources[(terminated, "2026-11")]));
        Assert.Equal("Locker", sources[(extended, "2026-09")].Period!.LockedByName);
    }

    [Fact]
    public async Task Sources_use_the_same_number_of_queries_for_one_or_many_periods()
    {
        var keys = new List<(Guid ContractId, string Period)>();
        for (var i = 1; i <= 5; i++)
        {
            var contract = Contract($"HD-{i}", 100);
            foreach (var period in new[] { "2026-08", "2026-09" })
            {
                Period(contract, period, 1, 10);
                keys.Add((contract, period));
            }
        }
        await Save();

        commands.Reads = 0;
        Assert.Single(await Repository().SourcesAsync([keys[0]], default));
        var single = commands.Reads;
        commands.Reads = 0;
        Assert.Equal(10, (await Repository().SourcesAsync(keys, default)).Count);

        Assert.InRange(single, 1, 7);
        Assert.Equal(single, commands.Reads);
    }

    [Fact]
    public async Task Notices_are_queued_once_for_each_key_and_recipient()
    {
        Guid contract = Guid.NewGuid(), other = Guid.NewGuid();
        PaymentNotice first = new(owner, contract, "key-1", "One"), second = new(owner, contract, "key-2", "Two");
        await Repository().NotifyOnceAsync([first], DateTime.UnixEpoch, default);
        await Save();

        await Repository().NotifyOnceAsync([first, second, second, first with { Recipient = other }], DateTime.UnixEpoch, default);
        await Save();

        var queued = await db.Notifications.Select(n => new { n.SourceEventKey, n.RecipientId }).ToListAsync();
        Assert.Equal(3, queued.Count);
        Assert.Equal(3, queued.Distinct().Count());
    }

    private static SourceFacts Facts(PaymentSource s)
    {
        var line = s.Lines.SingleOrDefault();
        return new(s.Contract.Code, s.Contract.EffectiveEnd, s.Period?.LockedRevision, line?.Quantity, line?.Price?.UnitPrice, s.Processing?.Code);
    }

    private sealed record SourceFacts(string Contract, DateOnly End, int? Revision, decimal? Quantity, decimal? Price, string? Processing);

    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Reads;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Reads++;
            return ValueTask.FromResult(result);
        }
    }
}
