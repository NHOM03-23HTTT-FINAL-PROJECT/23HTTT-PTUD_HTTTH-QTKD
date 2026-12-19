using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Pricing;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Pricing;

public sealed class PriceListServiceTests
{
    private static readonly Guid ServiceA = Guid.NewGuid(), ServiceB = Guid.NewGuid(), Area1 = Guid.NewGuid();
    private static readonly Actor Staff = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV");

    private static PriceContract Contract(bool suspended = false, string status = "Signed") =>
        new(Guid.NewGuid(), "HD-1", "Hợp đồng", Guid.NewGuid(), "KH-1", "Khách", suspended, status, new(2026, 1, 1), new(2026, 12, 31));

    private static PriceContractItem Item(Guid service, Guid? area, bool active = true) =>
        new(Guid.NewGuid(), service, "S", service == ServiceA ? "A" : "B", "container", area != null, area, "K", "Khu", active);

    private static PriceLineInput Line(Guid service, Guid? area = null, decimal price = 100) =>
        new() { ServiceId = service, AreaId = area, Unit = "container", UnitPrice = price, TaxRate = 8 };

    private static CreatePriceList Request(params PriceLineInput[] lines) =>
        new() { EffectiveFrom = "2026-03-01", EffectiveTo = "2026-06-30", Lines = [.. lines] };

    private static PriceListView Existing(PriceListStatus status, params (Guid Service, Guid? Area)[] keys) =>
        new(Guid.NewGuid(), "BG-000001", "HD-1", "Hợp đồng", new(2026, 1, 1), new(2026, 12, 31), "KH-1", "Khách", 1, status, new(2026, 1, 1), new(2026, 12, 31), "NV", DateTime.UtcNow,
            keys.Select(k => new PriceListLineView(k.Service, "S", k.Area, "Khu", "container", 1, 0)).ToList());

    private static (PriceListService Service, FakeRepository Repo) Make(PriceContract? contract = null, PriceListView[]? existing = null, params PriceContractItem[] items)
    {
        var repo = new FakeRepository(contract ?? Contract(), items.Length > 0 ? items : [Item(ServiceA, null), Item(ServiceB, Area1)], existing ?? []);
        return (new PriceListService(repo, new FakeEffectivity(), TimeProvider.System), repo);
    }

    private static async Task<BusinessException> Fails(PriceListService service, CreatePriceList request) =>
        await Assert.ThrowsAsync<BusinessException>(() => service.Create(Staff, "HD-1", request, default));

    private static readonly Guid ServiceC = Guid.NewGuid();

    private static PriceAppendixChange Add(Guid service, Guid? area = null) => new("add", service, "S", "container", area, area == null ? null : "Khu");
    private static PriceAppendixChange Remove(Guid service, Guid? area = null) => new("remove", service, "S", "container", area, area == null ? null : "Khu");

    private static PriceAppendix Appendix(string status = "Draft", params PriceAppendixChange[] changes) =>
        new(Guid.NewGuid(), "PL-000001", "Phụ lục", status, Staff.Id, Guid.NewGuid(), "HD-1", new(2026, 3, 1), null, "Bổ sung dịch vụ", changes);

    private static CreateAppendixPriceList AppendixRequest(params PriceLineInput[] lines) =>
        new() { SourceCode = "BG-000001", EffectiveFrom = "2026-03-01", EffectiveTo = "2026-06-30", Lines = [.. lines] };

    private static (PriceListService Service, FakeRepository Repo) MakeForAppendix(PriceAppendix appendix, params PriceListView[] lists)
    {
        var repo = new FakeRepository(Contract(), [Item(ServiceA, null), Item(ServiceB, Area1)], lists)
        {
            Appendix = appendix, AppendixItems = [Item(ServiceC, null)]
        };
        return (new PriceListService(repo, new FakeEffectivity(), TimeProvider.System), repo);
    }

