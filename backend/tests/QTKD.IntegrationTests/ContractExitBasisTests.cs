using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ContractExitBasisTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Clock clock = new();
    private readonly ContractExitCase request = new()
    {
        ContractId = Guid.NewGuid(), Kind = "termination", RequestedOn = new(2026, 11, 20), EffectiveOn = new(2026, 12, 7)
    };
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public ContractExitBasisTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new Contract
        {
            ContractId = request.ContractId, ContractCode = "HD-EXIT", Title = "Contract",
            StartDate = new(2026, 1, 1), EndDate = new(2027, 12, 31), Status = ContractStatus.Active
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task No_volume_or_price_is_informational_but_retained_snapshot_counts_as_activity()
    {
        var basis = new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock);
        var initial = await basis.GetAsync(request, "operations", default);
        var empty = JsonSerializer.SerializeToElement(initial.Data, Web);
        Assert.True(initial.CanConfirm);
        Assert.False(empty.GetProperty("hasVolumeActivity").GetBoolean());
        Assert.False(empty.GetProperty("hasPriceList").GetBoolean());
        var period = new VolumePeriod { VolumePeriodId = Guid.NewGuid(), ContractId = request.ContractId,
            BillingPeriod = "2026-11", Revision = 1, Status = VolumeStatus.Locked };
        db.Add(period);
        db.Add(new VolumePeriodVersion { VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId,
            Revision = 1, Snapshot = "{\"lines\":[{\"quantity\":1}]}" });
        await db.SaveChangesAsync();
        var populated = JsonSerializer.SerializeToElement((await basis.GetAsync(request, "operations", default)).Data, Web);
        Assert.True(populated.GetProperty("hasVolumeActivity").GetBoolean());
        Assert.Single(populated.GetProperty("volumePeriods").EnumerateArray());
    }

    [Fact]
    public async Task Official_volume_requires_locked_snapshot_and_finance_requires_applicable_price()
    {
        var basis = new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock);
        var pending = await basis.GetAsync(request, "operations", default);
        Assert.True(pending.CanConfirm);
        Assert.False(JsonSerializer.SerializeToElement(pending.Data, Web).GetProperty("officialVolumeAvailable").GetBoolean());
        var period = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), ContractId = request.ContractId, BillingPeriod = "2026-12", Revision = 2, Status = VolumeStatus.Locked
        };
        var serviceId = Guid.NewGuid();
        db.Add(period);
        db.Add(new VolumePeriodVersion
        {
            VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, Revision = 2,
            Snapshot = JsonSerializer.Serialize(new
            {
                lines = new[] { new { id = Guid.NewGuid(), serviceId, service = "Storage", quantity = 2m, unit = "day", performedAt = "2026-12-06T08:00:00Z" } }
            }, Web)
        });
        await db.SaveChangesAsync();
        Assert.True((await basis.GetAsync(request, "operations", default)).CanConfirm);
        var noPrice = await basis.GetAsync(request, "accounting", default);
        Assert.False(noPrice.CanConfirm);
        Assert.Equal(JsonValueKind.Null, JsonSerializer.SerializeToElement(noPrice.Data, Web).GetProperty("unbilledTotal").ValueKind);

        var price = new PriceList
        {
            PriceListId = Guid.NewGuid(), PriceListCode = "BG-EXIT", ContractId = request.ContractId,
            Status = PriceListStatus.Effective, EffectiveFrom = new(2026, 12, 1), EffectiveTo = new(2026, 12, 31)
        };
        db.Add(price);
        db.Add(new PriceListLine
        {
            LineId = Guid.NewGuid(), PriceListId = price.PriceListId, ContractId = request.ContractId,
            ServiceId = serviceId, Unit = "day", UnitPrice = 100m, TaxRate = 10m,
            AppliedFrom = price.EffectiveFrom, AppliedTo = price.EffectiveTo
        });
        await db.SaveChangesAsync();
        var calculated = await basis.GetAsync(request, "accounting", default);
        Assert.True(calculated.CanConfirm);
        Assert.NotEqual(noPrice.Version, calculated.Version);
        var data = JsonSerializer.SerializeToElement(calculated.Data, Web);
        Assert.Equal(220m, data.GetProperty("unbilledTotal").GetDecimal());
        Assert.False(data.GetProperty("debtAvailable").GetBoolean());
    }

    [Fact]
    public async Task Agreed_stop_date_selects_actual_service_month_before_future_effective_date()
    {
        request.EffectiveOn = new(2026, 12, 25);
        request.Tasks.Add(new ContractExitTask
        {
            Stage = "operations", Status = "confirmed",
            Result = "{\"stopServiceOn\":\"2026-11-30\",\"volumeDisposition\":\"settled\"}"
        });
        var period = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), ContractId = request.ContractId,
            BillingPeriod = "2026-11", Revision = 1, Status = VolumeStatus.Locked
        };
        db.Add(period);
        db.Add(new VolumePeriodVersion
        {
            VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId,
            Revision = 1, Snapshot = "{\"lines\":[]}"
        });
        await db.SaveChangesAsync();
        var basis = new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock);
        var operational = JsonSerializer.SerializeToElement((await basis.GetAsync(request, "operations", default)).Data, Web);
        Assert.Equal("2026-11", operational.GetProperty("billingPeriod").GetString());
        Assert.Equal("2026-11-30", operational.GetProperty("through").GetString());
        Assert.True(operational.GetProperty("officialVolumeAvailable").GetBoolean());
        var accounting = await basis.GetAsync(request, "accounting", default);
        Assert.True(accounting.CanConfirm);
        var financial = JsonSerializer.SerializeToElement(accounting.Data, Web);
        Assert.True(financial.GetProperty("selectionRequired").GetBoolean());
        Assert.Equal(0m, financial.GetProperty("unbilledTotal").GetDecimal());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Finance_includes_prior_period_and_does_not_hide_missing_prior_price(bool priceCoversPrior)
    {
        var service = Guid.NewGuid();
        var prior = AddSnapshot("2026-11", service, 3m, "2026-11-20T08:00:00Z");
        var final = AddSnapshot("2026-12", service, 2m, "2026-12-06T08:00:00Z");
        AddSnapshot("2026-12", service, 99m, "2026-12-20T08:00:00Z", appendTo: final);
        var price = new PriceList { PriceListId = Guid.NewGuid(), PriceListCode = "BG-ALL", ContractId = request.ContractId,
            Status = PriceListStatus.Effective, EffectiveFrom = new(2026, priceCoversPrior ? 11 : 12, 1), EffectiveTo = new(2026, 12, 31) };
        db.Add(price);
        db.Add(new PriceListLine { LineId = Guid.NewGuid(), PriceListId = price.PriceListId, ContractId = request.ContractId,
            ServiceId = service, Unit = "day", UnitPrice = 100m, TaxRate = 0m, AppliedFrom = price.EffectiveFrom, AppliedTo = price.EffectiveTo });
        await db.SaveChangesAsync();
        var result = await new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock).GetAsync(request, "accounting", default);
        var data = JsonSerializer.SerializeToElement(result.Data, Web);
        Assert.Equal(2, data.GetProperty("lines").GetArrayLength());
        Assert.Equal(2, data.GetProperty("unbilledPeriodIds").GetArrayLength());
        if (priceCoversPrior) Assert.Equal(500m, data.GetProperty("unbilledTotal").GetDecimal());
        else Assert.Equal(JsonValueKind.Null, data.GetProperty("unbilledTotal").ValueKind);
    }

    [Fact]
    public async Task None_uses_chosen_stop_day_and_exposes_snapshot_activity_dates()
    {
        request.EffectiveOn = new(2026, 12, 25);
        request.Tasks.Add(new() { Stage = "operations", Status = "in-progress", Result = "{\"stopServiceOn\":\"2026-12-01\",\"volumeDisposition\":\"none\"}" });
        AddSnapshot("2026-12", Guid.NewGuid(), 1m, "2026-12-06T08:00:00Z");
        await db.SaveChangesAsync();
        var result = await new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock).GetAsync(request, "operations", default);
        var data = JsonSerializer.SerializeToElement(result.Data, Web);
        Assert.False(data.GetProperty("hasVolumeActivity").GetBoolean());
        Assert.Equal("2026-12-06", data.GetProperty("volumeActivityDates")[0].GetString());
    }

    private Guid AddSnapshot(string month, Guid service, decimal quantity, string performedAt, Guid? appendTo = null)
    {
        var id = appendTo ?? Guid.NewGuid();
        var line = new { id = Guid.NewGuid(), serviceId = service, service = "Storage", quantity, unit = "day", performedAt };
        if (appendTo is not null)
        {
            var existing = db.ChangeTracker.Entries<VolumePeriodVersion>().Single(e => e.Entity.VolumePeriodId == id).Entity;
            var node = System.Text.Json.Nodes.JsonNode.Parse(existing.Snapshot)!;
            node["lines"]!.AsArray().Add(JsonSerializer.SerializeToNode(line, Web));
            existing.Snapshot = node.ToJsonString();
            return id;
        }
        db.Add(new VolumePeriod { VolumePeriodId = id, ContractId = request.ContractId, BillingPeriod = month, Revision = 1, Status = VolumeStatus.Locked });
        db.Add(new VolumePeriodVersion { VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = id, Revision = 1,
            Snapshot = JsonSerializer.Serialize(new { lines = new[] { line } }, Web) });
        return id;
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 0, 0, 0, TimeSpan.Zero);
    }
}
