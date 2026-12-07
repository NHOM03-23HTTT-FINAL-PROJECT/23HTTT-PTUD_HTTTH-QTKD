using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class SalesManagerDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Department = Guid.NewGuid();
    private static readonly Actor Manager = new(Guid.NewGuid(), "SalesManager", Department, "TP", Department);

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeRepository(IReadOnlyList<SalesTaskRow> tasks, IReadOnlyList<SalesWaitingRow> waiting) : ISalesManagerDashboardRepository
    {
        public Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid manager, CancellationToken ct) => Task.FromResult(tasks);
        public Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid department, CancellationToken ct) => Task.FromResult(waiting);
        public Task<IReadOnlyList<SalesStatusCountRow>> StatusCountsAsync(Guid department, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SalesStatusCountRow>>([new("Draft", 6), new("Active", 41), new("Cancelled", 9)]);
        public Task<IReadOnlyList<SalesSuspendedRow>> SuspendedAsync(Guid department, int size, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SalesSuspendedRow>>([new("KH-1", "Vận tải Hoàng Long", "Chậm thanh toán", Now, 2)]);
    }

    private sealed class FakeContracts(params ContractListItem[] expiring) : IContractManagementRepository
    {
        public Task<ContractPage> ListAsync(Actor actor, ContractQuery query, CancellationToken ct) =>
            Task.FromResult(new ContractPage { Total = expiring.Length, Items = expiring });
        public Task<ContractCatalog> CatalogAsync(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<ContractFilters> FiltersAsync(Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<ContractRecord?> LockAsync(Actor actor, string code, CancellationToken ct) => throw new NotSupportedException();
        public Task<JsonObject> TransactionAsync(Func<Task<JsonObject>> action, CancellationToken ct) => throw new NotSupportedException();
        public Task<ContractReferences> LockReferencesAsync(Actor actor, ContractDraft draft, CancellationToken ct) => throw new NotSupportedException();
        public Task<string> SaveDraftAsync(Guid? id, Actor actor, ContractDraft draft, decimal value, string customerSnapshot, CancellationToken ct) => throw new NotSupportedException();
        public Task CancelAsync(Guid id, Guid actorId, string reason, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasSignedAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasRunningSigningAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<CancellationApprovers> ApproversAsync(Guid departmentId, CancellationToken ct) => throw new NotSupportedException();
        public Task AddCancellationAsync(ContractRecord current, Actor actor, string party, string reason, Guid sales, Guid? board, CancellationToken ct) => throw new NotSupportedException();
        public Task<CancellationState?> LockCancellationAsync(Guid contractId, Guid requestId, CancellationToken ct) => throw new NotSupportedException();
        public Task DecideCancellationAsync(Guid requestId, bool sales, bool approved, string reason, string status, CancellationToken ct) => throw new NotSupportedException();
        public Task StopApprovalRoundsAsync(Guid contractId, string code, CancellationToken ct) => throw new NotSupportedException();
        public Task QueueDeliveryAsync(Guid contractId, Guid requestId, string destination, string payload, CancellationToken ct) => throw new NotSupportedException();
        public Task AddFileAsync(Guid contractId, Actor actor, StagedContractFile file, CancellationToken ct) => throw new NotSupportedException();
        public Task<FileMetadata?> FileAsync(Guid contractId, Guid fileId, CancellationToken ct) => throw new NotSupportedException();
        public Task RemoveFileAsync(Guid contractId, Guid fileId, CancellationToken ct) => throw new NotSupportedException();
    }

    private static SalesTaskRow Row(string type, string code, string kind, int daysAgo) =>
        new(type, code, "Tên", "Khách hàng", kind, null, Now.AddDays(-daysAgo), null);

    private static SalesManagerDashboardService Service(IReadOnlyList<SalesTaskRow> tasks, IReadOnlyList<SalesWaitingRow>? waiting = null, params ContractListItem[] expiring) =>
        new(new FakeRepository(tasks, waiting ?? []), new FakeContracts(expiring), new FakeClock());

    [Fact]
    public async Task Expiring_contract_comes_first_then_oldest_review_work()
    {
        var expiring = new ContractListItem { Code = "HD-9", Title = "T", CustomerName = "K", EffectiveTo = DateOnly.FromDateTime(Now).AddDays(10), UpdatedAt = Now.AddDays(-30) };
        var result = await Service([Row("Contract", "HD-1", "Review", 1), Row("PriceList", "BG-1", "PriceReview", 4), Row("Contract", "HD-2", "Accept", 2)], null, expiring).Get(Manager, default);

        Assert.Equal(["HD-9", "BG-1", "HD-2", "HD-1"], result.Tasks.Select(t => t.Code));
        Assert.Equal(10, result.Tasks[0].DueInDays);
        Assert.Equal(new SalesManagerCounts(PendingAccept: 1, Reviewing: 1, PriceReview: 1, LaterStep: 0, SuspendedCustomers: 2, Expiring: 1), result.Counts);
    }

    [Fact]
    public async Task Later_step_counts_only_contracts_and_appendices_and_withdraw_is_never_offered()
    {
        var waiting = new SalesWaitingRow[]
        {
            new("Contract", "HD-1", "T", "K", "Review", "UnderReview", "Rà soát pháp lý", "Người duyệt", Now.AddDays(-2)),
            new("Appendix", "PL-1", "T", "K", "Review", "UnderReview", "Phê duyệt", null, Now.AddDays(-3)),
            new("PriceList", "BG-1", "T", "K", "Review", "Submitted", "Ban Giám đốc", "BGĐ", Now.AddDays(-1)),
            new("Contract", "HD-2", "T", "K", "Revision", "RevisionRequested", "Nhân viên Kinh doanh", "NV", Now.AddDays(-4)),
        };
        var result = await Service([], waiting).Get(Manager, default);

        Assert.Equal(2, result.Counts.LaterStep);
        Assert.All(result.Waiting, w => Assert.False(w.CanWithdraw));
        Assert.True(result.Waiting.Single(w => w.Code == "PL-1").Unassigned);
    }

    [Fact]
    public async Task Contracts_by_status_follow_the_screen_order_and_default_to_zero()
    {
        var result = await Service([]).Get(Manager, default);

        Assert.Equal(["draft", "submitted", "under-review", "revision-requested", "approved", "active"], result.ContractsByStatus.Select(s => s.Status));
        Assert.Equal([6, 0, 0, 0, 0, 41], result.ContractsByStatus.Select(s => s.Count));
    }

    [Fact]
    public async Task Only_sales_manager_can_read_the_dashboard()
    {
        var staff = new Actor(Guid.NewGuid(), "SalesStaff", Department, "NV");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service([]).Get(staff, default));
        Assert.Equal(403, error.Status);
    }
}
