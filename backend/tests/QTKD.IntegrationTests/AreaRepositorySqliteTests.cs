using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using AuditLog = QTKD.Infrastructure.Persistence.Schema.AuditLog;
using ContractItem = QTKD.Infrastructure.Persistence.Schema.ContractItem;
using PriceListLine = QTKD.Infrastructure.Persistence.Schema.PriceListLine;
using VolumeLine = QTKD.Infrastructure.Persistence.Schema.VolumeLine;
using UserAccount = QTKD.Infrastructure.Persistence.Schema.UserAccount;
using Xunit;

namespace QTKD.IntegrationTests;

// AreaRepository LINQ against in-memory SQLite: search filters/paging, the change and its audit row in one save,
// history with the actor, and replacing area services. PostgreSQL enums and RLS are NOT verified here.
public sealed class AreaRepositorySqliteTests : IDisposable
{
    // Foreign keys off: only the area rows and the rows under test matter, not every referenced table.
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid manager = Guid.NewGuid();

    public AreaRepositorySqliteTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.UserAccounts.Add(new UserAccount
        {
            UserId = manager, Username = "tp.kt", FullName = "Trưởng phòng KT", CompanyEmail = "tp.kt@example.invalid",
            Role = UserRole.OperationsManager, Status = UserStatus.Active,
        });
        db.SaveChanges();
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private Area Seed(string code, string name, Area? parent = null, ActiveStatus status = ActiveStatus.Active, string type = "CANG")
    {
        var area = new Area
        {
            AreaId = Guid.NewGuid(), AreaCode = code, AreaName = name, AreaType = type, ParentAreaId = parent?.AreaId,
            Level = (parent?.Level ?? 0) + 1, HierarchyPath = $"{parent?.HierarchyPath}/{code}", AreaM2 = 10, Capacity = 1, Status = status,
        };
        db.Areas.Add(area);
        db.SaveChanges();
        return area;
    }

    private AreaRepository Repository() => new(db);

    [Fact]
    public async Task Search_filters_by_keyword_type_status_and_parent_code_ordered_by_level_then_code()
    {
        var cang = Seed("KV-CANG", "Cảng chính");
        Seed("KV-BAI-2", "Bãi hai", cang, type: "Bãi CY");
        Seed("KV-BAI-1", "Bãi một", cang, type: "BAI_CY");
        Seed("KV-KHO", "Kho tạm ngưng", status: ActiveStatus.Suspended, type: "KHO_CFS");
        db.ChangeTracker.Clear();

        var (byParent, total) = await Repository().SearchAsync(
            new AreaSearch("bãi", ActiveStatus.Active, ["BAI_CY", "Bãi CY"], null, null, "kv-cang", 1, 20), default);
        Assert.Equal(2, total);
        Assert.Equal(["KV-BAI-1", "KV-BAI-2"], byParent.Select(a => a.AreaCode));
        Assert.Equal("KV-CANG", byParent[0].ParentArea!.AreaCode);

        var (page, all) = await Repository().SearchAsync(new AreaSearch(null, null, null, null, null, null, 2, 3), default);
        Assert.Equal(4, all);
        Assert.Equal("KV-BAI-2", Assert.Single(page).AreaCode);
    }

    [Fact]
    public async Task Save_writes_the_change_and_its_audit_row_together_and_history_names_the_actor()
    {
        var repository = Repository();
        var area = new Area { AreaId = Guid.NewGuid(), AreaCode = "KV-NEW", AreaName = "Mới", AreaType = "CANG", Level = 1, HierarchyPath = "/KV-NEW" };
        repository.Add(area);

        await repository.SaveAsync(new AreaAuditEntry(manager, "10.0.0.1", area.AreaId, "AREA_CREATED", null, "Active", "Tạo mới"), default);
        db.ChangeTracker.Clear();

        Assert.True(await db.Areas.AnyAsync(a => a.AreaCode == "KV-NEW"));
        var log = await db.Set<AuditLog>().SingleAsync();
        Assert.Equal(("Area", area.AreaId, "AREA_CREATED", manager, "Active", "10.0.0.1"),
            (log.EntityType, log.EntityId, log.Action, log.ActorId, log.StatusAfter, log.IpAddress));
        var history = Assert.Single(await Repository().HistoryAsync(area.AreaId, default));
        Assert.Equal(("AREA_CREATED", "Tạo mới", "Trưởng phòng KT", UserRole.OperationsManager),
            (history.Action, history.Note, history.ActorName, history.ActorRole));
    }

