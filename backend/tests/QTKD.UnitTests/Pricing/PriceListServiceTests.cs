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

    [Fact]
    public async Task Autosave_keeps_missing_period_and_prices_empty()
    {
        var (service, repo) = Make();
        var request = new AutosavePriceList
        {
            EffectiveFrom = "2026-03-01", EffectiveTo = "",
            Lines = [new() { ServiceId = ServiceA, Unit = "", UnitPrice = 0, TaxRate = 8 }, new() { ServiceId = Guid.NewGuid() }]
        };
        await service.Autosave(Staff, "HD-1", request, default);
        var saved = repo.Working!.Value;
        Assert.Null(saved.Code);
        Assert.Equal(new DateOnly(2026, 3, 1), saved.From);
        Assert.Null(saved.To);
        var line = Assert.Single(saved.Lines);
        Assert.Null(line.Unit);
        Assert.Null(line.UnitPrice);
    }

    [Fact]
    public async Task Autosave_drops_an_end_date_before_the_start_date()
    {
        var (service, repo) = Make();
        await service.Autosave(Staff, "HD-1", new AutosavePriceList { EffectiveFrom = "2026-06-01", EffectiveTo = "2026-03-01" }, default);
        Assert.Null(repo.Working!.Value.To);
    }

    [Fact]
    public async Task Autosave_still_requires_an_eligible_contract()
    {
        var (service, _) = Make(Contract(suspended: true));
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Autosave(Staff, "HD-1", new AutosavePriceList(), default));
        Assert.Equal("CUSTOMER_SUSPENDED", error.Code);
    }

    [Fact]
    public async Task Valid_request_saves_a_draft()
    {
        var (service, repo) = Make();
        await service.Create(Staff, "HD-1", Request(Line(ServiceA), Line(ServiceB, Area1)), default);
        Assert.Equal(2, repo.Saved!.Count);
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("Signed")]
    [InlineData("Active")]
    public async Task Approved_signed_or_active_contract_is_accepted(string status)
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
        foreach (var status in new[] { "Draft", "UnderReview", "Cancelled", "Expired" })
            Assert.Equal("CONTRACT_STATUS", (await Fails(Make(Contract(status: status)).Service, Request(Line(ServiceA)))).Code);
    }

    [Fact]
    public async Task E3_line_errors_are_reported()
    {
        var (service, repo) = Make();
        foreach (var bad in new[]
        {
            Line(Guid.NewGuid()),                       // service not in contract
            Line(ServiceB),                             // area required
            Line(ServiceA, price: 0),                   // price must be positive
            new PriceLineInput { ServiceId = ServiceA, Unit = "kg", UnitPrice = 1 } // unit not allowed
        })
            Assert.Equal("VALIDATION", (await Fails(service, Request(bad))).Code);
        Assert.Equal("VALIDATION", (await Fails(service, Request(Line(ServiceA), Line(ServiceA)))).Code);
        Assert.Null(repo.Saved);
    }

    [Fact]
    public async Task E3_inactive_area_is_rejected()
    {
        var (service, _) = Make(null, null, Item(ServiceB, Area1, active: false));
        Assert.Equal("VALIDATION", (await Fails(service, Request(Line(ServiceB, Area1)))).Code);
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
        var resend = await service.Update(Staff, "BG-000001", Edit("  Sửa đơn giá  ", Line(ServiceA, price: 90), Line(ServiceB, Area1)), default);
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
        Assert.Equal("PRICE_LIST_EXISTS", (await EditFails(service, Edit("Lý do", Line(ServiceA), Line(ServiceB, Area1)))).Code);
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
        Assert.Equal("VALIDATION", (await EditFails(service, Edit("Lý do", Line(ServiceA), Line(ServiceB, Area1)))).Code);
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
        public Task<DateOnly> ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
        public Task<DateOnly> ResolveAppendixEndAsync(Guid parentId, string status, DateOnly from, DateOnly? until, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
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
        public (string? Code, DateOnly? From, DateOnly? To, IReadOnlyList<WorkingPriceLine> Lines)? Working { get; private set; }
        public Task<(string Code, int Version)> SaveWorkingDraftAsync(Actor actor, Guid contractId, string? code, int? baseVersion, DateOnly? from, DateOnly? to, IReadOnlyList<WorkingPriceLine> lines, CancellationToken ct)
        {
            Working = (code, from, to, lines);
            return Task.FromResult((code ?? "BG-000002", (baseVersion ?? 0) + 1));
        }
        public Task<PriceListView?> FindIncompleteDraftAsync(Actor actor, CancellationToken ct) => Task.FromResult(Editing);
        public Task DeleteDraftAsync(Actor actor, string code, CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> priceListIds, CancellationToken ct) => Task.FromResult(new PriceActivity(Sends, []));
        public Task RecordSendAsync(Guid priceListId, int version, QTKD.Domain.Entities.MailOutbox send, Func<Task>? deliver, CancellationToken ct) => throw new NotSupportedException();
        public Task RecordResponseAsync(Guid priceListId, int version, QTKD.Domain.Entities.PriceListCustomerResponse response, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct) => throw new NotSupportedException();
    }
}
