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
    public async Task Valid_request_saves_a_draft()
    {
        var (service, repo) = Make();
        await service.Create(Staff, "HD-1", Request(Line(ServiceA), Line(ServiceB, Area1)), default);
        Assert.Equal(2, repo.Saved!.Count);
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
        foreach (var status in new[] { "Draft", "Approved", "Active", "Cancelled", "Expired" })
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

    private sealed class FakeEffectivity : IAppendixEffectivity
    {
        public Task<DateOnly> EffectiveEndAsync(Guid parentId, DateOnly at, CancellationToken ct) => Task.FromResult(new DateOnly(2026, 12, 31));
        public Task ValidateDraftAsync(Guid parentId, Guid? excludingAppendixId, AppendixDraft draft, CancellationToken ct) => Task.CompletedTask;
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
        public Task<PriceListView?> GetAsync(Actor actor, string code, CancellationToken ct) => Task.FromResult<PriceListView?>(Existing(PriceListStatus.Draft));
        public async Task<string> CreateDraftAsync(Actor actor, Guid contractId, DateOnly from, DateOnly to, IReadOnlyList<NewPriceLine> lines, Func<Task> validate, CancellationToken ct)
        {
            await validate();
            Saved = lines;
            return "BG-000001";
        }
        public Task<IReadOnlyList<PriceListView>> ListAsync(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<CustomerContact> CustomerContactAsync(string customerCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceActivity> ActivityAsync(IReadOnlyCollection<Guid> priceListIds, CancellationToken ct) => throw new NotSupportedException();
        public Task RecordSendAsync(Guid priceListId, int version, QTKD.Domain.Entities.MailOutbox send, Func<Task>? deliver, CancellationToken ct) => throw new NotSupportedException();
        public Task RecordResponseAsync(Guid priceListId, int version, QTKD.Domain.Entities.PriceListCustomerResponse response, CancellationToken ct) => throw new NotSupportedException();
        public Task<PriceListResponse?> ResponseAsync(Guid priceListId, Guid responseId, CancellationToken ct) => throw new NotSupportedException();
    }
}
