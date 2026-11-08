using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Areas;

// AreasService with a fake repository: hierarchy rules, row version, cascades, error codes and the audit entry of each write.
public sealed class AreasServiceTests
{
    private readonly Actor actor = new(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "Trưởng phòng KT");
    private readonly FakeRepository repository = new();
    private AreasService Service() => new(repository, TimeProvider.System);

    // KV-CANG (1) → KV-BAI (2) → KV-BLOCK (3), plus KV-KHO (1) with no children.
    private readonly Area cang, bai, block, kho;

    public AreasServiceTests()
    {
        cang = Add("KV-CANG", null);
        bai = Add("KV-BAI", cang);
        block = Add("KV-BLOCK", bai);
        kho = Add("KV-KHO", null);
    }

    private Area Add(string code, Area? parent)
    {
        var area = new Area
        {
            AreaId = Guid.NewGuid(), AreaCode = code, AreaName = code, AreaType = "CANG", ParentAreaId = parent?.AreaId,
            ParentArea = parent, Level = (parent?.Level ?? 0) + 1, HierarchyPath = $"{parent?.HierarchyPath}/{code}",
            AreaM2 = 100, Capacity = 10, RowVersion = 1,
        };
        repository.Areas.Add(area);
        return area;
    }

    private static CreateAreaDto Draft(string code, Guid? parent = null) =>
        new() { AreaCode = code, AreaName = "Khu mới", AreaType = "BAI_CY", ParentAreaId = parent, AreaM2 = 50, Capacity = 5 };

