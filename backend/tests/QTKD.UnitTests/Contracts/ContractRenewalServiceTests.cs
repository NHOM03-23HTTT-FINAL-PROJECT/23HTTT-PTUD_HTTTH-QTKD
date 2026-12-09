using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Contracts.Renewals;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class ContractRenewalServiceTests
{
    private static readonly Guid Department = Guid.NewGuid();
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly Actor owner = new(Guid.NewGuid(), "SalesStaff", Department, "Nhân viên");
    private readonly Actor manager = new(Guid.NewGuid(), "SalesManager", Department, "Trưởng phòng", Department);
    private readonly FakeRepository repository = new();
    private readonly FakeStorage storage = new();

    public ContractRenewalServiceTests()
    {
        repository.Contract = new RenewalContract(Guid.NewGuid(), "HD-2026-001", "Khai thác bến", "KH-001", "Cảng Sao Biển", owner.Id, "Nhân viên",
            Department, "Active", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 31));
        repository.Manager = manager.Id;
    }

    private ContractRenewalService Service() => new(repository, storage, new Clock());

    private static RenewalProposalInput Input(bool submit = false, DateOnly? newEnd = null, bool overdue = false, int? version = null) =>
        new(newEnd ?? new DateOnly(2028, 12, 31), true, false, "Tăng đơn giá 4%", new DateOnly(2026, 12, 2), "Đặng Mỹ Linh",
            "Đồng ý gia hạn 2 năm", overdue, null, submit, version, null);

    private static Dictionary<string, string> FieldErrors(BusinessException error) =>
        (Dictionary<string, string>)error.Details!.GetType().GetProperty("fieldErrors")!.GetValue(error.Details)!;

    [Fact]
    public async Task Submitting_saves_a_pending_proposal_and_notifies_the_sales_manager()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);

        Assert.Equal(("GH-2026-001", RenewalProposalStatus.PendingDecision), (view.Code, view.Status));
        Assert.Contains(repository.Notifications, n => n.Recipient == manager.Id && n.Content.Contains("GH-2026-001"));
        Assert.Contains(repository.Audits, a => a == "RENEWAL_SUBMITTED");
    }

    [Fact]
    public async Task Draft_does_not_notify_the_manager()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(), [], CancellationToken.None);

        Assert.Equal(RenewalProposalStatus.Draft, view.Status);
        Assert.Empty(repository.Notifications);
    }

    [Fact]
    public async Task New_end_date_must_be_after_the_current_end_and_fields_are_reported()
    {
        var input = Input(newEnd: new DateOnly(2026, 12, 31)) with { ContactName = " ", DiscussedOn = null, OverdueDebt = null };

        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().CreateAsync(owner, "HD-2026-001", input, [], CancellationToken.None));

        var fields = FieldErrors(error);
        Assert.Equal("Ngày kết thúc mới phải sau ngày kết thúc hiện hành 31/12/2026.", fields["newEndDate"]);
        Assert.True(fields.ContainsKey("contactName") && fields.ContainsKey("discussedOn") && fields.ContainsKey("overdueDebt"));
        Assert.Empty(repository.Proposals);
    }

    [Fact]
    public async Task Only_one_open_proposal_per_contract()
    {
        await Service().CreateAsync(owner, "HD-2026-001", Input(), [], CancellationToken.None);

        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().CreateAsync(owner, "HD-2026-001", Input(), [], CancellationToken.None));

        Assert.Equal(("RENEWAL_OPEN_EXISTS", 409), (error.Code, error.Status));
    }

    [Fact]
    public async Task Contract_that_is_not_active_or_not_owned_is_refused_and_staged_files_are_discarded()
    {
        var file = new RenewalUpload(new MemoryStream([1]), "bien-ban.pdf", 1);
        var other = new Actor(Guid.NewGuid(), "SalesStaff", Department, "Khác");
        Assert.Equal("NOT_OWNER", (await Assert.ThrowsAsync<BusinessException>(() =>
            Service().CreateAsync(other, "HD-2026-001", Input(), [file], CancellationToken.None))).Code);

        repository.Contract = repository.Contract with { Status = "Expired" };
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().CreateAsync(owner, "HD-2026-001", Input(), [], CancellationToken.None));

        Assert.Equal("CONTRACT_NOT_ACTIVE", error.Code);
        Assert.Equal(1, storage.Discarded);
    }

    [Fact]
    public async Task Manager_of_another_department_cannot_decide_and_a_stale_version_conflicts()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);
        var outsider = new Actor(Guid.NewGuid(), "SalesManager", Guid.NewGuid(), "Khác", Guid.NewGuid());

        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DecideAsync(outsider, view.Code, new(view.Version, "approve", null, null), CancellationToken.None))).Status);
        Assert.Equal("CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DecideAsync(manager, view.Code, new(view.Version + 1, "approve", null, null), CancellationToken.None))).Code);
    }

    [Fact]
    public async Task Approval_keeps_the_contract_end_and_offers_the_renewal_appendix()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);

        var approved = await Service().DecideAsync(manager, view.Code, new(view.Version, "approve", null, null), CancellationToken.None);
        var seen = await Service().ProposalAsync(owner, view.Code, CancellationToken.None);

        Assert.Equal(RenewalProposalStatus.Approved, approved.Status);
        Assert.Equal(new DateOnly(2026, 12, 31), seen.CurrentEnd);
        Assert.True(seen.Actions.CreateAppendix);
        Assert.Contains(repository.Notifications, n => n.Recipient == owner.Id);
    }

    [Fact]
    public async Task Rejection_needs_a_reason_and_records_non_renewal_with_an_end_notice()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);
        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DecideAsync(manager, view.Code, new(view.Version, "reject", " ", null), CancellationToken.None));
        Assert.Equal("Nhập lý do không chấp thuận.", FieldErrors(missing)["comment"]);

        var rejected = await Service().DecideAsync(manager, view.Code, new(view.Version, "reject", "Không đạt sản lượng cam kết", null), CancellationToken.None);

        Assert.Equal(RenewalProposalStatus.Rejected, rejected.Status);
        var record = Assert.Single(repository.NonRenewals);
        Assert.Equal((NonRenewalReason.ManagerRejected, "Không đạt sản lượng cam kết"), (record.Reason, record.Note));
        Assert.Equal(1, repository.EndNotices);
    }

    [Fact]
    public async Task Payment_first_needs_overdue_debt_and_a_due_date()
    {
        var plain = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DecideAsync(manager, plain.Code, new(plain.Version, "require-payment", "Thanh toán trước", Today.AddDays(10)), CancellationToken.None));
        Assert.True(FieldErrors(error).ContainsKey("decision"));
        await Service().CancelAsync(owner, plain.Code, new(plain.Version, "Tạo lại"), CancellationToken.None);

        var overdue = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true, overdue: true), [], CancellationToken.None);
        var noComment = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().DecideAsync(manager, overdue.Code, new(overdue.Version, "approve", null, null), CancellationToken.None));
        Assert.True(FieldErrors(noComment).ContainsKey("comment"));
        var waiting = await Service().DecideAsync(manager, overdue.Code, new(overdue.Version, "require-payment", "Thanh toán trước", Today.AddDays(10)), CancellationToken.None);

        Assert.Equal((RenewalProposalStatus.AwaitingPayment, Today.AddDays(10)), (waiting.Status, waiting.PaymentDueDate));
        Assert.True((await Service().ProposalAsync(owner, overdue.Code, CancellationToken.None)).Actions.Submit);
    }

    [Fact]
    public async Task Returned_proposal_goes_back_to_draft_and_can_be_resubmitted()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);
        var returned = await Service().DecideAsync(manager, view.Code, new(view.Version, "return", "Bổ sung biên bản", null), CancellationToken.None);

        var resent = await Service().UpdateAsync(owner, view.Code, Input(submit: true, version: returned.Version), [], CancellationToken.None);

        Assert.Equal(RenewalProposalStatus.Draft, returned.Status);
        Assert.Equal(RenewalProposalStatus.PendingDecision, resent.Status);
    }

    [Fact]
    public async Task Recording_non_renewal_closes_the_open_proposal_and_sends_the_notice()
    {
        var view = await Service().CreateAsync(owner, "HD-2026-001", Input(submit: true), [], CancellationToken.None);

        var renewal = await Service().RecordNonRenewalAsync(owner, "HD-2026-001",
            new(NonRenewalReason.CustomerDeclined, Today.AddDays(-5), "Chuyển sang cảng khác"), CancellationToken.None);

        Assert.Equal(RenewalState.NotRenewed, renewal.RenewalStatus);
        Assert.Equal(RenewalProposalStatus.Closed, repository.Proposals.Single(p => p.ProposalCode == view.Code).Status);
        Assert.Equal(1, repository.EndNotices);
        Assert.True(renewal.CanResendNotice);
        Assert.False(renewal.CanRecordNonRenewal);
    }

    [Fact]
    public async Task Non_renewal_is_refused_for_an_extended_contract_and_other_needs_a_note()
    {
        var other = await Assert.ThrowsAsync<BusinessException>(() => Service().RecordNonRenewalAsync(owner, "HD-2026-001",
            new(NonRenewalReason.Other, Today, null), CancellationToken.None));
        Assert.Equal("Nhập ghi chú khi chọn lý do Khác.", FieldErrors(other)["note"]);

        repository.Extended = true;
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().RecordNonRenewalAsync(owner, "HD-2026-001",
            new(NonRenewalReason.CustomerDeclined, Today, null), CancellationToken.None));

        Assert.Equal(("RENEWAL_EXTENDED", 409), (error.Code, error.Status));
        Assert.Empty(repository.NonRenewals);
    }

    [Fact]
    public async Task Submitting_a_new_proposal_supersedes_the_non_renewal()
    {
        await Service().RecordNonRenewalAsync(owner, "HD-2026-001", new(NonRenewalReason.CustomerDeclined, Today, null), CancellationToken.None);
        await Service().CreateAsync(owner, "HD-2026-001", Input(), [], CancellationToken.None);
        Assert.Equal(RenewalState.NotRenewed, (await Service().ViewAsync(owner, "HD-2026-001", CancellationToken.None)).RenewalStatus);

        var draft = repository.Proposals.Single();
        await Service().UpdateAsync(owner, draft.ProposalCode, Input(submit: true, version: draft.Version), [], CancellationToken.None);

        Assert.Equal(RenewalState.Proposing, (await Service().ViewAsync(owner, "HD-2026-001", CancellationToken.None)).RenewalStatus);
        Assert.NotNull(repository.NonRenewals.Single().SupersededAt);
    }

    [Theory]
    [InlineData(true, true, true, "Approved", RenewalState.AppendixInProgress)]
    [InlineData(false, true, true, null, RenewalState.Renewed)]
    [InlineData(false, false, true, "Draft", RenewalState.NotRenewed)]
    [InlineData(false, false, false, "Approved", RenewalState.Approved)]
    [InlineData(false, false, false, "AwaitingPayment", RenewalState.Proposing)]
    [InlineData(false, false, false, null, RenewalState.None)]
    public void Renewal_state_follows_the_spec_order(bool pending, bool extended, bool notRenewed, string? proposal, string expected) =>
        Assert.Equal(expected, RenewalState.Of(pending, extended, notRenewed, proposal));

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 9, 3, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public int Discarded { get; private set; }
        public Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct) =>
            Task.FromResult(new StagedContractFile { Name = filename, Size = length, StorageKey = Guid.NewGuid().ToString("N") });
        public void Discard(StagedContractFile file) => Discarded++;
        public Stream Open(FileMetadata file) => new MemoryStream();
    }

    private sealed class FakeRepository : IContractRenewalRepository
    {
        public RenewalContract Contract { get; set; } = null!;
        public Guid? Manager { get; set; }
        public bool Extended { get; set; }
        public int EndNotices { get; private set; }
        public List<RenewalProposal> Proposals { get; } = [];
        public List<ContractNonRenewal> NonRenewals { get; } = [];
        public List<Attachment> Files { get; } = [];
        public List<(Guid Recipient, string Content)> Notifications { get; } = [];
        public List<string> Audits { get; } = [];

        public Task<RenewalContract?> ContractAsync(string code, bool lockRow, CancellationToken ct) =>
            Task.FromResult<RenewalContract?>(code == Contract.Code ? Contract : null);
        public Task<RenewalContract?> ContractAsync(Guid id, bool lockRow, CancellationToken ct) =>
            Task.FromResult<RenewalContract?>(id == Contract.Id ? Contract : null);
        public Task<RenewalStatusFacts> StatusAsync(RenewalContract contract, CancellationToken ct) =>
            Task.FromResult(new RenewalStatusFacts(false, Extended, null));
        public Task<RenewalProposal?> ProposalAsync(string code, CancellationToken ct) =>
            Task.FromResult(Proposals.SingleOrDefault(p => p.ProposalCode == code));
        public async Task<(RenewalContract Contract, RenewalProposal Proposal)?> LockProposalAsync(string code, CancellationToken ct) =>
            await ProposalAsync(code, ct) is { } p ? (Contract, p) : null;
        public Task<RenewalProposal?> OpenProposalAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult(Proposals.SingleOrDefault(p => p.ContractId == contractId && RenewalProposalStatus.Open.Contains(p.Status)));
        public Task<ContractNonRenewal?> CurrentNonRenewalAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult(NonRenewals.SingleOrDefault(n => n.ContractId == contractId && n.SupersededAt == null));
        public Task<IReadOnlyList<Attachment>> FilesAsync(Guid proposalId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Attachment>>(Files.Where(f => f.RenewalProposalId == proposalId).ToList());
        public Task<IReadOnlyList<RenewalHistoryItem>> HistoryAsync(Guid proposalId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RenewalHistoryItem>>([]);
        public Task<IReadOnlyList<EndNoticeItem>> NoticesAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EndNoticeItem>>([]);
        public Task<IReadOnlyList<NoticeRecipient>> EndNoticeRecipientsAsync(Guid contractId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NoticeRecipient>>([new(Guid.NewGuid(), "Kế toán", "Phòng Kế toán")]);
        public Task<Guid?> SalesManagerAsync(Guid? departmentId, CancellationToken ct) => Task.FromResult(Manager);
        public Task<RenewalAppendix?> AppendixAsync(string code, CancellationToken ct) => Task.FromResult<RenewalAppendix?>(null);
        public Task<IReadOnlyList<PendingRenewalItem>> PendingAsync(Guid departmentId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PendingRenewalItem>>([]);
        public Task<string> NextCodeAsync(int year, CancellationToken ct) => Task.FromResult($"GH-{year}-{Proposals.Count + 1:000}");
        public Task<string?> UserNameAsync(Guid userId, CancellationToken ct) => Task.FromResult<string?>("Người dùng");

        public Task<EndNoticeItem> AddEndNoticeAsync(RenewalContract contract, Guid? sentBy, CancellationToken ct)
        {
            EndNotices++;
            return Task.FromResult(new EndNoticeItem(DateTime.UtcNow, true, null, ["Kế toán"]));
        }

        public void Add(object entity)
        {
            switch (entity)
            {
                case RenewalProposal p: Proposals.Add(p); break;
                case ContractNonRenewal n: NonRenewals.Add(n); break;
                case Attachment f: Files.Add(f); break;
            }
        }

        public void Remove(object entity)
        {
            if (entity is Attachment f) Files.Remove(f);
        }

        public void Notify(Guid recipient, Guid contractId, string content) => Notifications.Add((recipient, content));
        public void Audit(Guid? actor, string entityType, Guid entityId, string action, string? before, string? after, object? value, string? note = null) =>
            Audits.Add(action);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct) => work();
    }
}