    [Fact]
    public async Task Appendix_price_list_keeps_existing_lines_and_prices_the_added_service()
    {
        var source = Existing(PriceListStatus.Effective, (ServiceA, null), (ServiceB, Area1));
        var (service, repo) = MakeForAppendix(Appendix(changes: Add(ServiceC)), source);
        await service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA, price: 150), Line(ServiceB, Area1), Line(ServiceC)), default);
        Assert.Equal(3, repo.AppendixDraft!.Value.Lines.Count);
        Assert.Equal(source.Id, repo.AppendixDraft.Value.Source.Id);
    }

    [Fact]
    public async Task Appendix_price_list_without_the_added_service_is_rejected()
    {
        var (service, _) = MakeForAppendix(Appendix(changes: Add(ServiceC)), Existing(PriceListStatus.Effective, (ServiceA, null)));
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA)), default));
        Assert.Equal("VALIDATION", error.Code);
    }

    [Fact]
    public async Task Appendix_price_list_must_drop_a_removed_service()
    {
        var source = Existing(PriceListStatus.Approved, (ServiceA, null), (ServiceB, Area1));
        var (service, repo) = MakeForAppendix(Appendix(changes: Remove(ServiceA)), source);
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA), Line(ServiceB, Area1)), default));
        Assert.Equal("VALIDATION", error.Code);
        await service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceB, Area1)), default);
        Assert.Single(repo.AppendixDraft!.Value.Lines);
    }

    [Fact]
    public async Task Appendix_price_list_must_start_with_the_appendix()
    {
        var (service, _) = MakeForAppendix(Appendix(changes: Add(ServiceC)), Existing(PriceListStatus.Effective, (ServiceA, null)));
        var request = AppendixRequest(Line(ServiceA), Line(ServiceC));
        request.EffectiveFrom = "2026-02-01";
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", request, default));
        Assert.Equal("VALIDATION", error.Code);
    }

    [Theory]
    [InlineData("Submitted")]
    [InlineData("UnderReview")]
    [InlineData("Approved")]
    public async Task Appendix_price_list_is_only_drafted_while_the_appendix_is_editable(string status)
    {
        var (service, _) = MakeForAppendix(Appendix(status, Add(ServiceC)), Existing(PriceListStatus.Effective, (ServiceA, null)));
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA), Line(ServiceC)), default));
        Assert.Equal("APPENDIX_STATUS", error.Code);
    }

    [Fact]
    public async Task Appendix_price_list_cannot_start_from_a_list_that_already_has_a_newer_version()
    {
        var source = Existing(PriceListStatus.Effective, (ServiceA, null));
        var newer = Existing(PriceListStatus.Draft, (ServiceA, null)) with { Code = "BG-000009", ParentId = source.Id };
        var (service, _) = MakeForAppendix(Appendix(changes: Add(ServiceC)), source, newer);
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA), Line(ServiceC)), default));
        Assert.Equal("PRICE_SOURCE_INELIGIBLE", error.Code);
    }

    [Fact]
    public async Task Appendix_price_list_without_service_changes_may_only_reprice()
    {
        var (service, repo) = MakeForAppendix(Appendix(), Existing(PriceListStatus.Effective, (ServiceA, null)));
        await service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA, price: 200)), default);
        Assert.Single(repo.AppendixDraft!.Value.Lines);
    }

    [Fact]
    public async Task Valid_request_saves_a_draft()
    {
        var (service, repo) = Make();
        await service.Create(Staff, "HD-1", Request(Line(ServiceA), Line(ServiceB)), default);
        Assert.Equal(2, repo.Saved!.Count);
        Assert.All(repo.Saved, line => Assert.Null(line.Item.AreaId));
    }

    [Fact]
    public async Task One_line_prices_a_service_performed_in_several_areas_or_waiting_for_one()
    {
        var (service, repo) = Make(null, null, Item(ServiceB, Area1), Item(ServiceB, Guid.NewGuid()), Item(ServiceA, null));
        await service.Create(Staff, "HD-1", Request(Line(ServiceB)), default);
        Assert.Null(Assert.Single(repo.Saved!).Item.AreaId);
        Assert.Equal("VALIDATION", (await Fails(service, Request(Line(ServiceB), Line(ServiceB)))).Code);
    }

    [Fact]
    public async Task A_line_without_area_conflicts_with_an_older_line_of_the_same_service()
    {
        Assert.Equal("PRICE_LIST_EXISTS", (await Fails(Make(null, [Existing(PriceListStatus.Draft, (ServiceB, Area1))]).Service, Request(Line(ServiceB)))).Code);
        Assert.Equal("PRICE_OVERLAP", (await Fails(Make(null, [Existing(PriceListStatus.Effective, (ServiceB, Area1))]).Service, Request(Line(ServiceB)))).Code);
    }

    [Fact]
    public async Task Appendix_keeps_the_price_of_a_service_that_only_changes_area()
    {
        var source = Existing(PriceListStatus.Effective, (ServiceA, null), (ServiceB, null));
        var (service, repo) = MakeForAppendix(Appendix(changes: [Remove(ServiceB, Area1), Add(ServiceB)]), source);
        repo.AppendixItems = [Item(ServiceB, null)];
        await service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA), Line(ServiceB)), default);
        Assert.Equal(2, repo.AppendixDraft!.Value.Lines.Count);
    }

    [Fact]
    public async Task Appendix_drops_the_price_of_a_service_removed_from_its_only_area()
    {
        var source = Existing(PriceListStatus.Effective, (ServiceA, null), (ServiceB, null));
        var (service, repo) = MakeForAppendix(Appendix(changes: Remove(ServiceB, Area1)), source);
        repo.AppendixItems = [Item(ServiceB, Area1)];
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA), Line(ServiceB)), default));
        Assert.Equal("VALIDATION", error.Code);
        await service.CreateForAppendix(Staff, "PL-000001", AppendixRequest(Line(ServiceA)), default);
        Assert.Single(repo.AppendixDraft!.Value.Lines);
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("RevisionRequested")]
    [InlineData("Approved")]
    [InlineData("Signed")]
    [InlineData("Active")]
    public async Task Draft_revision_approved_signed_or_active_contract_is_accepted(string status)
    {
        var (service, repo) = Make(Contract(status: status));
        await service.Create(Staff, "HD-1", Request(Line(ServiceA)), default);
        Assert.NotNull(repo.Saved);
    }

    [Fact]
    public async Task Only_sales_staff_may_create()
    {
        var (service, _) = Make();
        var manager = new Actor(Guid.NewGuid(), "SalesManager", Guid.NewGuid(), "TP");
        var e = await Assert.ThrowsAsync<BusinessException>(() => service.Create(manager, "HD-1", Request(Line(ServiceA)), default));
        Assert.Equal(403, e.Status);
    }

    [Fact]
    public async Task E1_suspended_customer_or_wrong_contract_status_is_rejected()
    {
        Assert.Equal("CUSTOMER_SUSPENDED", (await Fails(Make(Contract(suspended: true)).Service, Request(Line(ServiceA)))).Code);
        foreach (var status in new[] { "UnderReview", "Cancelled", "Expired" })
            Assert.Equal("CONTRACT_STATUS", (await Fails(Make(Contract(status: status)).Service, Request(Line(ServiceA)))).Code);
    }

    [Fact]
    public async Task E3_line_errors_are_reported()
    {
        var (service, repo) = Make();
        foreach (var bad in new[]
        {
            Line(Guid.NewGuid()),                       // service not in contract
            Line(ServiceB, Area1),                      // priced per service, not per area
            Line(ServiceA, price: 0)                    // price must be positive
        })
            Assert.Equal("VALIDATION", (await Fails(service, Request(bad))).Code);
        Assert.Equal("VALIDATION", (await Fails(service, Request(Line(ServiceA), Line(ServiceA)))).Code);
        Assert.Null(repo.Saved);
    }

    [Fact]
    public async Task Line_unit_is_the_unit_of_the_service_whatever_the_request_says()
    {
        var teu = new PriceContractItem(Guid.NewGuid(), ServiceA, "S", "A", "TEU", false, null, null, null, true);
        var (service, repo) = Make(null, null, teu);
        await service.Create(Staff, "HD-1", Request(new PriceLineInput { ServiceId = ServiceA, Unit = "", UnitPrice = 100, TaxRate = 8 }), default);
        Assert.Equal("TEU", Assert.Single(repo.Saved!).Unit);
    }

    [Fact]
    public async Task E3_inactive_area_of_an_older_line_is_rejected()
    {
        var editing = Existing(PriceListStatus.Draft, (ServiceB, Area1)) with { Version = 3, OwnerId = Staff.Id };
        var (service, repo) = Make(null, [editing], Item(ServiceB, Area1, active: false));
        repo.Editing = editing;
        Assert.Equal("VALIDATION", (await EditFails(service, Edit(lines: Line(ServiceB, Area1)))).Code);
    }

    [Theory]
    [InlineData("2026-07-01", "2026-06-01")] // start after end
    [InlineData("2025-12-31", "2026-06-01")] // before contract start
    [InlineData("2026-03-01", "2027-01-01")] // after contract end
    [InlineData("01/03/2026", "2026-06-01")] // format
    public async Task E4_invalid_period_is_rejected(string from, string to)
    {
        var request = Request(Line(ServiceA));
        request.EffectiveFrom = from;
        request.EffectiveTo = to;
        Assert.Equal("VALIDATION", (await Fails(Make().Service, request)).Code);
    }

    [Fact]
    public async Task E2_empty_scope_is_rejected()
    {
        Assert.Equal("VALIDATION", (await Fails(Make().Service, Request())).Code);
    }

    [Theory]
    [InlineData(PriceListStatus.Draft)]
    [InlineData(PriceListStatus.Submitted)]
    [InlineData(PriceListStatus.RevisionRequested)]
    [InlineData(PriceListStatus.Rejected)]
    public async Task A1_unapproved_list_of_same_object_is_returned_instead(PriceListStatus status)
    {
        var (service, repo) = Make(null, [Existing(status, (ServiceA, null))]);
        var e = await Fails(service, Request(Line(ServiceA)));
        Assert.Equal("PRICE_LIST_EXISTS", e.Code);
        Assert.Null(repo.Saved);
    }

    [Fact]
    public async Task A2a_same_scope_overlap_directs_to_new_version()
    {
        var (service, _) = Make(null, [Existing(PriceListStatus.Effective, (ServiceA, null))]);
        Assert.Equal("USE_NEW_VERSION", (await Fails(service, Request(Line(ServiceA)))).Code);
    }

    [Fact]
    public async Task A2b_different_scope_overlap_reports_conflicts()
    {
        var (service, _) = Make(null, [Existing(PriceListStatus.Approved, (ServiceA, null), (ServiceB, Area1))]);
        Assert.Equal("PRICE_OVERLAP", (await Fails(service, Request(Line(ServiceA)))).Code);
    }

    [Fact]
    public async Task Approved_list_in_another_period_does_not_block()
    {
        var other = Existing(PriceListStatus.Approved, (ServiceA, null)) with { EffectiveFrom = new(2026, 7, 1), EffectiveTo = new(2026, 12, 31) };
        var (service, repo) = Make(null, [other]);
        await service.Create(Staff, "HD-1", Request(Line(ServiceA)), default);
        Assert.NotNull(repo.Saved);
    }

    private static PriceListView Editable(PriceListStatus status = PriceListStatus.Draft, Guid? owner = null, Guid? parent = null) =>
        Existing(status, (ServiceA, null)) with { Version = 3, OwnerId = owner ?? Staff.Id, ParentId = parent };

    private static UpdatePriceList Edit(string? reason = "Khách đề nghị giảm giá", params PriceLineInput[] lines) =>
        new() { BaseVersion = 3, EffectiveFrom = "2026-01-01", EffectiveTo = "2026-12-31", Reason = reason, Lines = lines.Length > 0 ? [.. lines] : [Line(ServiceA)] };

    private static (PriceListService Service, FakeRepository Repo) MakeEdit(PriceListView editing, params PriceListView[] others)
    {
        var (service, repo) = Make(null, [editing, .. others]);
        repo.Editing = editing;
        return (service, repo);
    }

    private static async Task<BusinessException> EditFails(PriceListService service, UpdatePriceList request) =>
        await Assert.ThrowsAsync<BusinessException>(() => service.Update(Staff, "BG-000001", request, default));

    [Theory]
    [InlineData(PriceListStatus.Draft)]
    [InlineData(PriceListStatus.RevisionRequested)]
    [InlineData(PriceListStatus.Rejected)]
    public async Task Update_saves_new_content_with_reason(PriceListStatus status)
    {
        var (service, repo) = MakeEdit(Editable(status));
        var resend = await service.Update(Staff, "BG-000001", Edit("  Sửa đơn giá  ", Line(ServiceA, price: 90), Line(ServiceB)), default);
        Assert.Equal(2, repo.Updated!.Value.Lines.Count);
        Assert.Equal("Sửa đơn giá", repo.Updated.Value.Reason);
        Assert.Equal(3, repo.Updated.Value.BaseVersion);
        Assert.False(resend);
    }

    [Fact]
    public async Task Update_reports_resend_when_the_old_content_was_sent()
    {
        var editing = Editable();
        var (service, repo) = MakeEdit(editing);
        repo.Sends.Add(new PriceListSend(Guid.NewGuid(), editing.Id, "Email", "a@b.vn", "s", "", 3, null, DateTime.UtcNow, "NV"));
        Assert.True(await service.Update(Staff, "BG-000001", Edit(), default));
    }

    [Fact]
    public async Task Edit_draft_is_kept_only_for_the_owner_of_an_unapproved_list()
    {
        Assert.Equal(3, await MakeEdit(Editable()).Service.EditDraftVersion(Staff, "BG-000001", default));

        var other = await Assert.ThrowsAsync<BusinessException>(() =>
            MakeEdit(Editable(owner: Guid.NewGuid())).Service.EditDraftVersion(Staff, "BG-000001", default));
        Assert.Equal(403, other.Status);
        await Assert.ThrowsAsync<BusinessException>(() =>
            MakeEdit(Editable(PriceListStatus.Approved)).Service.EditDraftVersion(Staff, "BG-000001", default));
    }

    [Fact]
    public async Task Update_by_someone_other_than_the_owner_is_forbidden()
    {
        var (service, repo) = MakeEdit(Editable(owner: Guid.NewGuid()));
        Assert.Equal(403, (await EditFails(service, Edit())).Status);
        Assert.Null(repo.Updated);
    }

    [Theory]
    [InlineData(PriceListStatus.Submitted, "PRICE_LIST_PENDING_APPROVAL")]
    [InlineData(PriceListStatus.UnderReview, "PRICE_LIST_PENDING_APPROVAL")]
    [InlineData(PriceListStatus.Approved, "PRICE_LIST_DECIDED")]
    [InlineData(PriceListStatus.Effective, "PRICE_LIST_DECIDED")]
    [InlineData(PriceListStatus.Superseded, "PRICE_LIST_CLOSED")]
    [InlineData(PriceListStatus.Expired, "PRICE_LIST_CLOSED")]
    [InlineData(PriceListStatus.Cancelled, "PRICE_LIST_CLOSED")]
    public async Task Update_is_refused_outside_editable_states(PriceListStatus status, string code)
    {
        var (service, repo) = MakeEdit(Editable(status));
        Assert.Equal(code, (await EditFails(service, Edit())).Code);
        Assert.Null(repo.Updated);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Update_without_reason_is_rejected(string? reason)
    {
        var (service, repo) = MakeEdit(Editable());
        Assert.Equal("VALIDATION", (await EditFails(service, Edit(reason))).Code);
        Assert.Null(repo.Updated);
    }

    [Fact]
    public async Task Update_with_stale_version_is_rejected()
    {
        var (service, _) = MakeEdit(Editable());
        var request = Edit();
        request.BaseVersion = 2;
        Assert.Equal("PRICE_LIST_CHANGED", (await EditFails(service, request)).Code);
    }

    [Fact]
    public async Task Update_with_invalid_content_is_rejected()
    {
        var (service, _) = MakeEdit(Editable());
        var request = Edit("Lý do", Line(Guid.NewGuid()));
        request.EffectiveTo = "2027-01-01";
        Assert.Equal("VALIDATION", (await EditFails(service, request)).Code);
    }

    [Fact]
    public async Task Update_without_real_changes_is_reported()
    {
        var (service, repo) = MakeEdit(Editable());
        var same = new PriceLineInput { ServiceId = ServiceA, Unit = "container", UnitPrice = 1, TaxRate = 0 };
        Assert.Equal("NO_CHANGES", (await EditFails(service, Edit("Lý do", same))).Code);
        Assert.Null(repo.Updated);
    }

    [Fact]
    public async Task Update_overlapping_another_unapproved_list_is_rejected()
    {
        var (service, _) = MakeEdit(Editable(), Existing(PriceListStatus.Draft, (ServiceB, Area1)));
        Assert.Equal("PRICE_LIST_EXISTS", (await EditFails(service, Edit("Lý do", Line(ServiceA), Line(ServiceB)))).Code);
    }

    [Fact]
    public async Task Update_overlapping_an_approved_list_is_rejected()
    {
        var (service, _) = MakeEdit(Editable(), Existing(PriceListStatus.Approved, (ServiceA, null), (ServiceB, Area1)));
        Assert.Equal("PRICE_OVERLAP", (await EditFails(service, Edit())).Code);
    }

    [Fact]
    public async Task New_version_does_not_conflict_with_the_list_it_replaces()
    {
        var parent = Existing(PriceListStatus.Effective, (ServiceA, null));
        var (service, repo) = MakeEdit(Editable(parent: parent.Id), parent);
        await service.Update(Staff, "BG-000001", Edit(), default);
        Assert.NotNull(repo.Updated);
    }

    [Fact]
    public async Task New_version_scope_is_read_only()
    {
        var parent = Existing(PriceListStatus.Effective, (ServiceA, null));
        var (service, repo) = MakeEdit(Editable(parent: parent.Id), parent);
        Assert.Equal("VALIDATION", (await EditFails(service, Edit("Lý do", Line(ServiceA), Line(ServiceB)))).Code);
        Assert.Null(repo.Updated);
    }

    [Fact]
    public async Task New_version_period_must_fit_its_date_basis()
    {
        var parent = Existing(PriceListStatus.Effective, (ServiceA, null));
        var (service, repo) = MakeEdit(Editable(parent: parent.Id), parent);
        repo.Range = (new(2026, 6, 1), new(2026, 12, 31));
        Assert.Equal("VALIDATION", (await EditFails(service, Edit())).Code);
    }

    private static async Task<BusinessException> CancelFails(PriceListService service, CancelPriceList request) =>
        await Assert.ThrowsAsync<BusinessException>(() => service.Cancel(Staff, "BG-000001", request, default));

    [Theory]
    [InlineData(PriceListStatus.Draft)]
    [InlineData(PriceListStatus.RevisionRequested)]
    [InlineData(PriceListStatus.Rejected)]
    public async Task Cancel_closes_an_unapproved_list_with_reason(PriceListStatus status)
    {
        var (service, repo) = MakeEdit(Editable(status));
        Assert.True(await service.Cancel(Staff, "BG-000001", new() { BaseVersion = 3, Reason = "  Không thống nhất giá  " }, default));
        Assert.Equal((3, "Không thống nhất giá"), repo.Cancelled);
    }

    [Fact]
    public async Task Cancel_by_someone_other_than_the_owner_is_forbidden()
    {
        var (service, repo) = MakeEdit(Editable(owner: Guid.NewGuid()));
        Assert.Equal(403, (await CancelFails(service, new() { BaseVersion = 3, Reason = "Lý do" })).Status);
        Assert.Null(repo.Cancelled);
    }

    [Theory]
    [InlineData(PriceListStatus.Submitted, "PRICE_LIST_PENDING_APPROVAL")]
    [InlineData(PriceListStatus.UnderReview, "PRICE_LIST_PENDING_APPROVAL")]
    [InlineData(PriceListStatus.Approved, "PRICE_LIST_DECIDED")]
    [InlineData(PriceListStatus.Effective, "PRICE_LIST_DECIDED")]
    [InlineData(PriceListStatus.Superseded, "PRICE_LIST_CLOSED")]
    [InlineData(PriceListStatus.Expired, "PRICE_LIST_CLOSED")]
    [InlineData(PriceListStatus.Cancelled, "PRICE_LIST_CLOSED")]
    public async Task Cancel_is_refused_outside_unapproved_states(PriceListStatus status, string code)
    {
        var (service, repo) = MakeEdit(Editable(status));
        Assert.Equal(code, (await CancelFails(service, new() { BaseVersion = 3, Reason = "Lý do" })).Code);
        Assert.Null(repo.Cancelled);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Cancel_without_reason_is_rejected(string? reason)
    {
        var (service, repo) = MakeEdit(Editable());
        Assert.Equal("VALIDATION", (await CancelFails(service, new() { BaseVersion = 3, Reason = reason })).Code);
        Assert.Null(repo.Cancelled);
    }

    [Fact]
    public async Task Cancel_with_stale_version_is_rejected()
    {
        var (service, repo) = MakeEdit(Editable());
        Assert.Equal("PRICE_LIST_CHANGED", (await CancelFails(service, new() { BaseVersion = 2, Reason = "Lý do" })).Code);
        Assert.Null(repo.Cancelled);
    }

    private sealed class FakeEffectivity : IAppendixEffectivity
    {
        public Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
        public Task<IReadOnlyDictionary<(Guid ParentId, DateOnly At), DateOnly>> EffectiveEndsAsync(IReadOnlyCollection<(Guid ParentId, DateOnly At)> keys, CancellationToken ct) => throw new NotSupportedException();
        public Task<DateOnly> ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
        public Task<DateOnly> ResolveAppendixEndAsync(Guid parentId, string status, DateOnly from, DateOnly? until, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
        public Task<IReadOnlyList<DateOnly>> ResolveAppendixEndsAsync(IReadOnlyList<(Guid ParentId, string Status, DateOnly From, DateOnly? Until)> items, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DateOnly>>(items.Select(_ => new DateOnly(2026, 12, 31)).ToList());
        public Task RequireLiveParentAsync(Guid parentId, CancellationToken ct) => Task.CompletedTask;
        public Task ValidateRemovalAsync(Guid appendixId, CancellationToken ct) => Task.CompletedTask;
        public Task RequireLiveDocumentAsync(Guid documentId, CancellationToken ct) => Task.CompletedTask;
        public Task ValidateSigningAsync(Guid documentId, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeRepository(PriceContract contract, IReadOnlyList<PriceContractItem> items, IReadOnlyList<PriceListView> lists) : IPriceListRepository
    {
        public IReadOnlyList<NewPriceLine>? Saved { get; private set; }
        public Task<PriceContract?> FindContractAsync(Actor actor, string contractCode, CancellationToken ct) => Task.FromResult<PriceContract?>(contract);
        public Task<IReadOnlyList<PriceContractItem>> ContractItemsAsync(Guid contractId, CancellationToken ct) => Task.FromResult(items);
        public Task<IReadOnlyList<PriceListView>> LiveListsAsync(Guid contractId, CancellationToken ct) => Task.FromResult(lists);
        public IReadOnlyList<PriceContractItem> AppendixItems { get; set; } = [];
        public PriceAppendix? Appendix { get; set; }
        public Task<IReadOnlyList<PriceContractItem>> AppendixItemsAsync(Guid contractId, CancellationToken ct) => Task.FromResult(AppendixItems);
        public Task<PriceAppendix?> FindAppendixAsync(Actor actor, string appendixCode, CancellationToken ct) => Task.FromResult(Appendix);
        public Task<PriceAppendix?> FindAppendixAsync(Actor actor, Guid appendixId, CancellationToken ct) => Task.FromResult(Appendix);
        public (PriceListView Source, IReadOnlyList<NewPriceLine> Lines)? AppendixDraft { get; private set; }
        public async Task<string> CreateAppendixDraftAsync(Actor actor, PriceAppendix appendix, PriceListView source, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct)
        {
            await validate();
            AppendixDraft = (source, lines);
            return "BG-000002";
        }
        public PriceListView? Editing { get; set; }
        public (DateOnly Earliest, DateOnly End)? Range { get; set; } = (new(2026, 1, 1), new(2026, 12, 31));
        public List<PriceListSend> Sends { get; } = [];
        public (IReadOnlyList<NewPriceLine> Lines, string Reason, int BaseVersion)? Updated { get; private set; }
        public Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult<PriceListView?>(Editing ?? Existing(PriceListStatus.Draft));
        public async Task UpdateDraftAsync(Actor actor, Guid priceListId, int baseVersion, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, string reason, Func<Task> validate, CancellationToken ct)
        {
            await validate();
            Updated = (lines, reason, baseVersion);
        }
        public Task<(DateOnly Earliest, DateOnly End)?> VersionDateRangeAsync(Guid parentId, DateOnly from, Guid? appendixId, CancellationToken ct) => Task.FromResult(Range);
        public (int BaseVersion, string Reason)? Cancelled { get; private set; }
        public Task<bool> CancelAsync(Actor actor, Guid priceListId, int baseVersion, string reason, CancellationToken ct)
        {
            Cancelled = (baseVersion, reason);
            return Task.FromResult(true);
        }
        public async Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct)
        {
            await validate();
            Saved = lines;
            return "BG-000001";
        }
        public Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> priceListIds, CancellationToken ct) => Task.FromResult(new PriceActivity(Sends, []));
        public Task RecordSendAsync(Guid priceListId, int version, QTKD.Domain.Entities.MailOutbox send, Func<Task>? deliver, CancellationToken ct) => throw new NotSupportedException();
        public Task RecordResponseAsync(Guid priceListId, int version, QTKD.Domain.Entities.CustomerResponse response, CancellationToken ct, Guid? onlySendId = null, string? notice = null) => throw new NotSupportedException();
        public Task<PriceLink?> LinkAsync(Guid sendId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct) => throw new NotSupportedException();
    }
}
