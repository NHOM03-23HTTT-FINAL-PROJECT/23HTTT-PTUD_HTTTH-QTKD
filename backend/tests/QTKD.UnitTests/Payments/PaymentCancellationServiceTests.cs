using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Payments;

public sealed class PaymentCancellationServiceTests
{
    private static readonly Guid Id = Guid.NewGuid();

    private sealed class Repository : IPaymentCancellationRepository
    {
        public PaymentStatus Status = PaymentStatus.Draft;
        public CancellationRequestRow[] Requests = [];
        public bool PendingRevision;
        public bool Succeeds = true;
        public bool InScope = true;
        public HashSet<string> Revoked = [];
        public Guid? ScopedAccountant;
        public PaymentStatementFilter? Filter;
        public (string Code, string Reason)? Requested;
        public (Guid Request, bool Approve, string Comment)? Decided;

        private PaymentStatementRow Row => new(Id, "HD-001", "Công ty Alpha", "2026-10", 1_000, Status, DateTime.UnixEpoch, null,
            Requests.Any(r => r.Status == ChangeRequestStatus.Pending), PendingRevision, null);

        public Task<(PaymentStatementRow[] Items, int Total)> SearchAsync(PaymentStatementFilter filter, CancellationToken ct)
        { Filter = filter; return Task.FromResult((new[] { Row }, 1)); }
        public Task<PaymentStatementRow?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<PaymentStatementRow?>(id == Id ? Row : null);
        public Task<bool> InScopeAsync(Guid accountantId, Guid id, CancellationToken ct) => Task.FromResult(InScope);
        public Task<bool> HasPermissionAsync(Guid user, string permission, CancellationToken ct) => Task.FromResult(!Revoked.Contains(permission));
        public Task<CancellationRequestRow[]> RequestsAsync(Guid id, CancellationToken ct) => Task.FromResult(Requests);
        public Task<PendingCancellationRow[]> PendingAsync(CancellationToken ct) =>
            Task.FromResult(Requests.Where(r => r.Status == ChangeRequestStatus.Pending)
                .Select(r => new PendingCancellationRow(r.Id, Row, r.Reason, r.RequestedBy, r.RequestedAt)).ToArray());
        public Task<RunningStepRow?> RunningStepAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<RunningStepRow?>(Status == PaymentStatus.Submitted ? new("Giám đốc", "Giám đốc A", ApprovalStepStatus.Pending) : null);
        public Task<RunningSigningRow?> RunningSigningAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<RunningSigningRow?>(Status == PaymentStatus.Signing ? new(SigningStatus.Signing, DateTime.UnixEpoch, "Khách", null) : null);
        public Task<bool> HasPendingCancellationAsync(Guid id, CancellationToken ct) => Task.FromResult(Row.PendingCancellation);
        public Task<Guid?> RequestAsync(Actor actor, Guid id, PaymentStatus[] from, string code, string reason, CancellationToken ct, Guid? scopedAccountant = null)
        { Requested = (code, reason); ScopedAccountant = scopedAccountant; return Task.FromResult<Guid?>(Succeeds ? Guid.NewGuid() : null); }
        public Task<bool> DecideAsync(Actor actor, Guid id, Guid request, PaymentStatus[] from, bool approve, string code, string comment, CancellationToken ct)
        { Decided = (request, approve, comment); return Task.FromResult(Succeeds); }
    }

    private static Actor As(string role) => new(Guid.NewGuid(), role, Guid.NewGuid(), role);
    private static readonly Actor Accountant = As("Accountant"), Manager = As("AccountingManager"), Member = As("BoardMember"), Chair = As("BoardChair");

    private static CancellationRequestRow Request(ChangeRequestStatus status) =>
        new(Guid.NewGuid(), "Không còn dùng", status, "Kế toán", DateTime.UnixEpoch, null, null, null);

    private static async Task<BusinessException> Fails(Func<Task> act) => await Assert.ThrowsAsync<BusinessException>(act);

    [Theory]
    [InlineData("SalesStaff")]
    [InlineData("LegalStaff")]
    [InlineData("SystemAdmin")]
    public async Task Other_roles_cannot_read_statements(string role)
    {
        var service = new PaymentCancellationService(new Repository());
        Assert.Equal(403, (await Fails(() => service.Search(As(role), new(null, null, null, null, null), default))).Status);
        Assert.Equal(403, (await Fails(() => service.Get(As(role), Id, default))).Status);
    }