    [Fact]
    public async Task Name_check_is_per_parent_case_insensitive_and_skips_the_area_itself()
    {
        var cang = Seed("KV-CANG", "Cảng chính");
        var bai = Seed("KV-BAI", "Bãi A", cang);

        var repository = Repository();
        var same = await repository.FindByNameAsync(cang.AreaId, "bãi a", null, default);
        Assert.Equal(("KV-BAI", "KV-CANG"), (same!.AreaCode, same.ParentArea!.AreaCode));
        Assert.Null(await repository.FindByNameAsync(null, "Bãi A", null, default));
        Assert.Null(await repository.FindByNameAsync(cang.AreaId, "Bãi A", bai.AreaId, default));
        Assert.Equal(bai.AreaId, (await repository.FindAsync("kv-bai", default))!.AreaId);
    }

    [Fact]
    public async Task User_lookup_is_exact_and_assignment_lookup_is_scoped_to_the_area()
    {
        var a = Seed("KV-A", "A");
        var b = Seed("KV-B", "B");
        var onB = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = b.AreaId, UserId = manager, FromDate = DateTime.UtcNow };
        db.AreaAssignments.Add(onB);
        db.SaveChanges();

        var repository = Repository();
        Assert.Equal(manager, (await repository.FindUserAsync(null, "tp.kt", default))!.UserId);
        Assert.Null(await repository.FindUserAsync(null, "Trưởng phòng KT", default));
        Assert.Null(await repository.FindUserAsync(null, "khong-co", default));
        Assert.Equal(UserStatus.Active, (await repository.FindUserAsync(manager, null, default))!.Status);
        Assert.Null(await repository.FindAssignmentAsync(a.AreaId, onB.AssignmentId, default));
        Assert.NotNull(await repository.FindAssignmentAsync(b.AreaId, onB.AssignmentId, default));
    }

    [Fact]
    public async Task References_count_distinct_price_lists_contracts_and_output_periods_of_the_area()
    {
        var area = Seed("KV-A", "A");
        var other = Seed("KV-B", "B");
        Guid priceList = Guid.NewGuid(), contract = Guid.NewGuid(), period = Guid.NewGuid();
        db.AddRange(
            new PriceListLine { LineId = Guid.NewGuid(), PriceListId = priceList, ServiceId = Guid.NewGuid(), AreaId = area.AreaId, Unit = "Cont" },
            new PriceListLine { LineId = Guid.NewGuid(), PriceListId = priceList, ServiceId = Guid.NewGuid(), AreaId = area.AreaId, Unit = "Cont" },
            new ContractItem { ItemId = Guid.NewGuid(), ContractId = contract, ServiceId = Guid.NewGuid(), AreaId = area.AreaId, AreaNameSnapshot = "A" },
            new ContractItem { ItemId = Guid.NewGuid(), ContractId = Guid.NewGuid(), ServiceId = Guid.NewGuid(), AreaId = other.AreaId, AreaNameSnapshot = "B" },
            new VolumeLine { VolumeLineId = Guid.NewGuid(), VolumePeriodId = period, AreaId = area.AreaId, ServiceId = Guid.NewGuid() });
        db.SaveChanges();

        Assert.Equal(new AreaReferenceCounts(1, 1, 1), await Repository().ReferencesAsync(area.AreaId, default));
        Assert.Equal(new AreaReferenceCounts(0, 1, 0), await Repository().ReferencesAsync(other.AreaId, default));
    }

    [Fact]
    public async Task Replace_services_removes_the_others_and_adds_the_missing()
    {
        var area = Seed("KV-CANG", "Cảng chính");
        Service Catalog(string name)
        {
            var s = new Service { ServiceId = Guid.NewGuid(), ServiceCode = name, ServiceName = name, Unit = "Lô" };
            db.Services.Add(s);
            return s;
        }
        var keep = Catalog("Nâng hạ");
        var drop = Catalog("Lưu bãi");
        var add = Catalog("Đóng rút");
        db.AreaServices.AddRange(new AreaService { AreaId = area.AreaId, ServiceId = keep.ServiceId }, new AreaService { AreaId = area.AreaId, ServiceId = drop.ServiceId });
        db.SaveChanges();
        db.ChangeTracker.Clear();

        var repository = Repository();
        await repository.ReplaceServicesAsync(area.AreaId, [keep.ServiceId, add.ServiceId], default);
        await repository.SaveAsync(null, default);

        var names = (await Repository().AreaServicesAsync(area.AreaId, default)).Select(s => s.Service.ServiceName).ToHashSet();
        Assert.True(names.SetEquals(["Nâng hạ", "Đóng rút"]), string.Join(", ", names));
        Assert.Empty(await db.Set<AuditLog>().ToListAsync());
    }
}
