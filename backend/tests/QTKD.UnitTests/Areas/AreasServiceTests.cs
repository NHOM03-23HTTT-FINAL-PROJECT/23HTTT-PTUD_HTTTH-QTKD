using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Areas;
using QTKD.Application.Features.Areas.Dtos;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using Xunit;

namespace QTKD.UnitTests.Areas;

// AreasService with a fake repository: hierarchy rules, row version, cascades, error codes and the audit entry of each write.
public sealed class AreasServiceTests
{
    private readonly Actor actor = new(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "Trưởng phòng KT");
    private readonly FakeRepository repository = new();
    private AreasService Service() => new(repository, TimeProvider.System);

    private sealed class DeletedDrafts : IDocumentDraftRepository
    {
        public readonly List<string> Keys = [];
        public Task<StoredDocumentDraft?> GetAsync(Guid userId, string formKey, CancellationToken ct) => Task.FromResult<StoredDocumentDraft?>(null);
        public Task<bool> SaveAsync(Guid userId, StoredDocumentDraft draft, int? expectedVersion, CancellationToken ct) => Task.FromResult(true);
        public Task DeleteAsync(Guid userId, string formKey, CancellationToken ct) { Keys.Add(formKey); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Creating_an_area_removes_its_draft_only_together_with_the_save()
    {
        var drafts = new DeletedDrafts();
        var service = new AreasService(repository, TimeProvider.System, drafts);

        repository.SaveFailure = new InvalidOperationException("db down");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAreaAsync(actor, null, Draft("KV-KL"), default));
        Assert.Empty(drafts.Keys);

        repository.SaveFailure = null;
        await service.CreateAreaAsync(actor, null, Draft("KV-KL2", bai.AreaId), default);
        Assert.Equal(["area-new"], drafts.Keys);
    }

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
        Assert.Equal([block.AreaId, bai.AreaId], repository.Saved.Select(a => a!.AreaId));
        Assert.All(repository.Saved, audit => Assert.Equal("AREA_PARENT_CHANGED", audit!.Action));
        Assert.Contains("/KV-CANG/KV-BAI/KV-BLOCK", repository.Saved[0]!.ValueBefore);
        Assert.Contains("/KV-KHO/KV-BAI/KV-BLOCK", repository.Saved[0]!.ValueAfter);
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
        Assert.Equal([bai.AreaId, block.AreaId, cang.AreaId], repository.Saved.Select(a => a!.AreaId));
        Assert.All(repository.Saved.Take(2), a => Assert.Contains("KV-CANG", a!.ValueAfter));
        var audit = repository.Saved[^1]!;
        Assert.Equal(("AREA_STATUS_CHANGED", "Active", "Suspended", "Bảo trì"), (audit.Action, audit.StatusBefore, audit.StatusAfter, audit.Note));
    }

    private static ChangeAreaStatusDto Suspend() => new() { Status = ActiveStatus.Suspended, Reason = "Bảo trì", RowVersion = 1 };

    [Fact]
    public async Task Suspension_sends_one_notice_per_contract_to_its_owner_covering_the_whole_branch()
    {
        var owner = Guid.NewGuid();
        var (hd1, hd2) = (Guid.NewGuid(), Guid.NewGuid());
        repository.ContractItems.AddRange([
            new(hd1, "HD-000001", owner, true, null, "Lưu kho", "KV-BAI"),
            new(hd1, "HD-000001", owner, true, null, "Nâng hạ", "KV-BLOCK"),
            new(hd2, "HD-000002", owner, true, null, "Lưu kho", "KV-BLOCK"),
        ]);

        await Service().ChangeStatusAsync(actor, null, "KV-CANG", Suspend(), default);

        Assert.Equal(new[] { cang.AreaId, bai.AreaId, block.AreaId }.Order(), repository.QueriedAreas!.Order());
        Assert.Equal(2, repository.ContractNotices.Count);
        var first = repository.ContractNotices.Single(n => n.Record == hd1);
        Assert.Equal(owner, first.Recipient);
        Assert.Contains("Khu vực KV-CANG - KV-CANG đã tạm ngưng từ", first.Content);
        Assert.Contains("Hợp đồng HD-000001 có 2 hạng mục bị ảnh hưởng: Lưu kho · KV-BAI, Nâng hạ · KV-BLOCK.", first.Content);
        Assert.Equal($"area-suspended:{cang.AreaId:N}:2:{hd1:N}", first.Key);
        Assert.Equal(3, repository.Saved.Count);
    }

    [Fact]
    public async Task Notice_goes_to_the_sales_manager_when_the_owner_left_and_is_skipped_without_one()
    {
        var manager = Guid.NewGuid();
        var (hd1, hd2) = (Guid.NewGuid(), Guid.NewGuid());
        repository.ContractItems.AddRange([
            new(hd1, "HD-000001", Guid.NewGuid(), false, manager, "Lưu kho", "KV-KHO"),
            new(hd2, "HD-000002", Guid.NewGuid(), false, null, "Lưu kho", "KV-KHO"),
        ]);

        await Service().ChangeStatusAsync(actor, null, "KV-KHO", Suspend(), default);

        var notice = Assert.Single(repository.ContractNotices);
        Assert.Equal((manager, hd1), (notice.Recipient, notice.Record));
    }

    [Fact]
    public async Task Suspension_without_affected_contracts_or_sales_managers_sends_nothing()
    {
        await Service().ChangeStatusAsync(actor, null, "KV-KHO", Suspend(), default);

        Assert.Empty(repository.Notifications);
        Assert.Single(repository.Saved);
    }

    [Fact]
    public async Task Reopening_tells_the_contract_owners_and_every_sales_manager_about_this_area_only()
    {
        var owner = Guid.NewGuid();
        var contract = Guid.NewGuid();
        var manager = new AreaUserRecord(Guid.NewGuid(), "TP Kinh doanh", "tp.kd", UserRole.SalesManager, UserStatus.Active);
        repository.Users.Add(manager);
        repository.ContractItems.Add(new(contract, "HD-000001", owner, true, null, "Lưu kho", "KV-KHO"));
        kho.Status = ActiveStatus.Suspended;

        await Service().ChangeStatusAsync(actor, null, "KV-KHO", new ChangeAreaStatusDto { Status = ActiveStatus.Active, Reason = "Xong bảo trì", RowVersion = 1 }, default);

        Assert.Equal(new[] { kho.AreaId }, repository.QueriedAreas);
        var toOwner = Assert.Single(repository.ContractNotices);
        Assert.Equal((owner, contract), (toOwner.Recipient, toOwner.Record));
        Assert.StartsWith("Khu vực KV-KHO - KV-KHO đã mở lại hoạt động từ", toOwner.Content);
        Assert.Equal($"area-reopened:{kho.AreaId:N}:2:{contract:N}", toOwner.Key);
        var toManager = Assert.Single(repository.Notifications, n => n.Type == RecordType.Area);
        Assert.Equal((manager.UserId, kho.AreaId), (toManager.Recipient, toManager.Record));
        Assert.Contains("Lý do: Xong bảo trì. 1 hợp đồng có hạng mục tại khu vực.", toManager.Content);
    }

    [Fact]
    public async Task Every_active_sales_manager_hears_of_a_suspension_even_without_contracts()
    {
        var manager = new AreaUserRecord(Guid.NewGuid(), "TP Kinh doanh", "tp.kd", UserRole.SalesManager, UserStatus.Active);
        repository.Users.AddRange([manager, new(Guid.NewGuid(), "TP nghỉ", "tp.nghi", UserRole.SalesManager, UserStatus.Disabled)]);

        await Service().ChangeStatusAsync(actor, null, "KV-KHO", Suspend(), default);

        var notice = Assert.Single(repository.Notifications);
        Assert.Equal((manager.UserId, RecordType.Area, kho.AreaId), (notice.Recipient, notice.Type, notice.Record));
        Assert.StartsWith("Khu vực KV-KHO - KV-KHO đã tạm ngưng từ", notice.Content);
        Assert.Equal(NotificationKinds.AreaStatusChanged, NotificationKinds.Of(notice.Content));
    }

