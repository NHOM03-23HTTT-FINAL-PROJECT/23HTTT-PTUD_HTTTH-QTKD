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

    private static AccountingStatementRow Statement(string status, Guid? assignee = null, DateTime? confirmed = null, string? signing = null, Guid? createdBy = null, string step = "Duyệt kế toán", bool unassigned = false) =>
        new(Guid.NewGuid(), "HD-000001", "Khách hàng", "2026-10", 100m, status, Now.AddDays(-2), confirmed, null, null, null,
            assignee is null && !unassigned ? null : step, assignee, null, null, null, signing, null, null, createdBy ?? Accountant.Id, "BTT-2026-000001");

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
            [new(Guid.NewGuid(), "HD-000002", "K", "2026-10", false, Now.AddDays(-1), Guid.NewGuid()), new(Guid.NewGuid(), "HD-000003", "K", "2026-10", true, Now.AddDays(-5), Guid.NewGuid())],
            [Statement("Revision"), Statement("Approved", signing: "Failed"), Statement("Approved"), Statement("Signed"), Statement("Issued")]);

        Assert.Equal(new AccountingCounts(PriceWarnings: 1, ToCreate: 1, NeedsFix: 2, ToSign: 1, ToIssue: 1), result.Counts);
        Assert.Equal("PriceMissing", result.Tasks[0].Kind);
        Assert.Equal("T10/2026 · HD-000002", result.Tasks[0].Code);
        Assert.Equal(6, result.Tasks.Count);
    }

    [Fact]
    public async Task Tasks_carry_what_their_page_needs()
    {
        var contractId = Guid.NewGuid();
        var result = await Get([new(Guid.NewGuid(), "HD-000003", "K", "2026-10", true, Now, contractId)], [Statement("Reconciled")]);

        var create = result.Tasks.Single(t => t.Kind == "ToBill");
        Assert.Equal((contractId, "2026-10"), (create.ContractId!.Value, create.BillingPeriod));
        Assert.Equal("BTT-2026-000001", result.Tasks.Single(t => t.Kind == "Submit").PaymentCode);
    }

    [Fact]
    public async Task Statements_at_someone_else_step_are_waiting_and_not_tasks()
    {
        var result = await Get(
            statements: [Statement("Calculated"), Statement("Calculated", confirmed: Now), Statement("Submitted", Accountant.Id), Statement("Submitted", Guid.NewGuid()), Statement("Signing", signing: "Signing")],
            changes: [new(Guid.NewGuid(), "HD-000001", "K", "2026-09", "Pending", Now, Accountant.Id, "BTT-2026-000002")]);

        Assert.Equal(["Approve", "Reconcile"], result.Tasks.Select(t => t.Kind).Order());
        var approve = result.Tasks.Single(t => t.Kind == "Approve");
        Assert.Equal(("Giao cho tôi", "Bước duyệt đầu · Phòng Kế toán", "pay-approve"), (approve.Assignment, approve.StatusNote, approve.PrimaryAction));
        Assert.Equal(4, result.Waiting.Count);
    }

    private static readonly Actor Chief = new(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "KTT");

    [Fact]
    public async Task Chief_accountant_gets_statements_to_assign_and_own_work_only()
    {
        var result = await Get(
            statements: [Statement("Submitted", unassigned: true), Statement("Submitted", Chief.Id), Statement("Signed", createdBy: Chief.Id),
                Statement("Signed"), Statement("Revision")],
            actor: Chief);

        Assert.Equal(["Approve", "Assign", "ToIssue"], result.Tasks.Select(t => t.Kind).Order());
        var assign = result.Tasks.Single(t => t.Kind == "Assign");
        Assert.Equal(("Chờ phân công", "assign"), (assign.Assignment, assign.PrimaryAction));
        Assert.Equal((1, 1, 0), (result.Counts.ToAssign, result.Counts.ToIssue, result.Counts.NeedsFix));
    }

    [Fact]
    public async Task Chief_accountant_does_not_get_unbilled_periods_as_tasks()
    {
        var result = await Get(
            [new(Guid.NewGuid(), "HD-000002", "K", "2026-10", false, Now, Guid.NewGuid()), new(Guid.NewGuid(), "HD-000003", "K", "2026-10", true, Now, Guid.NewGuid())],
            actor: Chief);

        Assert.Empty(result.Tasks);
        Assert.Equal((1, 1), (result.Counts.ToCreate, result.Counts.PriceWarnings));
    }
}
