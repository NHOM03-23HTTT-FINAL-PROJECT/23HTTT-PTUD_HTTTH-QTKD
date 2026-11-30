using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class BoardDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Member = new(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "TV");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeRepository(IReadOnlyList<BoardTaskRow> assigned, IReadOnlyList<BoardResultRow> results) : IBoardDashboardRepository
    {
        public Task<IReadOnlyList<BoardTaskRow>> AssignedAsync(Guid member, CancellationToken ct) => Task.FromResult(assigned);
        public Task<IReadOnlyList<BoardWaitingRow>> WaitingAsync(Guid member, bool chair, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BoardWaitingRow>>(
            [
                new("Step", "Contract", Guid.NewGuid(), "HD-9", "K", 5m, "NotStarted", null, Now.AddDays(-1)),
                .. chair ? [new BoardWaitingRow("Step", "Contract", Guid.NewGuid(), "HD-8", "K", 5m, "Pending", "A", Now.AddDays(-5))] : Array.Empty<BoardWaitingRow>(),
            ]);
        public Task<IReadOnlyList<BoardOverviewRow>> OverviewAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BoardOverviewRow>>([new("Contract", "Active", 4)]);
        public Task<IReadOnlyList<BoardResultRow>> ResultsAsync(Guid member, CancellationToken ct) => Task.FromResult(results);
        public Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountingStepRow>>([new("Rà soát pháp lý", "Completed", "A", Now), new("Phê duyệt", "Reviewing", "B", null)]);
    }

    private static BoardTaskRow Row(string kind, string type, string code, string state, int daysAgo, string? period = null) =>
        new(kind, type, Guid.NewGuid(), code, period, "Khách hàng", 10m, state, Now.AddDays(-daysAgo), null, null);

    private static Task<BoardDashboard> Get(IReadOnlyList<BoardTaskRow>? assigned = null, IReadOnlyList<BoardResultRow>? results = null,
        Actor? actor = null) =>
        new BoardDashboardService(new FakeRepository(assigned ?? [], results ?? []), new FakeClock()).Get(actor ?? Member, default);

    [Fact]
    public async Task Only_the_board_can_open_the_dashboard()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Get(actor: new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV")));

        Assert.Equal("FORBIDDEN", error.Code);
    }

    [Fact]
    public async Task Assigned_work_is_counted_by_the_action_it_needs()
    {
        var result = await Get(
        [
            Row("Approval", "Contract", "HD-1", "Pending", 5),
            Row("Approval", "Contract", "HD-2", "Reviewing", 4),
            Row("Approval", "PriceList", "BG-1", "Pending", 3),
            Row("Signing", "PaymentStatement", "HD-3", "Signing", 2, "2026-10"),
            Row("Cancel", "CancelRequest", "HD-4", "Pending", 1),
        ]);

        Assert.Equal((1, 1, 2), (result.Counts.ToSign, result.Counts.PendingAccept, result.Counts.Reviewing));
        Assert.Equal(["board-accept", "board-approve", "price-approve", "pay-company-sign", "cancel-review"], result.Tasks.Select(t => t.PrimaryAction));
        Assert.Equal("T10/2026 · HD-3", result.Tasks[3].Code);
        Assert.Equal(["HD-1", "HD-2"], result.PendingContracts.Select(c => c.Code));
        Assert.Equal("HD-1", result.Progress!.Code);
        Assert.True(Assert.Single(result.Waiting).Unassigned);
    }

    [Fact]
    public async Task Chair_assigns_unassigned_documents_and_sees_overdue_ones_waiting()
    {
        var result = await Get([Row("Approval", "Contract", "HD-1", "Reviewing", 9)],
            actor: new(Guid.NewGuid(), "BoardChair", Guid.NewGuid(), "TGD"));

        Assert.Equal(["HD-9", "HD-1"], result.Tasks.Select(t => t.Code));
        Assert.Equal(("board-assign", "board-self-assign"), (result.Tasks[0].PrimaryAction, result.Tasks[0].SecondaryAction));
        Assert.Equal("Tự nhận", result.Tasks[1].Assignment);
        Assert.Equal(1, result.Counts.PendingAssign);
        Assert.Equal("HD-9", Assert.Single(result.Unassigned).Code);
        Assert.Equal("Chờ tiếp nhận quá ngưỡng", Assert.Single(result.Waiting).Step);
        Assert.Single(result.Overview);
    }

    private static BoardResultRow Result(string decision, DateTime at, string status = "Approved", int round = 1, int latestRound = 1) =>
        new("Contract", "HD-1", null, "K", decision, null, at, "T", status, round, latestRound);

    [Fact]
    public async Task Resubmitted_documents_leave_the_negative_count_but_stay_in_history()
    {
        BoardResultRow[] results =
        [
            Result("RequestRevision", Now, "RevisionRequested"),
            Result("RequestRevision", Now.AddDays(-1), "UnderReview", latestRound: 2),
        ];

        Assert.Equal(1, (await Get(results: results)).Counts.NegativeThisMonth);
        var history = await new BoardDashboardService(new FakeRepository([], results), new FakeClock()).History(Member, default);
        Assert.Equal([(true, "revision-requested"), (false, "under-review")], history.Select(h => (h.StillOpen, h.Status)));
    }

    [Fact]
    public async Task Month_counts_separate_approvals_from_returns()
    {
        var result = await Get(results: [Result("Approve", Now), Result("Reject", Now.AddDays(-1), "Rejected"), Result("Approve", Now.AddMonths(-1))]);

        Assert.Equal((1, 1), (result.Counts.ApprovedThisMonth, result.Counts.NegativeThisMonth));
        Assert.Null(result.Progress);
    }
}