    [Theory]
    [InlineData(null, null, 15)]
    [InlineData("Unknown", null, 20)]
    [InlineData("cancelled", null, 20)]
    [InlineData(null, "2026-13", 20)]
    public async Task Search_rejects_invalid_queries(string? status, string? period, int size)
    {
        var service = new PaymentCancellationService(new Repository());
        var error = await Fails(() => service.Search(Accountant, new(null, status, period, 1, size), default));
        Assert.Equal("INVALID_QUERY", error.Code);
    }

    [Fact]
    public async Task Search_normalises_the_filter_and_names_the_statement()
    {
        var repository = new Repository();
        var page = await new PaymentCancellationService(repository).Search(Member, new("  HD-00 ", "Signed", "2026-10", 2, 10), default);
        Assert.Equal(new PaymentStatementFilter(PaymentStatus.Signed, "hd-00", "2026-10", 2, 10), repository.Filter);
        Assert.Equal("HD-001 kỳ 2026-10", page.Items.Single().Code);
    }

    [Fact]
    public async Task Search_passes_selected_statuses_and_order_to_the_repository()
    {
        var repository = new Repository();
        var service = new PaymentCancellationService(repository);
        await service.Search(Member, new(null, null, null, 2, 10, ["Draft", "Signed"], "total", true), default);
        Assert.Equal(new[] { PaymentStatus.Draft, PaymentStatus.Signed }, repository.Filter!.Statuses);
        Assert.Equal("total", repository.Filter.Sort);
        Assert.True(repository.Filter.Descending);
        Assert.Equal(2, repository.Filter.Page);
    }
    [Theory]
    [InlineData(PaymentStatus.Draft)]
    [InlineData(PaymentStatus.Calculated)]
    [InlineData(PaymentStatus.Reconciled)]
    [InlineData(PaymentStatus.Submitted)]
    [InlineData(PaymentStatus.Revision)]
    [InlineData(PaymentStatus.Approved)]
    [InlineData(PaymentStatus.Signing)]
    [InlineData(PaymentStatus.Signed)]
    public async Task Accountant_requests_cancellation_of_any_unissued_statement(PaymentStatus status)
    {
        var repository = new Repository { Status = status };
        var service = new PaymentCancellationService(repository);
        Assert.True((await service.Get(Accountant, Id, default)).CanRequestCancellation);
        await service.RequestCancellation(Accountant, Id, new("  Hợp đồng đã thanh lý  "), default);
        Assert.Equal(("HD-001 kỳ 2026-10", "Hợp đồng đã thanh lý"), repository.Requested);
    }

    [Theory]
    [InlineData(PaymentStatus.Issued)]
    [InlineData(PaymentStatus.Rejected)]
    [InlineData(PaymentStatus.Cancelled)]
    public async Task Closed_statements_cannot_be_requested_for_cancellation(PaymentStatus status)
    {
        var repository = new Repository { Status = status };
        var service = new PaymentCancellationService(repository);
        Assert.False((await service.Get(Accountant, Id, default)).CanRequestCancellation);
        var error = await Fails(() => service.RequestCancellation(Accountant, Id, new("Lý do"), default));
        Assert.Equal(("STATEMENT_NOT_CANCELLABLE", 409), (error.Code, error.Status));
        Assert.Null(repository.Requested);
    }

    [Fact]
    public async Task A_pending_cancellation_request_blocks_another()
    {
        var repository = new Repository { Status = PaymentStatus.Approved, Requests = [Request(ChangeRequestStatus.Pending)] };
        var service = new PaymentCancellationService(repository);
        Assert.False((await service.Get(Accountant, Id, default)).CanRequestCancellation);
        var error = await Fails(() => service.RequestCancellation(Accountant, Id, new("Lý do"), default));
        Assert.Equal(("CANCELLATION_PENDING", 409), (error.Code, error.Status));
    }

    [Fact]
    public async Task A_pending_revision_request_blocks_cancellation()
    {
        var repository = new Repository { Status = PaymentStatus.Approved, PendingRevision = true };
        var service = new PaymentCancellationService(repository);
        Assert.False((await service.Get(Accountant, Id, default)).CanRequestCancellation);
        var error = await Fails(() => service.RequestCancellation(Accountant, Id, new("Lý do"), default));
        Assert.Equal(("REVISION_PENDING", 409), (error.Code, error.Status));
    }

