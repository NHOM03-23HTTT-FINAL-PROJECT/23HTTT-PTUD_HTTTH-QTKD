using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Repositories;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using Xunit;

namespace QTKD.IntegrationTests;

// Real EF Core LINQ against SQLite. PostgreSQL triggers, locks, enum DDL and concurrent
// reservations require the separate PostgreSQL/PGlite verification; this suite does not claim them.
public sealed class ContractEffectivityRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Clock clock = new("2026-11-15T05:00:00Z");
    private readonly Guid owner = Guid.NewGuid(), department = Guid.NewGuid(), customer = Guid.NewGuid();
    private readonly Guid storage = Guid.NewGuid(), transport = Guid.NewGuid(), area = Guid.NewGuid();
    private readonly Guid parent = Guid.NewGuid();
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private static DateOnly Day(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd");

    public ContractEffectivityRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount
        {
            UserId = owner, Username = "sales", CompanyEmail = "sales@example.invalid", FullName = "Sales owner",
            DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only"
        });
        db.Add(new Customer
        {
            CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "0123456789",
            Address = "Address", LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner
        });
        db.Services.AddRange(
            new Service { ServiceId = storage, ServiceCode = "STORAGE", ServiceName = "Storage", Unit = "day", RequiresArea = true },
            new Service { ServiceId = transport, ServiceCode = "TRANSPORT", ServiceName = "Transport", Unit = "trip", RequiresArea = true });
        db.Areas.Add(new Area
        {
            AreaId = area, AreaCode = "PORT-A", AreaName = "Port A", AreaType = "port", Level = 1,
            HierarchyPath = "/PORT-A", AreaM2 = 100, Capacity = 100
        });
        db.Contracts.Add(Document(parent, "HD-1", ContractStatus.Signed));
        db.Add(new ContractItem { ItemId = Guid.NewGuid(), ContractId = parent, ServiceId = storage, AreaId = area, AreaNameSnapshot = "Port A" });
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private Actor Actor => new(owner, "SalesStaff", department, "Sales owner");
    private AppendixEffectivity Effectivity => new(db, clock);
    private EffectiveContractRepository Repository => new(db, new ContractRepository(db), Effectivity);
    private ContractLifecycle Lifecycle => new(db, Effectivity, clock);

    private Contract Document(Guid id, string code, ContractStatus status, Guid? parentId = null) => new()
    {
        ContractId = id, ContractCode = code, DocumentType = parentId is null ? ContractDocumentType.Contract : ContractDocumentType.Appendix,
        ParentContractId = parentId, CustomerId = customer, Title = code, ContractType = "Logistics", SourceMode = "blank",
        CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = department, Version = 7,
        StartDate = Day("2026-10-01"), EndDate = Day("2026-12-31"), PaymentTerms = "30 days", Content = "Original terms",
        Status = status, CreatedAt = clock.GetUtcNow().UtcDateTime, UpdatedAt = clock.GetUtcNow().UtcDateTime
    };

    private async Task<Guid> Appendix(string code, ContractStatus status = ContractStatus.Signed,
        string from = "2026-11-01", string? until = null, string? previous = null, string? next = null,
        params AppendixServiceChange[] changes)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(Document(id, code, status, parent));
        db.Add(new AppendixDetails
        {
            ContractId = id, CreatedBy = owner, EffectiveFrom = Day(from), ApplicableUntil = until is null ? null : Day(until),
            OriginalEndDate = previous is null ? null : Day(previous), NewContractEndDate = next is null ? null : Day(next),
            AdjustmentTypes = next is null ? "[\"services\"]" : "[\"extension\"]",
            ServiceChanges = JsonSerializer.Serialize(changes, WebJson), Reason = "Test amendment"
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return id;
    }

    private static AppendixServiceChange Change(string service, string operation) =>
        new() { ServiceCode = service, AreaCode = "PORT-A", Operation = operation };

    [Fact]
    public async Task Effective_projection_restores_original_service_after_temporary_removal_and_keeps_other_active_additions()
    {
        await Appendix("PL-remove", until: "2026-11-30", changes: [Change("STORAGE", "remove")]);
        await Appendix("PL-add", changes: [Change("TRANSPORT", "add")]);

        var during = await Repository.GetAsync(Actor, "HD-1", Day("2026-11-15"), default);
        var after = await Repository.GetAsync(Actor, "HD-1", Day("2026-12-01"), default);

        Assert.Equal(["TRANSPORT"], during.Services.Select(s => s.ServiceCode).ToArray());
        Assert.Equal(["STORAGE", "TRANSPORT"], after.Services.Select(s => s.ServiceCode).Order().ToArray());
        Assert.Equal("Transport", during.Services.Single().ServiceName);
        Assert.Equal("Port A", during.Services.Single().AreaName);
        Assert.Equal("Original terms", after.OriginalContent);
        Assert.Equal(1, await db.Set<ContractItem>().CountAsync(i => i.ContractId == parent));
        Assert.Equal("Original terms", (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Content);
    }

    [Fact]
    public async Task Only_signed_extensions_change_effective_end_and_nullable_application_end_follows_it()
    {
        await Appendix("PL-terms", changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-extension", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");

        Assert.Equal(Day("2026-12-31"), await Effectivity.EffectiveEndAsync(parent, Day("2026-11-15"), default));
        var extension = await db.Contracts.SingleAsync(c => c.ContractCode == "PL-extension");
        extension.Status = ContractStatus.Signed;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var projected = await Repository.GetAsync(Actor, "HD-1", Day("2027-02-01"), default);

        Assert.Equal(Day("2026-12-31"), projected.OriginalEnd);
        Assert.Equal(Day("2027-03-31"), projected.EffectiveEnd);
        Assert.True(projected.IsEffective);
        Assert.Contains(projected.Services, s => s.ServiceCode == "TRANSPORT");
        Assert.Equal(Day("2026-12-31"), (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).EndDate);
    }

    [Fact]
    public async Task Effective_projection_preserves_contract_scope()
    {
        var outsider = new Actor(Guid.NewGuid(), "SalesStaff", department, "Other sales owner");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Repository.GetAsync(outsider, "HD-1", Day("2026-11-15"), default));

        Assert.Equal(("NOT_FOUND", 404), (error.Code, error.Status));
    }

    [Fact]
    public async Task Parent_end_is_inclusive_but_next_business_day_blocks_writes_without_waiting_for_worker()
    {
        clock.Set("2026-12-31T16:59:59Z");
        await Effectivity.RequireLiveParentAsync(parent, default);

        clock.Set("2026-12-31T17:00:00Z");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.RequireLiveParentAsync(parent, default));

        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", error.Code);
    }

    [Theory]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    public async Task Ended_parent_status_blocks_writes_even_when_calendar_end_is_future(ContractStatus status)
    {
        var document = await db.Contracts.SingleAsync(c => c.ContractId == parent);
        document.Status = status;
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.RequireLiveParentAsync(parent, default));

        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", error.Code);
    }

    [Fact]
    public async Task Lifecycle_activates_signed_parent_and_child_once_with_audit_and_immutable_content()
    {
        var child = await Appendix("PL-active", changes: [Change("TRANSPORT", "add")]);

        await Lifecycle.Run(default);
        await Lifecycle.Run(default);

        var documents = await db.Contracts.AsNoTracking().Where(c => c.ContractId == parent || c.ContractId == child).ToListAsync();
        Assert.All(documents, c => Assert.Equal(ContractStatus.Active, c.Status));
        Assert.All(documents, c => Assert.Equal(7, c.Version));
        Assert.All(documents, c => Assert.Equal("Original terms", c.Content));
        Assert.All(documents, c => Assert.Equal(Day("2026-12-31"), c.EndDate));
        var audits = await db.Set<AuditLog>().AsNoTracking().ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.Equal(("CONTRACT_ACTIVATED", "Signed", "Active"), (a.Action, a.StatusBefore, a.StatusAfter)));
        Assert.All(audits, a => Assert.Null(a.ActorId));
    }

    [Fact]
    public async Task Lifecycle_expires_parent_and_child_at_end_even_when_unsigned_extension_is_reserved()
    {
        var child = await Appendix("PL-active", changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-extension-draft", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");
        await Lifecycle.Run(default);
        clock.Set("2027-01-01T05:00:00Z");

        await Lifecycle.Run(default);

        Assert.Equal(ContractStatus.Expired, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        Assert.Equal(ContractStatus.Expired, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == child)).Status);
        Assert.Equal(ContractStatus.Draft, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractCode == "PL-extension-draft")).Status);
        Assert.Equal(2, await db.Set<AuditLog>().CountAsync(a => a.Action == "CONTRACT_EXPIRED"));
        Assert.False((await Repository.GetAsync(Actor, "HD-1", Day("2027-01-01"), default)).IsEffective);
    }

    [Fact]
    public async Task Lifecycle_does_not_activate_approved_unsigned_parent()
    {
        var document = await db.Contracts.SingleAsync(c => c.ContractId == parent);
        document.Status = ContractStatus.Approved;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await Lifecycle.Run(default);

        Assert.Equal(ContractStatus.Approved, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        Assert.Empty(await db.Set<AuditLog>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Draft_extension_reservation_blocks_overlap_and_dependent_cancellation()
    {
        var first = await Appendix("PL-first", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");
        var overlap = new AppendixDraft
        {
            Title = "Overlap", EffectiveFrom = "2026-11-15", AdjustmentTypes = ["extension"],
            ExtensionBaseEndDate = "2026-12-31", NewContractEndDate = "2027-06-30", Reason = "Extend"
        };

        Assert.Equal("EXTENSION_OVERLAP", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateDraftAsync(parent, null, overlap, default))).Code);

        await Appendix("PL-next", ContractStatus.Draft, previous: "2027-03-31", next: "2027-06-30");

        Assert.Equal("APPENDIX_HAS_DEPENDENTS", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateRemovalAsync(first, default))).Code);
    }

    [Fact]
    public async Task Draft_service_reservations_block_cancelling_source_of_later_removal()
    {
        var source = await Appendix("PL-add", ContractStatus.Draft, changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-remove", ContractStatus.Draft, from: "2026-11-15", changes: [Change("TRANSPORT", "remove")]);

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.ValidateRemovalAsync(source, default));

        Assert.Equal("SERVICE_CHANGE_CONFLICT", error.Code);
    }

    [Fact]
    public async Task Editing_away_service_addition_cannot_leave_later_reserved_removal_without_source()
    {
        var source = await Appendix("PL-add", ContractStatus.Draft, changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-remove", ContractStatus.Draft, from: "2026-11-15", changes: [Change("TRANSPORT", "remove")]);
        var replacement = new AppendixDraft
        {
            Title = "Terms only", EffectiveFrom = "2026-11-01", AdjustmentTypes = ["terms"], Reason = "Edit",
            TermsBefore = "Original", TermsAfter = "Updated"
        };

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.ValidateDraftAsync(parent, source, replacement, default));

        Assert.Equal("SERVICE_CHANGE_CONFLICT", error.Code);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class Clock(string utc) : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.Parse(utc);
        public void Set(string value) => now = DateTimeOffset.Parse(value);
        public override DateTimeOffset GetUtcNow() => now;
    }
}