    [Fact]
    public async Task Failed_notice_write_reports_E1_and_nothing_is_saved()
    {
        repository.ContractItems.Add(new(Guid.NewGuid(), "HD-000001", Guid.NewGuid(), true, null, "Lưu kho", "KV-KHO"));
        repository.SaveFailure = new InvalidOperationException("db down");

        var error = await Fails(() => Service().ChangeStatusAsync(actor, null, "KV-KHO", Suspend(), default), "NOTIFICATION_FAILED", 503);

        Assert.Contains("Việc tạm ngưng chưa được lưu", (string)error.Details!.GetType().GetProperty("message")!.GetValue(error.Details)!);
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task Missing_area_is_not_found()
    {
        await Fails(() => Service().GetByIdOrCodeAsync(actor, "KV-NONE", default), "NOT_FOUND", 404);
        await Fails(() => Service().SetServicesAsync(actor, null, "KV-NONE", new SetServicesDto(), default), "NOT_FOUND", 404);
    }

    [Fact]
    public async Task Dashboard_counts_status_levels_and_returns_the_incomplete_areas_for_A3()
    {
        cang.AreaM2 = 0;
        block.Capacity = 0;
        bai.Status = ActiveStatus.Suspended;
        block.RowVersion = 4;

        var dashboard = await Service().GetDashboardAsync(actor, default);

        Assert.Equal((4, 3, 1), (dashboard.TotalAreas, dashboard.ActiveCount, dashboard.SuspendedCount));
        Assert.Equal((2, 2, 1, 1), (dashboard.IncompleteCount, dashboard.Level1Count, dashboard.Level2Count, dashboard.Level3Count));
        Assert.Equal(new[] { "KV-BLOCK", "KV-CANG" }, dashboard.IncompleteAreas.Select(a => a.AreaCode).ToArray());
        Assert.Equal("KV-BLOCK", dashboard.RecentAreas[0].AreaCode);
    }

    [Fact]
    public async Task Dashboard_returns_unassigned_active_and_suspended_details_for_A4()
    {
        cang.AreaAssignments.Add(new AreaAssignment
        {
            AssignmentId = Guid.NewGuid(), AreaId = cang.AreaId, UserId = repository.User.UserId,
            FromDate = DateTime.UtcNow.AddDays(-1),
        });
        bai.Status = ActiveStatus.Suspended;
        repository.History =
        [
            new("AREA_STATUS_CHANGED", new DateTime(2026, 11, 16, 2, 30, 0, DateTimeKind.Utc), "Active", "Suspended",
                "Bảo trì cầu cảng", "Trưởng phòng KT", UserRole.OperationsManager),
        ];

        var dashboard = await Service().GetDashboardAsync(actor, default);

        Assert.Equal(new[] { "KV-BLOCK", "KV-KHO" }, dashboard.UnassignedAreas.Select(a => a.AreaCode).ToArray());
        var suspended = Assert.Single(dashboard.SuspendedAreas);
        Assert.Equal(("KV-BAI", "Bảo trì cầu cảng", "Trưởng phòng KT", "2026-11-16T02:30:00Z"),
            (suspended.Area.AreaCode, suspended.Reason, suspended.ChangedBy, suspended.ChangedAt));
    }

    [Fact]
    public async Task Dashboard_gives_a_sub_area_the_reason_of_the_suspended_parent()
    {
        bai.Status = block.Status = ActiveStatus.Suspended;
        repository.HistoryByArea = id => id == bai.AreaId
            ? [new("AREA_STATUS_CHANGED", new DateTime(2026, 11, 16, 2, 30, 0, DateTimeKind.Utc), "Active", "Suspended", "Bảo trì cầu cảng", null, null)]
            : [];

        var dashboard = await Service().GetDashboardAsync(actor, default);

        Assert.Equal(new[] { "Bảo trì cầu cảng", "Bảo trì cầu cảng" }, dashboard.SuspendedAreas.Select(a => a.Reason).ToArray());
    }

    [Fact]
    public async Task Assigning_someone_already_assigned_is_rejected()
    {
        repository.OpenAssignment = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = kho.AreaId, UserId = repository.User.UserId };

        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { UserId = repository.User.UserId }, default), "ALREADY_ASSIGNED", 400);
        Assert.Empty(repository.Saved);
    }

    // Error details as the API serializes them (camelCase, see the error middleware).
    private static JsonElement Details(BusinessException error) => JsonSerializer.SerializeToElement(error.Details, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public async Task Duplicate_errors_name_the_existing_area_and_its_parent_for_the_form()
    {
        var code = Details(await Fails(() => Service().CreateAreaAsync(actor, null, Draft("KV-BAI"), default), "DUPLICATE_CODE", 400));
        Assert.Equal(("KV-BAI", "KV-BAI"), (code.GetProperty("existing").GetProperty("code").GetString(), code.GetProperty("existing").GetProperty("name").GetString()));

        var draft = Draft("KV-NEW", cang.AreaId);
        draft.AreaName = "kv-bai";
        var name = Details(await Fails(() => Service().CreateAreaAsync(actor, null, draft, default), "DUPLICATE_NAME", 400));
        Assert.Equal(("KV-BAI", "KV-CANG"), (name.GetProperty("existing").GetProperty("code").GetString(), name.GetProperty("parent").GetProperty("code").GetString()));
    }

    [Theory]
    [InlineData("KV-CANG", "KV-CANG", "SELF")]
    [InlineData("KV-CANG", "KV-BLOCK", "DESCENDANT")]
    [InlineData("KV-KHO", "KV-BLOCK", "MAX_LEVEL")]
    [InlineData("KV-CANG", "KV-KHO", "SUBTREE_TOO_DEEP")]
    [InlineData("KV-KHO", "KV-KHONG-CO", "NOT_FOUND")]
    public async Task Change_parent_reports_why_the_parent_is_rejected(string area, string parentCode, string reason)
    {
        var error = await Fails(() => Service().ChangeParentAsync(actor, null, area, new ChangeAreaParentDto { NewParentCode = parentCode }, default), "INVALID_PARENT", 400);

        Assert.Equal(reason, Details(error).GetProperty("reason").GetString());
        Assert.Empty(repository.Saved);
        Assert.Null(kho.ParentAreaId);
    }

    [Fact]
    public async Task Change_parent_rejects_a_name_already_used_under_the_new_parent()
    {
        kho.AreaName = "KV-BAI";

        await Fails(() => Service().ChangeParentAsync(actor, null, "KV-KHO", new ChangeAreaParentDto { NewParentCode = "KV-CANG" }, default), "DUPLICATE_NAME", 400);
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task Conflict_carries_the_stored_record_and_who_changed_it_last()
    {
        kho.RowVersion = 3;
        repository.History = [new("AREA_UPDATED", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc), null, null, "Sửa", "An", UserRole.OperationsStaff)];

        var error = await Fails(() => Service().UpdateAreaAsync(actor, null, "KV-KHO", new UpdateAreaDto
        {
            AreaName = "Kho", AreaType = "KHO_CFS", AreaM2 = 1, Capacity = 1, RowVersion = 2,
        }, default), "CONFLICT", 409);

        var details = Details(error);
        Assert.Equal((3, "An", "2026-11-02T00:00:00Z"), (details.GetProperty("latest").GetProperty("rowVersion").GetInt32(),
            details.GetProperty("updatedBy").GetString(), details.GetProperty("updatedAt").GetString()));
    }

    [Fact]
    public async Task Status_change_needs_a_reason_a_different_status_and_an_active_parent_to_reopen()
    {
        await Fails(() => Service().ChangeStatusAsync(actor, null, "KV-KHO", new ChangeAreaStatusDto { Status = ActiveStatus.Suspended, Reason = " " }, default), "VALIDATION", 400);
        await Fails(() => Service().ChangeStatusAsync(actor, null, "KV-KHO", new ChangeAreaStatusDto { Status = ActiveStatus.Active, Reason = "x" }, default), "SAME_STATUS", 400);

        cang.Status = ActiveStatus.Suspended;
        block.Status = ActiveStatus.Suspended;
        var error = await Fails(() => Service().ChangeStatusAsync(actor, null, "KV-BLOCK", new ChangeAreaStatusDto { Status = ActiveStatus.Active, Reason = "Mở lại" }, default), "PARENT_SUSPENDED", 400);
        Assert.Equal("KV-CANG", Details(error).GetProperty("parent").GetProperty("code").GetString());
        Assert.Empty(repository.Saved);
        Assert.Equal((1, ActiveStatus.Suspended), (block.RowVersion, block.Status));
    }

    [Fact]
    public async Task Create_accepts_the_parent_by_code_and_rejects_an_unknown_one()
    {
        var created = await Service().CreateAreaAsync(actor, null, new CreateAreaDto
        {
            AreaCode = "KV-KHO-A", AreaName = "Kho A", AreaType = "KHO_CFS", ParentCode = " kv-kho ", AreaM2 = 1, Capacity = 1,
        }, default);
        Assert.Equal((kho.AreaId, 2, "/KV-KHO/KV-KHO-A"), (created.ParentAreaId!.Value, created.Level, created.HierarchyPath));

        var error = await Fails(() => Service().CreateAreaAsync(actor, null, new CreateAreaDto
        {
            AreaCode = "KV-X", AreaName = "X", AreaType = "CANG", ParentCode = "KV-KHONG-CO", AreaM2 = 1, Capacity = 1,
        }, default), "INVALID_PARENT", 400);
        Assert.Equal("NOT_FOUND", Details(error).GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Update_requires_a_reason_and_records_it()
    {
        var dto = new UpdateAreaDto { AreaName = "Kho tổng", AreaType = "KHO_CFS", AreaM2 = 1, Capacity = 1, RowVersion = 1 };
        await Fails(() => Service().UpdateAreaAsync(actor, null, "KV-KHO", dto, default), "VALIDATION", 400);
        Assert.Empty(repository.Saved);

        dto.Reason = " Đo đạc lại ranh giới ";
        await Service().UpdateAreaAsync(actor, null, "KV-KHO", dto, default);

        Assert.Equal(("AREA_UPDATED", "Đo đạc lại ranh giới"), (repository.Saved[0]!.Action, repository.Saved[0]!.Note));
    }

    [Fact]
    public async Task Created_info_comes_from_the_create_row_and_reason_only_from_status_and_update_rows()
    {
        repository.History =
        [
            new("AREA_CREATED", new DateTime(2026, 11, 1, 1, 0, 0, DateTimeKind.Utc), null, "Active", "Tạo mới khu vực KV-KHO", "An", UserRole.OperationsManager),
            new("AREA_UPDATED", new DateTime(2026, 11, 2, 1, 0, 0, DateTimeKind.Utc), null, null, "Đo đạc lại", "An", UserRole.OperationsManager),
            new("AREA_STATUS_CHANGED", new DateTime(2026, 11, 3, 1, 0, 0, DateTimeKind.Utc), "Active", "Suspended", "Bảo trì", "An", UserRole.OperationsManager),
            new("AREA_STAFF_ASSIGNED", new DateTime(2026, 11, 4, 1, 0, 0, DateTimeKind.Utc), null, null, "Phân công nhân sự: B", "An", UserRole.OperationsManager),
        ];

        var area = await Service().GetByIdOrCodeAsync(actor, "KV-KHO", default);

        Assert.Equal(("2026-11-01T01:00:00Z", "An", "Trưởng phòng Khai thác"), (area.CreatedAt, area.CreatedBy, area.CreatedByTitle));
        Assert.Equal(new string?[] { null, "Đo đạc lại", "Bảo trì", null }, area.History.Select(h => h.Reason));
        Assert.Equal("Tạo mới khu vực KV-KHO", area.History[0].Detail);

        repository.History = [];
        var seeded = await Service().GetByIdOrCodeAsync(actor, "KV-KHO", default);
        Assert.Null(seeded.CreatedAt);
        Assert.Null(seeded.CreatedBy);
    }

    [Fact]
    public async Task History_is_empty_without_audit_rows_and_never_invents_an_actor()
    {
        Assert.Empty((await Service().GetByIdOrCodeAsync(actor, "KV-KHO", default)).History);

        repository.History =
        [
            new("AREA_UPDATED", DateTime.UtcNow, null, null, null, null, null),
            new("AREA_UPDATED", DateTime.UtcNow, null, null, null, "Kế toán A", UserRole.Accountant),
        ];
        var history = (await Service().GetByIdOrCodeAsync(actor, "KV-KHO", default)).History;

        Assert.Equal(("Không xác định", ""), (history[0].By, history[0].ByTitle));
        Assert.Equal(("Kế toán A", "Nhân viên Kế toán"), (history[1].By, history[1].ByTitle));
    }

    [Fact]
    public async Task Assign_rejects_an_unknown_inactive_or_non_operations_account_instead_of_picking_another()
    {
        var sales = new AreaUserRecord(Guid.NewGuid(), "NV Kinh doanh", "nv.kd", UserRole.SalesStaff, UserStatus.Active);
        var locked = new AreaUserRecord(Guid.NewGuid(), "NV khóa", "nv.khoa", UserRole.OperationsStaff, UserStatus.Disabled);
        var manager = new AreaUserRecord(Guid.NewGuid(), "TP Khai thác", "tp.kt", UserRole.OperationsManager, UserStatus.Active);
        repository.Users.AddRange([sales, locked, manager]);

        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { StaffCode = "NV-KHONG-CO" }, default), "NOT_FOUND", 404);
        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { StaffCode = "nv.khoa" }, default), "NOT_FOUND", 404);
        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { UserId = sales.UserId }, default), "VALIDATION", 400);
        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { UserId = manager.UserId }, default), "VALIDATION", 400);
        await Fails(() => Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto(), default), "VALIDATION", 400);
        Assert.Empty(repository.Saved);

        var assigned = await Service().AssignStaffAsync(actor, null, "KV-KHO", new AssignStaffDto { StaffCode = " nv.kt " }, default);
        Assert.Equal((repository.User.UserId, "nv.kt"), (assigned.UserId, assigned.Username));
        Assert.Equal("AREA_STAFF_ASSIGNED", Assert.Single(repository.Saved)!.Action);
    }

    [Fact]
    public async Task Staff_catalog_lists_only_active_operations_staff()
    {
        repository.Users.Add(new(Guid.NewGuid(), "NV Kinh doanh", "nv.kd", UserRole.SalesStaff, UserStatus.Active));
        repository.Users.Add(new(Guid.NewGuid(), "TP Khai thác", "tp.kt", UserRole.OperationsManager, UserStatus.Active));

        var staff = (await Service().GetOperationCatalogsAsync(default)).Staff;

        Assert.Equal("nv.kt", Assert.Single(staff).StaffCode);
    }

    [Fact]
    public async Task End_requires_a_reason_and_an_open_assignment_of_the_same_area()
    {
        var onKho = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = kho.AreaId, UserId = repository.User.UserId };
        var ended = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = kho.AreaId, UserId = repository.User.UserId, ToDate = DateTime.UtcNow.AddDays(-1) };
        repository.Assignments.AddRange([onKho, ended]);
        var reason = new EndStaffDto { Reason = "Điều chuyển" };

        await Fails(() => Service().EndStaffAsync(actor, null, "KV-KHO", onKho.AssignmentId.ToString(), new EndStaffDto { Reason = " " }, default), "VALIDATION", 400);
        await Fails(() => Service().EndStaffAsync(actor, null, "KV-CANG", onKho.AssignmentId.ToString(), reason, default), "NOT_FOUND", 404);
        await Fails(() => Service().EndStaffAsync(actor, null, "KV-KHO", ended.AssignmentId.ToString(), reason, default), "NOT_FOUND", 404);
        await Fails(() => Service().EndStaffAsync(actor, null, "KV-NONE", onKho.AssignmentId.ToString(), reason, default), "NOT_FOUND", 404);
        Assert.Empty(repository.Saved);
        Assert.Null(onKho.ToDate);

        await Service().EndStaffAsync(actor, null, "KV-KHO", "nv.kt", reason, default);

        Assert.NotNull(onKho.ToDate);
        var audit = Assert.Single(repository.Saved)!;
        Assert.Equal((kho.AreaId, "AREA_STAFF_ENDED", "Kết thúc phân công Nhân viên KT (nv.kt). Lý do: Điều chuyển"), (audit.AreaId, audit.Action, audit.Note));
    }

    [Fact]
    public async Task Ending_an_assignment_that_has_not_started_cancels_it()
    {
        var future = new AreaAssignment { AssignmentId = Guid.NewGuid(), AreaId = kho.AreaId, UserId = repository.User.UserId, FromDate = DateTime.UtcNow.AddDays(3) };
        repository.Assignments.Add(future);

        await Service().EndStaffAsync(actor, null, "KV-KHO", future.AssignmentId.ToString(), new EndStaffDto { Reason = "Đổi kế hoạch" }, default);

        Assert.DoesNotContain(future, repository.Assignments);
        Assert.Null(future.ToDate);
        var audit = Assert.Single(repository.Saved)!;
        Assert.Equal("AREA_STAFF_ENDED", audit.Action);
        Assert.StartsWith("Hủy phân công Nhân viên KT (nv.kt)", audit.Note);
        Assert.EndsWith("Lý do: Đổi kế hoạch", audit.Note);
    }

    [Fact]
    public async Task Code_change_renames_the_branch_paths_unless_the_area_is_referenced_or_the_code_is_taken()
    {
        UpdateAreaDto Edit(string code) => new() { AreaCode = code, AreaName = "KV-BAI", AreaType = "BAI_CY", AreaM2 = 1, Capacity = 1, Reason = "Chuẩn hóa mã" };

        repository.References = new(1, 0, 2);
        var locked = await Fails(() => Service().UpdateAreaAsync(actor, null, "KV-BAI", Edit("KV-BAI-01"), default), "CODE_LOCKED", 409);
        Assert.Equal((1, 2), (Details(locked).GetProperty("references").GetProperty("priceLists").GetInt32(),
            Details(locked).GetProperty("references").GetProperty("outputPeriods").GetInt32()));

        repository.References = new(0, 0, 0);
        await Fails(() => Service().UpdateAreaAsync(actor, null, "KV-BAI", Edit("kv-kho"), default), "DUPLICATE_CODE", 400);
        Assert.Empty(repository.Saved);

        var renamed = await Service().UpdateAreaAsync(actor, null, "KV-BAI", Edit("kv-bai-01"), default);

        Assert.Equal(("KV-BAI-01", "/KV-CANG/KV-BAI-01"), (renamed.AreaCode, renamed.HierarchyPath));
        Assert.Equal(("/KV-CANG/KV-BAI-01/KV-BLOCK", 2), (block.HierarchyPath, block.RowVersion));
        Assert.Equal("Chuẩn hóa mã", Assert.Single(repository.Saved)!.Note);
    }

    [Fact]
    public async Task Set_services_rejects_names_or_ids_outside_the_catalog_without_saving()
    {
        var lift = new Service { ServiceId = Guid.NewGuid(), ServiceName = "Nâng hạ container" };
        var storage = new Service { ServiceId = Guid.NewGuid(), ServiceName = "Lưu bãi" };
        repository.Catalog.AddRange([lift, storage]);

        var error = await Fails(() => Service().SetServicesAsync(actor, null, "KV-KHO",
            new SetServicesDto { ServiceNames = ["Nâng hạ cont"] }, default), "VALIDATION", 400);
        await Fails(() => Service().SetServicesAsync(actor, null, "KV-KHO",
            new SetServicesDto { ServiceIds = [Guid.NewGuid()] }, default), "VALIDATION", 400);
        Assert.Empty(repository.Saved);
        Assert.Empty(repository.Replaced);

        await Service().SetServicesAsync(actor, null, "KV-KHO", new SetServicesDto { ServiceIds = [storage.ServiceId], ServiceNames = ["nâng hạ CONTAINER"] }, default);

        Assert.Equal(new[] { storage.ServiceId, lift.ServiceId }.Order(), Assert.Single(repository.Replaced).Order());
        Assert.Equal("AREA_SERVICES_UPDATED", Assert.Single(repository.Saved)!.Action);
    }

    [Fact]
    public async Task History_maps_legacy_actions_and_counts_versions()
    {
        repository.History =
        [
            new("CREATE", new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), null, "Active", null, "An", UserRole.OperationsStaff),
            new("AREA_STATUS_CHANGED", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc), "Active", "Suspended", "Bảo trì", null, null),
        ];

        var history = (await Service().GetByIdOrCodeAsync(actor, "KV-KHO", default)).History;

        Assert.Equal(("create", "Tạo mới khu vực", "An", "Nhân viên Khai thác", 1), (history[0].Kind, history[0].Action, history[0].By, history[0].ByTitle, history[0].Version));
        Assert.Equal(("status", "Tạm ngưng khu vực", 2, "Bảo trì"), (history[1].Kind, history[1].Action, history[1].Version, history[1].Reason));
    }

    private Actor Staff() => new(repository.User.UserId, "OperationsStaff", Guid.NewGuid(), "Nhân viên KT");

    [Fact]
    public async Task Operations_staff_see_only_their_assigned_areas_and_the_sub_areas_below()
    {
        repository.Assigned.Add(bai.AreaId);
        var staff = Staff();

        var tree = await Service().GetAreaTreeAsync(staff, default);
        var root = Assert.Single(tree);
        Assert.Equal(("KV-BAI", "KV-BLOCK"), (root.AreaCode, Assert.Single(root.Children).AreaCode));

        await Service().SearchAreasAsync(staff, new AreaFilterQuery(), default);
        Assert.Equal(new[] { bai.AreaId, block.AreaId }.Order(), repository.LastSearch!.AreaIds!.Order());

        Assert.Equal("KV-BLOCK", (await Service().GetByIdOrCodeAsync(staff, "KV-BLOCK", default)).AreaCode);
        await Fails(() => Service().GetByIdOrCodeAsync(staff, "KV-KHO", default), "NOT_FOUND", 404);
        await Fails(() => Service().UpdateAreaAsync(staff, null, "KV-KHO", new UpdateAreaDto
        {
            AreaName = "Kho", AreaType = "KHO_CFS", AreaM2 = 1, Capacity = 1, Reason = "Sửa",
        }, default), "NOT_FOUND", 404);
        Assert.Equal(1, (await Service().GetDashboardAsync(staff, default)).Level2Count);
    }

    [Fact]
    public async Task Other_roles_and_unassigned_staff_get_every_area_or_none()
    {
        Assert.Equal(2, (await Service().GetAreaTreeAsync(actor, default)).Count);
        await Service().SearchAreasAsync(actor, new AreaFilterQuery(), default);
        Assert.Null(repository.LastSearch!.AreaIds);

        Assert.Empty(await Service().GetAreaTreeAsync(Staff(), default));
    }

    private sealed class PriceSource(params PriceListView[] lists) : IAreaPriceListSource
    {
        public Task<IReadOnlyList<PriceListView>> ViewableAsync(Actor actor, CancellationToken ct) => Task.FromResult<IReadOnlyList<PriceListView>>(lists);
        public Task<PriceListView?> NotifiedAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult<PriceListView?>(null);
    }

    private static PriceListView Price(string code, PriceListStatus status, int fromMonth, string customer, params PriceListLineView[] lines) =>
        new(Guid.NewGuid(), code, "HD-1", "Hợp đồng " + code, default, default, "KH-" + customer, customer, 1, status,
            new DateOnly(2026, fromMonth, 1), new DateOnly(2026, 12, 31), "", default, lines, 1, default, null, Guid.NewGuid(), null, null);

    private PriceListLineView Line(Area area, string service, decimal price) =>
        new(Guid.NewGuid(), service, area.AreaId, area.AreaName, "TEU", price, 0);

    private AreasService PriceService() => new(repository, TimeProvider.System, contracts: linked, prices: new PriceSource(
        Price("BG-OLD", PriceListStatus.Expired, 1, "An Phát", Line(bai, "Nâng hạ", 100)),
        Price("BG-NEW", PriceListStatus.Approved, 9, "Bình Minh", Line(bai, "Lưu bãi", 300)),
        Price("BG-LIVE", PriceListStatus.Effective, 5, "An Phát", Line(bai, "Nâng hạ", 200), Line(bai, "Lưu bãi", 250), Line(kho, "Nâng hạ", 999))));

    [Fact]
    public async Task Area_price_lines_list_each_line_of_the_area_with_active_first_then_newest()
    {
        var rows = await PriceService().GetPriceListsAsync(actor, "KV-BAI", new AreaPriceListQuery(), default);

        Assert.Equal(["BG-LIVE", "BG-LIVE", "BG-NEW", "BG-OLD"], rows.Select(r => r.Code));
        Assert.Equal(["active", "active", "approved", "expired"], rows.Select(r => r.Status));
        var first = rows[0];
        Assert.Equal(("Hợp đồng BG-LIVE", "An Phát", "Lưu bãi", 250m, "TEU", "2026-05-01", "2026-12-31"),
            (first.Contract, first.Customer, first.Services, first.UnitPrice, first.Unit, first.From, first.To));
    }

    [Theory]
    [InlineData("kh-an", null, null, 3)]
    [InlineData("bình", null, null, 1)]
    [InlineData(null, "nâng", null, 2)]
    [InlineData(null, null, "Active", 2)]
    [InlineData(null, null, "approved", 1)]
    public async Task Area_price_lines_filter_by_customer_service_and_status(string? customer, string? service, string? status, int expected)
    {
        var rows = await PriceService().GetPriceListsAsync(actor, "KV-BAI", new AreaPriceListQuery(customer, service, status), default);

        Assert.Equal(expected, rows.Count);
    }

    [Fact]
    public async Task Area_price_lines_include_service_prices_of_contracts_performing_the_service_there()
    {
        Linked("HD-1", 30);
        var everywhere = new PriceListLineView(Guid.NewGuid(), "Lưu bãi", null, null, "TEU", 300, 0);
        var service = new AreasService(repository, TimeProvider.System, contracts: linked, prices: new PriceSource(
            Price("BG-ALL", PriceListStatus.Effective, 5, "An Phát", everywhere, everywhere with { ServiceName = "Nâng hạ" })));

        Assert.Equal("Lưu bãi", Assert.Single(await service.GetPriceListsAsync(actor, "KV-BAI", new AreaPriceListQuery(), default)).Services);
    }

    [Fact]
    public async Task Area_price_lines_reject_an_unknown_status() =>
        await Fails(() => PriceService().GetPriceListsAsync(actor, "KV-BAI", new AreaPriceListQuery(Status: "nope"), default), "VALIDATION", 422);

    private sealed class FakeContracts : IAreaContractSource
    {
        public readonly List<AreaLinkedContract> Rows = [];
        public IReadOnlyCollection<Guid> Queried = [];
        public Task<IReadOnlyList<AreaLinkedContract>> LinkedAsync(Actor actor, IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
        {
            Queried = areaIds;
            return Task.FromResult<IReadOnlyList<AreaLinkedContract>>(Rows);
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 15, 5, 0, 0, TimeSpan.Zero);
    }

    private static readonly DateOnly Today = new(2026, 11, 15);
    private readonly FakeContracts linked = new();
    private readonly Actor sales = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV KD");

    private void Linked(string code, int endsIn, string status = "Active", string renewal = "none", bool inScope = true, int startedAgo = 100) =>
        linked.Rows.Add(new AreaLinkedContract(code, "Kho bãi", status, "KH-1", "Hãng tàu " + code, "0312345678", "NV KD",
            Today.AddDays(-startedAgo), Today.AddDays(endsIn), renewal, inScope, [new("Lưu bãi", "KV-BAI")]));

    private Task<AreaContractsDto> Contracts(Actor viewer, AreaContractQuery? query = null) =>
        new AreasService(repository, new FixedClock(), contracts: linked).GetContractsAsync(viewer, "KV-BAI", query ?? new(), default);

    [Fact]
    public async Task Area_contracts_count_warnings_and_hide_everything_but_counts_outside_the_scope()
    {
        Linked("TODAY", 0);
        Linked("DAY-30", 30, renewal: "appendix-in-progress");
        Linked("DAY-31", 31);
        Linked("DRAFT", 5, status: "Draft");
        Linked("OTHER", 5, inScope: false);
        Linked("OTHER-LATER", 90, inScope: false);
        Linked("OTHER-DRAFT", 5, status: "Draft", inScope: false);

        var result = await Contracts(sales);

        Assert.Equal(new AreaContractSummaryDto(3, 2, 1, 2, 1), result.Summary);
        Assert.Equal(["TODAY", "DAY-30", "DAY-31", "DRAFT"], result.Items.Select(c => c.Code));
        Assert.Equal([0, 30, null, null], result.Items.Select(c => c.DaysRemaining));
        Assert.Equal([true, false, false, false], result.Items.Select(c => c.NeedsCoordination));
        Assert.Equal(["none", "appendix-in-progress", "none", null], result.Items.Select(c => c.RenewalStatus));
        Assert.Equal(("full", "active", "0312345678", "KH-1"), (result.Level, result.Items[0].Status, result.Items[0].TaxCode, result.Items[0].CustomerCode));
    }

    [Fact]
    public async Task Area_contracts_order_other_statuses_by_latest_start()
    {
        Linked("OLD", 200, status: "Expired", startedAgo: 300);
        Linked("NEW", 100, status: "Draft", startedAgo: 1);
        Linked("ACTIVE", 100);

        Assert.Equal(["ACTIVE", "NEW", "OLD"], (await Contracts(sales)).Items.Select(c => c.Code));
    }

    [Theory]
    [InlineData("OperationsManager")]
    [InlineData("OperationsStaff")]
    public async Task Operations_users_get_active_contracts_with_limited_fields(string role)
    {
        var viewer = new Actor(repository.User.UserId, role, Guid.NewGuid(), "KT");
        repository.Assigned.Add(bai.AreaId);
        Linked("ACTIVE", 5, inScope: false);
        Linked("DRAFT", 5, status: "Draft", inScope: false);

        var result = await Contracts(viewer);

        var row = Assert.Single(result.Items);
        Assert.Equal(("ACTIVE", null, null, null), (row.Code, row.TaxCode, row.CustomerCode, row.ContractType));
        Assert.Equal("limited", result.Level);
        Assert.Equal(new AreaContractSummaryDto(1, 1, 1, null, null), result.Summary);
        Assert.Empty((await Contracts(viewer, new(Q: "0312345678"))).Items);
    }

    [Theory]
    [InlineData("hãng tàu a", null, null, null, false, "A")]
    [InlineData("0312345678", null, null, null, false, "A,B,C")]
    [InlineData(null, "draft", null, null, false, "C")]
    [InlineData(null, null, "Vận chuyển", null, false, "")]
    [InlineData(null, null, null, "none", false, "A")]
    [InlineData(null, null, null, null, true, "A,B")]
    public async Task Area_contracts_filter_rows_but_not_the_summary(string? q, string? status, string? type, string? renewal, bool expiringOnly, string expected)
    {
        Linked("A", 1);
        Linked("B", 2, renewal: "renewed");
        Linked("C", 3, status: "Draft");

        var result = await Contracts(sales, new(Q: q, Status: status, ContractType: type, RenewalStatus: renewal, ExpiringOnly: expiringOnly));

        Assert.Equal(expected, string.Join(",", result.Items.Select(c => c.Code)));
        Assert.Equal(result.Items.Count, result.Total);
        Assert.Equal(2, result.Summary.Active);
    }

    [Fact]
    public async Task Area_contracts_are_paged()
    {
        for (var i = 1; i <= 12; i++) Linked($"HD-{i:00}", i);

        var result = await Contracts(sales, new(Page: 2));

        Assert.Equal((12, 2, 10), (result.Total, result.Page, result.Size));
        Assert.Equal(["HD-11", "HD-12"], result.Items.Select(c => c.Code));
        await Fails(() => Contracts(sales, new(Size: 15)), "VALIDATION", 422);
        await Fails(() => Contracts(sales, new(Page: 0)), "VALIDATION", 422);
        await Fails(() => Contracts(sales, new(RenewalStatus: "x")), "VALIDATION", 422);
    }

    [Fact]
    public async Task Area_contracts_include_sub_areas_only_on_request_and_within_the_assignment()
    {
        await Contracts(sales);
        Assert.Equal([bai.AreaId], linked.Queried);
        await Contracts(sales, new(IncludeChildren: true));
        Assert.Equal([bai.AreaId, block.AreaId], linked.Queried);
    }

    [Fact]
    public async Task Area_contracts_reject_unknown_unassigned_and_unauthorised_requests()
    {
        await Fails(() => Contracts(new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "KT")), "FORBIDDEN", 403);
        await Fails(() => Contracts(new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "KT")), "NOT_FOUND", 404);
        await Fails(() => new AreasService(repository, new FixedClock(), contracts: linked).GetContractsAsync(sales, "NOPE", new(), default), "NOT_FOUND", 404);
    }

    [Fact]
    public async Task Update_records_only_the_changed_fields_with_old_and_new_values()
    {
        var dto = new UpdateAreaDto { AreaName = "Kho tổng", AreaType = "CANG", AreaM2 = 120, Capacity = 10, RowVersion = 1, Reason = "Đo lại" };
        await Service().UpdateAreaAsync(actor, null, "KV-KHO", dto, default);

        var audit = Assert.Single(repository.Saved)!;
        Assert.Equal("""{"areaName":"KV-KHO","areaM2":"100"}""", audit.ValueBefore);
        Assert.Equal("""{"areaName":"Kho tổng","areaM2":"120"}""", audit.ValueAfter);
    }

    private static DateTime At(int day, int hour = 3) => new(2026, 11, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task History_lists_newest_first_with_field_changes_and_marks_rows_without_old_values()
    {
        var an = Guid.NewGuid();
        repository.History =
        [
            new("AREA_CREATED", At(1), null, null, null, "An", UserRole.OperationsManager, an, "nv01"),
            new("AREA_UPDATED", At(2), null, null, "Cũ", "An", UserRole.OperationsManager, an, "nv01"),
            new("AREA_UPDATED", At(3), null, null, "Đo lại", "An", UserRole.OperationsManager, an, "nv01",
                """{"areaM2":"100"}""", """{"areaM2":"120"}"""),
            new("AREA_HISTORY_EXPORTED", At(4), null, null, "Xuất", "An", UserRole.OperationsManager, an, "nv01"),
        ];

        var page = await Service().GetHistoryAsync(actor, "KV-KHO", new(), default);

        Assert.Equal(3, page.Total);
        Assert.Equal(["update", "update", "create"], page.Items.Select(i => i.Action));
        var change = Assert.Single(page.Items[0].Changes);
        Assert.Equal(("Diện tích (m²)", "100", "120"), (change.Label, change.Before, change.After));
        Assert.Equal(("nv01", "Đo lại"), (page.Items[0].ActorCode, page.Items[0].Reason));
        Assert.True(page.Items[1].BeforeMissing);
        Assert.Equal(an, Assert.Single(page.Actors).Id);
    }

    [Fact]
    public async Task History_includes_parent_suspensions_and_moves_that_reached_the_area()
    {
        block.ParentAreaId = kho.AreaId;
        repository.HistoryByArea = id =>
            id == block.AreaId
            ? [new("AREA_CREATED", At(2), null, null, null, "An", UserRole.OperationsManager),
                new("AREA_STATUS_CHANGED", At(3), "Active", "Suspended", "Bảo trì", "An", UserRole.OperationsManager,
                    ValueAfter: """{"inheritedFrom":"KV-BAI"}"""),
                new("AREA_PARENT_CHANGED", At(5), null, null, null, "An", UserRole.OperationsManager,
                    ValueBefore: """{"hierarchyPath":"/KV-CANG/KV-BAI/KV-BLOCK"}""",
                    ValueAfter: """{"hierarchyPath":"/KV-KHO/KV-BLOCK","inheritedFrom":"KV-CANG"}""")]
            : id == kho.AreaId ? [new("AREA_STATUS_CHANGED", At(1), "Active", "Suspended", "Chưa thuộc khu vực", "An", UserRole.OperationsManager)]
            : [];

        var items = (await Service().GetHistoryAsync(actor, "KV-BLOCK", new(), default)).Items;

        Assert.Equal([("parent", "KV-CANG"), ("suspend", "KV-BAI"), ("create", null)],
            items.Select(i => (i.Action, i.InheritedFrom)));
        Assert.Equal(("Hoạt động", "Tạm ngưng"), (items[1].StatusBefore, items[1].StatusAfter));
        Assert.Equal("hierarchyPath", Assert.Single(items[0].Changes).Field);
        Assert.Empty(items[1].Changes);
    }

    [Fact]
    public async Task History_filters_by_business_date_actor_and_action()
    {
        Guid an = Guid.NewGuid(), binh = Guid.NewGuid();
        repository.History =
        [
            new("AREA_CREATED", At(1), null, null, null, "An", UserRole.OperationsManager, an),
            // 18:00 UTC on the 2nd is already the 3rd in Vietnam.
            new("AREA_UPDATED", At(2, 18), null, null, "Sửa", "Bình", UserRole.OperationsManager, binh),
            new("AREA_SERVICES_UPDATED", At(5), null, null, "Dịch vụ", "An", UserRole.OperationsManager, an),
        ];
        Task<AreaHistoryPageDto> Query(AreaHistoryQuery q) => Service().GetHistoryAsync(actor, "KV-KHO", q, default);

        Assert.Equal(["update"], (await Query(new(From: new DateOnly(2026, 11, 3), To: new DateOnly(2026, 11, 3)))).Items.Select(i => i.Action));
        Assert.Equal(["services", "create"], (await Query(new(ActorId: an))).Items.Select(i => i.Action));
        Assert.Equal(["services"], (await Query(new(Action: "services"))).Items.Select(i => i.Action));
        Assert.Equal(2, (await Query(new(ActorId: an))).Actors.Count);
        await Fails(() => Query(new(From: new DateOnly(2026, 11, 5), To: new DateOnly(2026, 11, 1))), "VALIDATION", 422);
        await Fails(() => Query(new(Action: "delete")), "VALIDATION", 422);
    }

    [Theory]
    [InlineData("OperationsStaff")]
    [InlineData("Accountant")]
    [InlineData("SalesManager")]
    public async Task Only_operations_manager_and_board_see_or_export_history(string role)
    {
        var other = new Actor(repository.User.UserId, role, Guid.NewGuid(), "X");
        await Fails(() => Service().GetHistoryAsync(other, "KV-KHO", new(), default), "FORBIDDEN", 403);
        await Fails(() => Service().ExportHistoryAsync(other, null, "KV-KHO", new("xlsx"), default), "FORBIDDEN", 403);
        Assert.Empty(repository.Saved);

        repository.History = [new("AREA_UPDATED", At(3), null, null, "Biên bản", "An", UserRole.OperationsManager)];
        if (role == "OperationsStaff") repository.Assigned.Add(kho.AreaId);
        Assert.Empty((await Service().GetByIdOrCodeAsync(other, "KV-KHO", default)).History);

        var board = new Actor(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "GĐ");
        Assert.Equal(1, (await Service().GetHistoryAsync(board, "KV-KHO", new(), default)).Total);
    }

    private sealed class CapturingReports : IReportWriter
    {
        public ReportDocument? Document;
        public ReportFormat Format;
        public byte[] Write(ReportDocument document, ReportFormat format)
        {
            (Document, Format) = (document, format);
            return [1, 2, 3];
        }
    }

    [Fact]
    public async Task Export_uses_the_filter_and_records_the_export()
    {
        repository.History =
        [
            new("AREA_CREATED", At(1), null, null, null, "An", UserRole.OperationsManager),
            new("AREA_STATUS_CHANGED", At(2), "Active", "Suspended", "Bảo trì", "An", UserRole.OperationsManager),
        ];
        var reports = new CapturingReports();
        var service = new AreasService(repository, TimeProvider.System, reports: reports);

        await Fails(() => service.ExportHistoryAsync(actor, null, "KV-KHO", new("docx"), default), "VALIDATION", 422);
        var file = await service.ExportHistoryAsync(actor, "10.0.0.1", "KV-KHO", new("PDF", Action: "suspend"), default);

        Assert.Equal(ReportFormat.Pdf, reports.Format);
        Assert.Equal("application/pdf", file.ContentType);
        Assert.EndsWith(".pdf", file.FileName);
        var row = Assert.Single(reports.Document!.Rows);
        Assert.Equal(["Tạm ngưng", "Hoạt động → Tạm ngưng", "Bảo trì"], new[] { row[2], row[3], row[5] });
        Assert.Contains(reports.Document.Meta, m => m.Contains("hành động Tạm ngưng"));
        Assert.Equal("AREA_HISTORY_EXPORTED", Assert.Single(repository.Saved)!.Action);
    }

    private sealed class FakeOutputs : IAreaOutputSource
    {
        public readonly List<AreaOutputLine> Lines = [];
        public (IReadOnlyCollection<Guid> AreaIds, string From, string To) Queried;
        public Task<IReadOnlyList<AreaOutputLine>> LinesAsync(IReadOnlyCollection<Guid> areaIds, string from, string to, CancellationToken ct)
        {
            Queried = (areaIds, from, to);
            return Task.FromResult<IReadOnlyList<AreaOutputLine>>(Lines);
        }
    }

    private readonly FakeOutputs outputs = new();
    private readonly Dictionary<string, Guid> contractIds = [];

    private void Output(string period, string contract, string customer, string service, decimal quantity, string unit,
        VolumeStatus status = VolumeStatus.Locked, string areaCode = "KV-BAI") =>
        outputs.Lines.Add(new(period, status, contractIds.TryGetValue(contract, out var id) ? id : contractIds[contract] = Guid.NewGuid(), contract, customer, service, quantity, unit, bai.AreaId, areaCode, "Bãi " + areaCode));

    private AreasService OutputService(IReportWriter? reports = null) =>
        new(repository, new FixedClock(), reports: reports, outputs: outputs);

    [Fact]
    public async Task Outputs_default_to_the_last_three_periods_and_total_each_unit_separately()
    {
        Output("2026-10", "HD-2", "Hãng B", "Lưu bãi", 10, "ngày");
        Output("2026-11", "HD-1", "Hãng A", "Nâng hạ container 20ft", 4, "cont", VolumeStatus.Draft);
        Output("2026-11", "HD-1", "Hãng A", "Nâng hạ container 20ft", 6, "cont", VolumeStatus.Draft);
        Output("2026-11", "HD-3", "Hãng A", "Nâng hạ container 40ft", 2, "cont", VolumeStatus.Confirmed);

        var result = await OutputService().GetOutputsAsync(actor, "KV-BAI", new(), default);

        Assert.Equal(("2026-09", "2026-11"), (outputs.Queried.From, outputs.Queried.To));
        Assert.Equal([bai.AreaId], outputs.Queried.AreaIds);
        Assert.Equal(6, result.Totals.Count);
        Assert.Equal([new("cont", 10, "Container 20ft"), new("cont", 2, "Container 40ft"),
            new AreaOutputTotalDto("ngày", 10, "Lưu kho bãi")], result.Totals.Where(t => t.Quantity > 0));
        Assert.Equal([("2026-11", "HD-1", 10m, "open"), ("2026-11", "HD-3", 2m, "reconciled"), ("2026-10", "HD-2", 10m, "locked")],
            result.Items.Select(r => (r.Period, r.Contract, r.Quantity, r.PeriodStatus)));
        Assert.True(result.CanOpenOutputs);
    }

    [Fact]
    public async Task Outputs_filter_rows_and_totals_but_offer_every_customer_and_service_in_scope()
    {
        Output("2026-11", "HD-1", "Hãng A", "Nâng hạ", 4, "cont 20ft");
        Output("2026-11", "HD-2", "Hãng B", "Lưu bãi", 10, "ngày");

        var result = await OutputService().GetOutputsAsync(actor, "KV-BAI", new(Customer: "hãng b", From: "2026-01", To: "2026-11"), default);

        Assert.Equal(["HD-2"], result.Items.Select(r => r.Contract));
        Assert.Equal(new AreaOutputTotalDto("ngày", 10, "Lưu kho bãi"), Assert.Single(result.Totals, t => t.Quantity > 0));
        Assert.Equal(["Hãng A", "Hãng B"], result.Customers);
        Assert.Equal(["Lưu bãi", "Nâng hạ"], result.Services);
        Assert.Equal(["KV-BLOCK"], result.SubAreas.Select(a => a.Code));
        Assert.Equal("2026-01", outputs.Queried.From);
    }

    [Fact]
    public async Task Outputs_include_sub_areas_on_request_or_narrow_to_one_sub_area()
    {
        await OutputService().GetOutputsAsync(actor, "KV-BAI", new(IncludeChildren: true), default);
        Assert.Equal([bai.AreaId, block.AreaId], outputs.Queried.AreaIds);
        await OutputService().GetOutputsAsync(actor, "KV-BAI", new(SubArea: "kv-block"), default);
        Assert.Equal([block.AreaId], outputs.Queried.AreaIds);
        await Fails(() => OutputService().GetOutputsAsync(actor, "KV-BAI", new(SubArea: "KV-KHO"), default), "VALIDATION", 422);
    }

    [Fact]
    public async Task Outputs_reject_bad_periods_unauthorised_roles_and_unassigned_staff()
    {
        await Fails(() => OutputService().GetOutputsAsync(actor, "KV-BAI", new(From: "2026-13"), default), "VALIDATION", 422);
        await Fails(() => OutputService().GetOutputsAsync(actor, "KV-BAI", new(From: "2026-11", To: "2026-10"), default), "VALIDATION", 422);
        await Fails(() => OutputService().GetOutputsAsync(sales, "KV-BAI", new(), default), "FORBIDDEN", 403);
        await Fails(() => OutputService().GetOutputsAsync(new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "KT"), "KV-BAI", new(), default),
            "NOT_FOUND", 404);

        var board = await OutputService().GetOutputsAsync(new Actor(Guid.NewGuid(), "BoardChair", Guid.NewGuid(), "GĐ"), "KV-BAI", new(), default);
        Assert.False(board.CanOpenOutputs);
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    public async Task Accounting_roles_see_every_area_output_and_can_open_it(string role)
    {
        Output("2026-11", "HD-1", "Hãng A", "Lưu bãi", 10, "ngày");

        var result = await OutputService().GetOutputsAsync(new Actor(Guid.NewGuid(), role, Guid.NewGuid(), "KTOAN"), "KV-BAI", new(), default);

        Assert.Equal(["HD-1"], result.Items.Select(r => r.Contract));
        Assert.True(result.CanOpenOutputs);
    }

    [Fact]
    public async Task Output_export_writes_the_applied_filter_and_records_the_export()
    {
        Output("2026-11", "HD-1", "Hãng A", "Nâng hạ", 1234.5m, "tấn");
        var reports = new CapturingReports();

        var file = await OutputService(reports).ExportOutputsAsync(actor, null, "KV-BAI", new("xlsx", Service: "nâng"), default);

        Assert.EndsWith(".xlsx", file.FileName);
        Assert.Contains("Kỳ: 09/2026 – 11/2026", reports.Document!.Meta);
        Assert.Contains(reports.Document.Meta, m => m.Contains("dịch vụ nâng"));
        Assert.Equal(["11/2026", "1.234,5", "Đã khóa kỳ"], new[] { reports.Document.Rows[0][0], reports.Document.Rows[0][4], reports.Document.Rows[0][7] });
        Assert.Equal("AREA_OUTPUT_EXPORTED", Assert.Single(repository.Saved)!.Action);
    }

    private sealed class FakeRepository : IAreaRepository
    {
        public readonly List<Area> Areas = [];
        public readonly List<AreaAuditEntry?> Saved = [];
        public readonly AreaUserRecord User = new(Guid.NewGuid(), "Nhân viên KT", "nv.kt", UserRole.OperationsStaff, UserStatus.Active);
        public readonly List<AreaUserRecord> Users = [];
        public readonly List<AreaAssignment> Assignments = [];
        public readonly List<Service> Catalog = [];
        public readonly List<IReadOnlyCollection<Guid>> Replaced = [];
        public AreaAssignment? OpenAssignment;
        public List<AreaHistoryRecord> History = [];

        public FakeRepository() => Users.Add(User);

        public AreaSearch? LastSearch;
        public readonly List<Guid> Assigned = [];
        public Task<(IReadOnlyList<Area> Items, int Total)> SearchAsync(AreaSearch query, CancellationToken ct)
        {
            LastSearch = query;
            return Task.FromResult<(IReadOnlyList<Area>, int)>((Areas, Areas.Count));
        }
        public Task<IReadOnlyList<Guid>> AssignedAreaIdsAsync(Guid userId, DateTime now, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>(userId == User.UserId ? Assigned.ToList() : []);
        public Task<List<Area>> ListAllAsync(CancellationToken ct) => Task.FromResult(Areas.ToList());
        public Task<Area?> FindAsync(string idOrCode, CancellationToken ct) => Task.FromResult(Areas.FirstOrDefault(a =>
            a.AreaId.ToString() == idOrCode || string.Equals(a.AreaCode, idOrCode, StringComparison.OrdinalIgnoreCase)));
        public Task<Area?> FindByNameAsync(Guid? parentId, string name, Guid? except, CancellationToken ct) =>
            Task.FromResult(Areas.FirstOrDefault(a => a.AreaId != except && a.ParentAreaId == parentId && string.Equals(a.AreaName, name, StringComparison.OrdinalIgnoreCase)));
        public Task<IReadOnlyList<AreaUserRecord>> UsersAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AreaUserRecord>>(Users.Where(u => ids.Contains(u.UserId)).ToList());
        public Task<IReadOnlyList<AreaUserRecord>> ActiveUsersAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AreaUserRecord>>(Users.Where(u => u.Status == UserStatus.Active).ToList());
        public Task<AreaUserRecord?> FindUserAsync(Guid? userId, string? username, CancellationToken ct) =>
            Task.FromResult(Users.FirstOrDefault(u => userId != null ? u.UserId == userId : u.Username == username));
        public Task<AreaAssignment?> OpenAssignmentAsync(Guid areaId, Guid userId, DateTime now, CancellationToken ct) =>
            Task.FromResult(OpenAssignment ?? Assignments.FirstOrDefault(a => a.AreaId == areaId && a.UserId == userId && (a.ToDate == null || a.ToDate > now)));
        public Task<AreaAssignment?> FindAssignmentAsync(Guid areaId, Guid assignmentId, CancellationToken ct) =>
            Task.FromResult(Assignments.FirstOrDefault(a => a.AreaId == areaId && a.AssignmentId == assignmentId));
        public Task<List<Service>> ServicesAsync(CancellationToken ct) => Task.FromResult(Catalog.ToList());
        public Task<IReadOnlyList<AreaService>> AreaServicesAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaService>>([]);
        public void Add(Area area) => Areas.Add(area);
        public void Add(AreaAssignment assignment) => Assignments.Add(assignment);
        public void Remove(AreaAssignment assignment) => Assignments.Remove(assignment);
        public AreaReferenceCounts References = new(0, 0, 0);
        public Task<AreaReferenceCounts> ReferencesAsync(Guid areaId, CancellationToken ct) => Task.FromResult(References);
        public Task ReplaceServicesAsync(Guid areaId, IReadOnlyCollection<Guid> serviceIds, CancellationToken ct)
        {
            Replaced.Add(serviceIds);
            return Task.CompletedTask;
        }
        public void AddAudit(AreaAuditEntry audit) => Saved.Add(audit);

        public async Task SaveAsync(AreaAuditEntry? audit, CancellationToken ct, Func<Task>? alongside = null)
        {
            if (SaveFailure is not null) throw SaveFailure;
            Saved.Add(audit);
            if (alongside is not null) await alongside();
        }
        public Func<Guid, List<AreaHistoryRecord>>? HistoryByArea;
        public Task<IReadOnlyList<AreaHistoryRecord>> HistoryAsync(Guid areaId, CancellationToken ct) => Task.FromResult<IReadOnlyList<AreaHistoryRecord>>(HistoryByArea?.Invoke(areaId) ?? History);

        public async Task<ILookup<Guid, AreaHistoryRecord>> HistoriesAsync(IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
        {
            var rows = new List<(Guid AreaId, AreaHistoryRecord Record)>();
            foreach (var areaId in areaIds) rows.AddRange((await HistoryAsync(areaId, ct)).Select(record => (areaId, record)));
            return rows.ToLookup(x => x.AreaId, x => x.Record);
        }

        public readonly List<AffectedContractItem> ContractItems = [];
        public readonly List<(Guid Recipient, RecordType Type, Guid Record, string Content, string Key)> Notifications = [];
        public List<(Guid Recipient, RecordType Type, Guid Record, string Content, string Key)> ContractNotices =>
            Notifications.Where(n => n.Type == RecordType.Contract).ToList();
        public IReadOnlyCollection<Guid>? QueriedAreas;
        public Exception? SaveFailure;
        public Task<IReadOnlyList<AffectedContractItem>> AffectedContractItemsAsync(IReadOnlyCollection<Guid> areaIds, CancellationToken ct)
        {
            QueriedAreas = areaIds;
            return Task.FromResult<IReadOnlyList<AffectedContractItem>>(ContractItems.ToList());
        }
        public void AddNotification(Guid recipientId, RecordType recordType, Guid recordId, string content, string sourceEventKey) =>
            Notifications.Add((recipientId, recordType, recordId, content, sourceEventKey));
    }
}
