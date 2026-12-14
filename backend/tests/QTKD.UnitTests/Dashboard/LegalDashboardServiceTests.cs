using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class LegalDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Legal = new(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "NV");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeRepository(IReadOnlyList<LegalTaskRow> assigned, IReadOnlyList<LegalWaitingRow> waiting,
        IReadOnlyList<LegalConclusionRow> conclusions) : ILegalDashboardRepository
    {
        public Task<IReadOnlyList<LegalTaskRow>> AssignedAsync(Guid reviewer, CancellationToken ct) => Task.FromResult(assigned);
        public Task<IReadOnlyList<LegalWaitingRow>> WaitingAsync(Guid reviewer, bool manager, CancellationToken ct) => Task.FromResult(waiting);
        public Task<IReadOnlyList<LegalConclusionRow>> ConclusionsAsync(Guid reviewer, CancellationToken ct) => Task.FromResult(conclusions);
    }

    private static LegalConclusionRow Conclusion(string code, string decision, string? comment, DateTime at, int round = 1,
        string status = "UnderReview", int latestRound = 1) =>
        new(code, decision, comment, at, "Contract", "T", "K", 10m, status, round, 2, 3, at.AddDays(-1), null, null, null, "Bãi A|Bãi B", latestRound);

    private static LegalDashboardService Service(IReadOnlyList<LegalTaskRow>? assigned = null,
        IReadOnlyList<LegalWaitingRow>? waiting = null, IReadOnlyList<LegalConclusionRow>? conclusions = null) =>
        new(new FakeRepository(assigned ?? [], waiting ?? [], conclusions ?? []), new FakeClock());

    [Fact]
    public async Task Only_the_legal_department_can_open_the_dashboard()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().Get(new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV"), default));

        Assert.Equal("FORBIDDEN", error.Code);
    }

    [Fact]
    public async Task Assigned_steps_become_tasks_by_state_and_unassigned_documents_wait()
    {
        var result = await Service(
            [new(Guid.NewGuid(), "HD-1", "K", "Contract", 10m, "Pending", Now.AddDays(-5)),
             new(Guid.NewGuid(), "BB-1", "K", "TerminationRecord", 0m, "Reviewing", Now.AddDays(-1))],
            [new(Guid.NewGuid(), "HD-2", "K", "Contract", "Rà soát pháp lý", "NotStarted", null, Now.AddDays(-1))]).Get(Legal, default);

        Assert.Equal((1, 1), (result.Counts.PendingAccept, result.Counts.Reviewing));
        Assert.Equal(["legal-accept", "legal-review"], result.Tasks.Select(t => t.PrimaryAction));
        Assert.Equal(("TerminationDocument", "Biên bản chấm dứt"), (result.Tasks[1].RecordType, result.Tasks[1].RecordLabel));
        Assert.True(Assert.Single(result.Waiting).Unassigned);
    }

    [Fact]
    public async Task Price_lists_are_reviewed_from_the_same_queue_as_documents()
    {
        var priceListId = Guid.NewGuid();
        var result = await Service(
            [new(priceListId, "BG-1", "K", "PriceList", 0m, "Pending", Now.AddDays(-2))],
            [new(Guid.NewGuid(), "BG-2", "K", "PriceList", "Rà soát pháp lý", "NotStarted", null, Now.AddDays(-1))]).Get(Legal, default);

        var task = Assert.Single(result.Tasks);
        Assert.Equal(("PriceList", "Bảng giá", "legal-accept", priceListId.ToString()), (task.RecordType, task.RecordLabel, task.PrimaryAction, task.Ref));
        Assert.Equal("Bảng giá", Assert.Single(result.Waiting).RecordLabel);
    }

    [Fact]
    public async Task Manager_gets_unassigned_and_overdue_documents_as_tasks()
    {
        LegalWaitingRow Waiting(string code, string state, string? person, int days) =>
            new(Guid.NewGuid(), code, "K", "Contract", "Rà soát pháp lý", state, person, Now.AddDays(-days));

        var result = await Service(
            [new(Guid.NewGuid(), "HD-1", "K", "Contract", 10m, "Pending", Now.AddDays(-9))],
            [Waiting("HD-2", "NotStarted", null, 1), Waiting("HD-3", "Pending", "A", 7), Waiting("HD-4", "Pending", "A", 1), Waiting("HD-5", "Reviewing", "B", 7)])
            .Get(new(Guid.NewGuid(), "LegalManager", Guid.NewGuid(), "TP"), default);

        Assert.Equal(["HD-2", "HD-1", "HD-3"], result.Tasks.Select(t => t.Code));
        Assert.Equal(("legal-assign", "legal-self-assign"), (result.Tasks[0].PrimaryAction, result.Tasks[0].SecondaryAction));
        Assert.Equal("Tự nhận", result.Tasks[1].Assignment);
        Assert.Equal(1, result.Counts.PendingAssign);
        Assert.Equal(["HD-5", "HD-4"], result.Waiting.Select(w => w.Code));
    }

    [Fact]
    public async Task Month_counts_start_at_midnight_in_Vietnam_and_only_five_conclusions_are_listed()
    {
        var firstOfMonth = new DateTime(2026, 10, 31, 17, 0, 0, DateTimeKind.Utc);
        var result = await Service(conclusions:
        [
            Conclusion("HD-1", "Approve", null, firstOfMonth),
            Conclusion("HD-2", "Reject", "Lý do", Now, status: "Rejected"),
            Conclusion("HD-3", "RequestRevision", null, firstOfMonth.AddMinutes(-1)),
            .. Enumerable.Range(4, 4).Select(i => Conclusion($"HD-{i}", "Approve", null, Now.AddMonths(-2))),
        ]).Get(Legal, default);

        Assert.Equal((2, 1), (result.Counts.ReviewedThisMonth, result.Counts.NegativeThisMonth));
        Assert.Equal(5, result.Conclusions.Count);
        Assert.Equal("HD-2", result.Conclusions[0].Code);
    }

    [Fact]
    public async Task Negative_count_only_includes_contracts_still_stopped_at_that_conclusion()
    {
        var service = Service(conclusions:
        [
            Conclusion("HD-1", "RequestRevision", null, Now, status: "RevisionRequested"),
            Conclusion("HD-2", "RequestRevision", null, Now, latestRound: 2),
            Conclusion("HD-3", "RequestRevision", null, Now, status: "RevisionRequested", latestRound: 2),
            Conclusion("HD-4", "Reject", null, Now, status: "Cancelled"),
        ]);

        var counts = (await service.Get(Legal, default)).Counts;

        Assert.Equal((4, 0, 1), (counts.ReviewedThisMonth, counts.ApprovedThisMonth, counts.NegativeThisMonth));
        Assert.Equal(["HD-1"], (await service.History(Legal, default)).Where(r => r.StillOpen).Select(r => r.Code));
    }

    [Fact]
    public async Task History_keeps_every_round_of_the_same_contract_newest_first()
    {
        var result = await Service(conclusions: [Conclusion("HD-1", "RequestRevision", "Bổ sung", Now.AddDays(-3)), Conclusion("HD-1", "Approve", null, Now, 2, latestRound: 2)])
            .History(Legal, default);

        Assert.Equal([("approve", 2), ("revision", 1)], result.Select(r => (r.Decision, r.RoundNo)));
        Assert.Equal("under-review", result[0].Status);
        Assert.Equal(["Bãi A", "Bãi B"], result[0].Areas);
    }
}
