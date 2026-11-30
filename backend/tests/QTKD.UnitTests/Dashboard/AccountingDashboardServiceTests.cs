using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class AccountingDashboardServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 23, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Accountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "NV");

    private sealed class FakeClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    private sealed class FakeRepository(IReadOnlyList<AccountingPeriodRow> periods, IReadOnlyList<AccountingStatementRow> statements,
        IReadOnlyList<AccountingChangeRow> changes) : IAccountingDashboardRepository
    {
        public Task<IReadOnlyList<AccountingPeriodRow>> UnbilledPeriodsAsync(CancellationToken ct) => Task.FromResult(periods);
        public Task<IReadOnlyList<AccountingStatementRow>> StatementsAsync(CancellationToken ct) => Task.FromResult(statements);
        public Task<IReadOnlyList<AccountingChangeRow>> ChangeRequestsAsync(CancellationToken ct) => Task.FromResult(changes);
        public Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid statementId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AccountingStepRow>>([new("Duyệt kế toán", "Completed", "A", Now), new("Phê duyệt", "Pending", "B", null)]);
    }

    private static AccountingStatementRow Statement(string status, Guid? assignee = null, DateTime? confirmed = null, string? signing = null) =>
        new(Guid.NewGuid(), "HD-000001", "Khách hàng", "2026-10", 100m, status, Now.AddDays(-2), confirmed, null, null, null,
            assignee is null ? null : "Duyệt kế toán", assignee, null, null, null, signing, null, null);

    private static Task<AccountingDashboard> Get(IReadOnlyList<AccountingPeriodRow>? periods = null,
        IReadOnlyList<AccountingStatementRow>? statements = null, IReadOnlyList<AccountingChangeRow>? changes = null, Actor? actor = null) =>
        new AccountingDashboardService(new FakeRepository(periods ?? [], statements ?? [], changes ?? []), new FakeClock())
            .Get(actor ?? Accountant, default);

    [Fact]
    public async Task Only_accountants_can_open_the_dashboard()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Get(actor: new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "NV")));

        Assert.Equal("FORBIDDEN", error.Code);
    }

    [Fact]
    public async Task Counts_cards_from_locked_periods_and_statement_states()
    {
        var result = await Get(
            [new(Guid.NewGuid(), "HD-000002", "K", "2026-10", false, Now.AddDays(-1)), new(Guid.NewGuid(), "HD-000003", "K", "2026-10", true, Now.AddDays(-5))],
            [Statement("Revision"), Statement("Approved", signing: "Failed"), Statement("Approved"), Statement("Signed"), Statement("Issued")]);

        Assert.Equal(new AccountingCounts(PriceWarnings: 1, ToCreate: 1, NeedsFix: 2, ToSign: 1, ToIssue: 1), result.Counts);
        Assert.Equal("PriceMissing", result.Tasks[0].Kind);
        Assert.Equal("T10/2026 · HD-000002", result.Tasks[0].Code);
        Assert.Equal(6, result.Tasks.Count);
    }

    [Fact]
    public async Task Statements_at_someone_else_step_are_waiting_and_not_tasks()
    {
        var result = await Get(
            statements: [Statement("Calculated"), Statement("Calculated", confirmed: Now), Statement("Submitted", Accountant.Id), Statement("Submitted", Guid.NewGuid()), Statement("Signing", signing: "Signing")],
            changes: [new(Guid.NewGuid(), "HD-000001", "K", "2026-09", "Pending", Now)]);

        Assert.Equal(["Approve", "Reconcile"], result.Tasks.Select(t => t.Kind).Order());
        var approve = result.Tasks.Single(t => t.Kind == "Approve");
        Assert.Equal(("Giao cho tôi", "Bước duyệt đầu · Phòng Kế toán", "pay-approve"), (approve.Assignment, approve.StatusNote, approve.PrimaryAction));
        Assert.Equal(4, result.Waiting.Count);
    }
}