    private static async Task<BusinessException> Fails(Func<Task> action, string code, int status)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(action);
        Assert.Equal((code, status), (error.Code, error.Status));
        return error;
    }

    [Fact]
    public async Task Create_under_a_parent_sets_level_and_path_and_audits_the_actor()
    {
        var created = await Service().CreateAreaAsync(actor, "10.0.0.1", Draft("kv-new", kho.AreaId), default);

        Assert.Equal(("KV-NEW", 2, "/KV-KHO/KV-NEW", ActiveStatus.Active), (created.AreaCode, created.Level, created.HierarchyPath, created.Status));
        var audit = Assert.Single(repository.Saved)!;
        Assert.Equal((actor.Id, "10.0.0.1", created.AreaId, "AREA_CREATED", "Active"),
            (audit.ActorId, audit.IpAddress, audit.AreaId, audit.Action, audit.StatusAfter));
    }

    [Fact]
    public async Task Create_rejects_duplicate_code_duplicate_name_and_a_fourth_level_without_saving()
    {
        await Fails(() => Service().CreateAreaAsync(actor, null, Draft("kv-cang"), default), "DUPLICATE_CODE", 400);
        var sameName = Draft("KV-Y", cang.AreaId);
        sameName.AreaName = "kv-bai";
        await Fails(() => Service().CreateAreaAsync(actor, null, sameName, default), "DUPLICATE_NAME", 400);
        await Fails(() => Service().CreateAreaAsync(actor, null, Draft("KV-Z", block.AreaId), default), "INVALID_PARENT", 400);
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task Change_parent_by_code_moves_the_branch_and_keeps_the_new_parent_id()
    {
        var moved = await Service().ChangeParentAsync(actor, null, "KV-BAI", new ChangeAreaParentDto { NewParentCode = "kv-kho", RowVersion = 1 }, default);

        Assert.Equal((kho.AreaId, 2, "/KV-KHO/KV-BAI", 2), (bai.ParentAreaId, moved.Level, moved.HierarchyPath, moved.RowVersion));
        Assert.Equal((3, "/KV-KHO/KV-BAI/KV-BLOCK", 2), (block.Level, block.HierarchyPath, block.RowVersion));
        Assert.Equal("AREA_PARENT_CHANGED", Assert.Single(repository.Saved)!.Action);
    }

    [Fact]
    public async Task Change_parent_rejects_self_cycle_and_depth_over_three()
    {
        await Fails(() => Service().ChangeParentAsync(actor, null, "KV-CANG", new ChangeAreaParentDto { NewParentAreaId = cang.AreaId }, default), "INVALID_PARENT", 400);
        await Fails(() => Service().ChangeParentAsync(actor, null, "KV-CANG", new ChangeAreaParentDto { NewParentAreaId = block.AreaId }, default), "INVALID_PARENT", 400);
        // KV-CANG has two levels below it, so it cannot go under another level-1 area.
        await Fails(() => Service().ChangeParentAsync(actor, null, "KV-CANG", new ChangeAreaParentDto { NewParentAreaId = kho.AreaId }, default), "INVALID_PARENT", 400);
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task Stale_row_version_is_conflict_and_nothing_is_saved()
    {
        await Fails(() => Service().UpdateAreaAsync(actor, null, "KV-KHO", new UpdateAreaDto
        {
            AreaName = "Kho", AreaType = "KHO_CFS", AreaM2 = 1, Capacity = 1, RowVersion = 7,
        }, default), "CONFLICT", 409);
        await Fails(() => Service().ChangeStatusAsync(actor, null, "KV-KHO", new ChangeAreaStatusDto { Status = ActiveStatus.Suspended, RowVersion = 2 }, default), "CONFLICT", 409);
        Assert.Empty(repository.Saved);
        Assert.Equal(1, kho.RowVersion);
    }

    [Fact]
    public async Task Suspending_a_parent_suspends_every_descendant_and_audits_both_statuses()
    {
        await Service().ChangeStatusAsync(actor, null, "KV-CANG", new ChangeAreaStatusDto { Status = ActiveStatus.Suspended, Reason = "Bảo trì", RowVersion = 1 }, default);

        Assert.All(new[] { cang, bai, block }, a => Assert.Equal(ActiveStatus.Suspended, a.Status));
        Assert.Equal(ActiveStatus.Active, kho.Status);
        var audit = Assert.Single(repository.Saved)!;
        Assert.Equal(("AREA_STATUS_CHANGED", "Active", "Suspended", "Bảo trì"), (audit.Action, audit.StatusBefore, audit.StatusAfter, audit.Note));
    }

    [Fact]
    public async Task Missing_area_is_not_found()
    {
        await Fails(() => Service().GetByIdOrCodeAsync("KV-NONE", default), "NOT_FOUND", 404);
        await Fails(() => Service().SetServicesAsync(actor, null, "KV-NONE", new SetServicesDto(), default), "NOT_FOUND", 404);
    }

    [Fact]
    public async Task Assigning_someone_already_assigned_is_rejected()
    {
        repository.OpenAssignment = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = kho.AreaId, UserId = repository.User.UserId };

        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { UserId = repository.User.UserId }, default), "ALREADY_ASSIGNED", 400);
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task History_maps_legacy_actions_and_counts_versions()
    {
        repository.History =
        [
            new("CREATE", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), null, "Active", null, "An", UserRole.OperationsStaff),
            new("AREA_STATUS_CHANGED", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc), "Active", "Suspended", "Bảo trì", null, null),
        ];

        var history = (await Service().GetByIdOrCodeAsync("KV-KHO", default)).History;

        Assert.Equal(("create", "Tạo mới khu vực", "An", "Nhân viên Khai thác", 1), (history[0].Kind, history[0].Action, history[0].By, history[0].ByTitle, history[0].Version));
        Assert.Equal(("status", "Tạm ngưng khu vực", 2, "Bảo trì"), (history[1].Kind, history[1].Action, history[1].Version, history[1].Reason));
    }

    private sealed class FakeRepository : IAreaRepository
    {
        public readonly List<Area> Areas = [];
        public readonly List<AreaAuditEntry?> Saved = [];
        public readonly AreaUserRecord User = new(Guid.NewGuid(), "Nhân viên KT", "nv.kt", UserRole.OperationsStaff);
        public AreaAssignment? OpenAssignment;
        public List<AreaHistoryRecord> History = [];

        public Task<(IReadOnlyList<Area> Items, int Total)> SearchAsync(AreaSearch query, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<Area>, int)>((Areas, Areas.Count));
        public Task<List<Area>> ListAllAsync(CancellationToken ct) => Task.FromResult(Areas.ToList());
        public Task<Area?> FindAsync(string idOrCode, CancellationToken ct) => Task.FromResult(Areas.FirstOrDefault(a =>
            a.AreaId.ToString() == idOrCode || string.Equals(a.AreaCode, idOrCode, StringComparison.OrdinalIgnoreCase)));
        public Task<bool> CodeExistsAsync(string code, CancellationToken ct) =>
            Task.FromResult(Areas.Any(a => string.Equals(a.AreaCode, code, StringComparison.OrdinalIgnoreCase)));
        public Task<bool> NameExistsAsync(Guid? parentId, string name, Guid? except, CancellationToken ct) =>
            Task.FromResult(Areas.Any(a => a.AreaId != except && a.ParentAreaId == parentId && string.Equals(a.AreaName, name, StringComparison.OrdinalIgnoreCase)));
        public Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AreaUserRecord>>([User]);
        public Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaUserRecord>>([User]);
        public Task<AreaUserRecord?> FindUserAsync(string staffCode, CancellationToken ct) => Task.FromResult<AreaUserRecord?>(User);
        public Task<AreaUserRecord> UserForAssignmentAsync(Guid? userId, string? staffCode, CancellationToken ct) => Task.FromResult(User);
        public Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct) => Task.FromResult(OpenAssignment);
        public Task<AreaAssignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken ct) => Task.FromResult<AreaAssignment?>(null);
        public Task<List<Service>> ServicesAsync(CancellationToken ct) => Task.FromResult(new List<Service>());
        public Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaService>>([]);
        public void Add(Area area) => Areas.Add(area);
        public void Add(AreaAssignment assignment) { }
        public void Add(Service service) { }
        public Task ReplaceServicesAsync(Guid areaId, IReadOnlyCollection<Guid> serviceIds, CancellationToken ct) => Task.CompletedTask;
        public Task SaveAsync(AreaAuditEntry? audit, CancellationToken ct)
        {
            Saved.Add(audit);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<AreaHistoryRecord>> HistoryAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaHistoryRecord>>(History);
        public Task<IReadOnlyList<AreaPriceListRecord>> PriceListsAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaPriceListRecord>>([]);
        public Task<IReadOnlyList<AreaContractRecord>> ContractsAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaContractRecord>>([]);
    }
}