    [Fact]
    public async Task A_rejected_request_allows_a_new_one()
    {
        var repository = new Repository { Status = PaymentStatus.Signed, Requests = [Request(ChangeRequestStatus.Rejected)] };
        await new PaymentCancellationService(repository).RequestCancellation(Accountant, Id, new("Lý do mới"), default);
        Assert.NotNull(repository.Requested);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Request_requires_a_reason(string? reason)
    {
        var repository = new Repository();
        var error = await Fails(() => new PaymentCancellationService(repository).RequestCancellation(Accountant, Id, new(reason), default));
        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
        Assert.Null(repository.Requested);
    }

    [Fact]
    public async Task Request_rejects_a_reason_over_the_limit()
    {
        var reason = new string('x', PaymentCancellationService.MaxReasonLength + 1);
        var error = await Fails(() => new PaymentCancellationService(new Repository()).RequestCancellation(Accountant, Id, new(reason), default));
        Assert.Equal(400, error.Status);
    }

    [Fact]
    public async Task Chief_accountant_requests_cancellation_of_any_statement_in_the_department()
    {
        var repository = new Repository { Status = PaymentStatus.Approved, InScope = false };
        var service = new PaymentCancellationService(repository);
        await service.Search(Manager, new(null, null, null, null, null), default);
        Assert.Null(repository.Filter!.Accountant);
        Assert.True((await service.Get(Manager, Id, default)).CanRequestCancellation);
        await service.RequestCancellation(Manager, Id, new("Sai đơn giá"), default);
        Assert.Equal(("HD-001 kỳ 2026-10", "Sai đơn giá"), repository.Requested);
    }

    [Fact]
    public async Task Request_checks_the_accountant_scope_again_under_the_lock()
    {
        var repository = new Repository();
        var service = new PaymentCancellationService(repository);
        await service.RequestCancellation(Accountant, Id, new("Lý do"), default);
        Assert.Equal(Accountant.Id, repository.ScopedAccountant);
        await service.RequestCancellation(Manager, Id, new("Lý do"), default);
        Assert.Null(repository.ScopedAccountant);
    }

    [Fact]
    public async Task Action_flags_follow_the_current_grants()
    {
        var pending = Request(ChangeRequestStatus.Pending);
        var repository = new Repository { Status = PaymentStatus.Approved, Revoked = ["payments.cancel", "payments.cancel-approve"] };
        var service = new PaymentCancellationService(repository);
        Assert.False((await service.Get(Manager, Id, default)).CanRequestCancellation);
        repository.Requests = [pending];
        Assert.False((await service.Get(Member, Id, default)).CanDecide);
        repository.Revoked = [];
        Assert.True((await service.Get(Member, Id, default)).CanDecide);
    }

    [Fact]
    public async Task Accountant_searches_only_within_their_scope()
    {
        var repository = new Repository();
        await new PaymentCancellationService(repository).Search(Accountant, new(null, null, null, null, null), default);
        Assert.Equal(Accountant.Id, repository.Filter!.Accountant);
    }

    [Fact]
    public async Task Statement_outside_the_accountant_scope_reads_as_missing()
    {
        var repository = new Repository { InScope = false };
        var service = new PaymentCancellationService(repository);
        Assert.Equal(404, (await Fails(() => service.Get(Accountant, Id, default))).Status);
        Assert.Equal(404, (await Fails(() => service.RequestCancellation(Accountant, Id, new("Lý do"), default))).Status);
        Assert.Null(repository.Requested);
    }

    [Fact]
    public async Task Board_does_not_request_cancellation()
    {
        var error = await Fails(() => new PaymentCancellationService(new Repository()).RequestCancellation(Member, Id, new("Lý do"), default));
        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task Request_reports_a_state_change_during_the_write()
    {
        var repository = new Repository { Succeeds = false };
        var error = await Fails(() => new PaymentCancellationService(repository).RequestCancellation(Accountant, Id, new("Lý do"), default));
        Assert.Equal(("STATE_CHANGED", 409), (error.Code, error.Status));
    }

    [Fact]
    public async Task Missing_statement_is_not_found()
    {
        var error = await Fails(() => new PaymentCancellationService(new Repository()).Get(Accountant, Guid.NewGuid(), default));
        Assert.Equal(404, error.Status);
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    [InlineData("SalesManager")]
    public async Task Only_the_board_lists_pending_requests(string role)
    {
        var error = await Fails(() => new PaymentCancellationService(new Repository()).Pending(As(role), "Pending", default));
        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task Board_lists_pending_requests_with_requester_and_time()
    {
        var pending = Request(ChangeRequestStatus.Pending);
        var repository = new Repository { Status = PaymentStatus.Signing, Requests = [pending] };
        var item = (await new PaymentCancellationService(repository).Pending(Chair, "Pending", default)).Single();
        Assert.Equal((pending.Id, "HD-001 kỳ 2026-10", "Kế toán", DateTime.UnixEpoch), (item.RequestId, item.Statement.Code, item.RequestedBy, item.RequestedAt));
        Assert.Equal("INVALID_QUERY", (await Fails(() => new PaymentCancellationService(repository).Pending(Chair, "Approved", default))).Code);
    }

    [Fact]
    public async Task Detail_shows_the_running_step_and_signing_session()
    {
        var repository = new Repository { Status = PaymentStatus.Submitted };
        var service = new PaymentCancellationService(repository);
        Assert.Equal(new RunningStepItem("Giám đốc", "Giám đốc A", "Pending"), (await service.Get(Member, Id, default)).RunningStep);
        repository.Status = PaymentStatus.Signing;
        var detail = await service.Get(Member, Id, default);
        Assert.Null(detail.RunningStep);
        Assert.Equal("Signing", detail.RunningSigning!.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Board_member_or_chair_decides_a_pending_request(bool approve)
    {
        foreach (var actor in new[] { Member, Chair })
        {
            var pending = Request(ChangeRequestStatus.Pending);
            var repository = new Repository { Status = PaymentStatus.Signing, Requests = [pending] };
            var service = new PaymentCancellationService(repository);
            Assert.True((await service.Get(actor, Id, default)).CanDecide);
            await service.Decide(actor, Id, pending.Id, new(approve, "  Đồng ý theo đề nghị  "), default);
            Assert.Equal((pending.Id, approve, "Đồng ý theo đề nghị"), repository.Decided);
        }
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    [InlineData(false, null)]
    public async Task Decision_requires_a_comment(bool approve, string? comment)
    {
        var pending = Request(ChangeRequestStatus.Pending);
        var repository = new Repository { Status = PaymentStatus.Approved, Requests = [pending] };
        var error = await Fails(() => new PaymentCancellationService(repository).Decide(Member, Id, pending.Id, new(approve, comment), default));
        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
        Assert.Null(repository.Decided);
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    [InlineData("SalesManager")]
    public async Task Only_the_board_decides(string role)
    {
        var pending = Request(ChangeRequestStatus.Pending);
        var repository = new Repository { Status = PaymentStatus.Approved, Requests = [pending] };
        var error = await Fails(() => new PaymentCancellationService(repository).Decide(As(role), Id, pending.Id, new(true, "Ý kiến"), default));
        Assert.Equal(403, error.Status);
    }

    [Theory]
    [InlineData(ChangeRequestStatus.Approved)]
    [InlineData(ChangeRequestStatus.Rejected)]
    public async Task Already_decided_request_conflicts(ChangeRequestStatus status)
    {
        var decided = Request(status);
        var repository = new Repository { Status = PaymentStatus.Approved, Requests = [decided] };
        var error = await Fails(() => new PaymentCancellationService(repository).Decide(Member, Id, decided.Id, new(true, "Ý kiến"), default));
        Assert.Equal(("STEP_DONE", 409), (error.Code, error.Status));
        Assert.False((await new PaymentCancellationService(repository).Get(Member, Id, default)).CanDecide);
    }

    [Fact]
    public async Task A_concurrent_decision_conflicts()
    {
        var pending = Request(ChangeRequestStatus.Pending);
        var repository = new Repository { Status = PaymentStatus.Approved, Requests = [pending], Succeeds = false };
        var error = await Fails(() => new PaymentCancellationService(repository).Decide(Member, Id, pending.Id, new(false, "Ý kiến"), default));
        Assert.Equal(("STEP_DONE", 409), (error.Code, error.Status));
    }
}
