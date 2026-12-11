using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;
using Xunit;

namespace QTKD.UnitTests.Payments;

// Payment statement creation with a fake repository: eligibility, amounts, stale source data and confirmation.
public sealed partial class PaymentServiceTests
{
    private const string Period = "2026-11";
    private readonly Actor accountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Bùi Thu Hà");
    private readonly Actor operations = new(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Đỗ Văn Khoa");
    private readonly FakeRepository repository = new();

    private readonly FakeMail mail = new();
    private PaymentService Service() => new(repository, new Clock(), mail);

    private async Task<PaymentDetail> CreateDraft()
    {
        var check = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        return await Service().Create(accountant, new(repository.ContractId, Period, check.Preview!.SourceToken), CancellationToken.None);
    }

    private async Task<PaymentDetail> SendVolume()
    {
        repository.Assigned.Add(operations.Id);
        var draft = await CreateDraft();
        await Service().Confirm(accountant, draft.Code, CancellationToken.None);
        return await Service().SendVolume(accountant, draft.Code, CancellationToken.None);
    }

    [Fact]
    public async Task Check_shows_locked_volume_with_prices_when_eligible()
    {
        var result = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);

        Assert.True(result.CanCreate);
        Assert.Empty(result.Issues);
        Assert.Equal(3, result.Preview!.VolumeRevision);
        Assert.Equal([650_000m, 18_000m], result.Preview.Lines.Select(l => l.UnitPrice));
    }

    [Fact]
    public async Task Options_offer_only_periods_that_can_be_created()
    {
        repository.Lines[1] = repository.Lines[1] with { Price = null };

        var options = await Service().Options(CancellationToken.None);

        Assert.Empty(options.Contracts);
        Assert.Equal([repository.OwnerId, repository.OwnerId], repository.Notified);

        repository.Lines[1] = repository.Lines[1] with { Price = repository.Lines[0].Price };
        options = await Service().Options(CancellationToken.None);

        Assert.Equal(["2026-12", "2026-11"], Assert.Single(options.Contracts).Periods);
    }

    [Fact]
    public async Task Check_blocks_unlocked_period()
    {
        repository.Period = repository.Period with { Status = VolumeStatus.Confirmed };

        var result = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);

        Assert.False(result.CanCreate);
        Assert.Equal("PERIOD_NOT_LOCKED", Assert.Single(result.Issues).Code);
        Assert.Null(result.Preview);
    }

    [Fact]
    public async Task Check_names_unpriced_service_and_notifies_contract_owner_once()
    {
        repository.Lines[1] = repository.Lines[1] with { Price = null };

        var first = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        await Service().Check(new(repository.ContractId, Period), CancellationToken.None);

        var issue = Assert.Single(first.Issues);
        Assert.Equal("PRICE_MISSING", issue.Code);
        Assert.Equal(["Lưu bãi container · KV-CL-B1-A1 · TEU·ngày"], issue.Items);
        Assert.Equal(repository.OwnerId, Assert.Single(repository.Notified));
    }

    [Fact]
    public async Task Check_links_statement_in_progress()
    {
        repository.Processing = new(Guid.NewGuid(), "BTT-2026-131", PaymentStatus.Draft);

        var result = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);

        Assert.False(result.CanCreate);
        Assert.Equal("BTT-2026-131", result.Existing!.Code);
        Assert.Equal("PAYMENT_IN_PROGRESS", Assert.Single(result.Issues).Code);
    }

    [Fact]
    public async Task Suspended_customer_is_a_warning_only()
    {
        repository.CustomerStatus = ActiveStatus.Suspended;

        var result = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);

        Assert.True(result.CanCreate);
        Assert.Equal("CUSTOMER_SUSPENDED", Assert.Single(result.Warnings).Code);
    }

    [Fact]
    public async Task Create_saves_draft_with_amounts_tax_and_history()
    {
        var detail = await CreateDraft();

        Assert.Equal(("BTT-2026-001", "Draft"), (detail.Code, detail.Status));
        Assert.Equal([858_000_000m, 188_640_000m], detail.Lines.Select(l => l.Amount));
        Assert.Equal((1_046_640_000m, 83_731_200m, 1_130_371_200m), (detail.Subtotal, detail.TaxAmount, detail.TotalAmount));
        Assert.Equal(3, repository.Saved!.VolumeRevision);
        Assert.All(detail.Checks, c => Assert.True(c.Passed));
        Assert.Equal(("PAYMENT_CREATE", null, PaymentStatus.Draft), Assert.Single(repository.History));
    }

    [Fact]
    public async Task Create_rejects_data_changed_after_check()
    {
        var check = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Create(accountant, new(repository.ContractId, Period, check.Preview!.SourceToken), CancellationToken.None));

        Assert.Equal("PAYMENT_SOURCE_CHANGED", error.Code);
        Assert.Null(repository.Saved);
    }

    [Fact]
    public async Task Confirm_moves_draft_to_calculated()
    {
        var draft = await CreateDraft();

        var detail = await Service().Confirm(accountant, draft.Code, CancellationToken.None);

        Assert.Equal("Calculated", detail.Status);
        Assert.Equal(("PAYMENT_CALCULATE", PaymentStatus.Draft, PaymentStatus.Calculated), repository.History[^1]);
    }

    [Fact]
    public async Task Relocked_volume_flags_changed_line_and_blocks_confirmation()
    {
        var draft = await CreateDraft();
        repository.Period = repository.Period with { LockedRevision = 4 };
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_290 };

        var detail = await Service().Get(accountant, draft.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().Confirm(accountant, draft.Code, CancellationToken.None));

        Assert.Equal(4, detail.SourceChange!.NewVolumeRevision);
        Assert.Equal([true, false], detail.Lines.Select(l => l.Changed));
        Assert.Equal("PAYMENT_SOURCE_CHANGED", error.Code);
        Assert.Equal("Draft", repository.Saved!.Status.ToString());
    }

    [Fact]
    public async Task Confirm_waits_while_period_is_unlocked()
    {
        var draft = await CreateDraft();
        repository.Period = repository.Period with { Status = VolumeStatus.Confirmed };

        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().Confirm(accountant, draft.Code, CancellationToken.None));

        Assert.Equal("PERIOD_UNLOCKED", error.Code);
    }

    [Fact]
    public async Task Volume_request_is_sent_once_and_notifies_operations()
    {
        var sent = await SendVolume();

        Assert.Equal("Pending", sent.Reconciliation.Volume!.Status);
        Assert.False(sent.CanSendVolume);
        var note = Assert.Single(repository.Notices);
        Assert.Equal(repository.ReviewerId, note.Recipient);
        Assert.Equal(NotificationKinds.VolumeReconciliation, NotificationKinds.Of(note.Text));
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().SendVolume(accountant, sent.Code, CancellationToken.None));
        Assert.Equal("VOLUME_RECONCILIATION_EXISTS", error.Code);
    }

    [Fact]
    public async Task Volume_request_needs_a_calculated_statement()
    {
        var draft = await CreateDraft();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().SendVolume(accountant, draft.Code, CancellationToken.None));

        Assert.Equal("PAYMENT_NOT_RECONCILABLE", error.Code);
    }

    [Fact]
    public async Task Operations_confirms_matching_volume_and_first_answer_wins()
    {
        var sent = await SendVolume();

        var review = await Service().ConfirmVolume(operations, sent.Code, new(3), CancellationToken.None);

        Assert.Equal("Confirmed", review.Result.Status);
        Assert.Equal("Đỗ Văn Khoa", review.Result.ActorName);
        Assert.False(review.CanAct);
        Assert.Equal(accountant.Id, repository.Notices[^1].Recipient);
        var again = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmVolume(operations, sent.Code, new(3), CancellationToken.None));
        Assert.Equal("VOLUME_ALREADY_PROCESSED", again.Code);
    }

    [Fact]
    public async Task Confirm_is_refused_while_a_line_differs_from_operations_data()
    {
        var sent = await SendVolume();
        repository.Operational[repository.Lines[1].VolumeLineId] = new(10_400, "PLB-3091");

        var review = await Service().VolumeReview(operations, sent.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmVolume(operations, sent.Code, new(3), CancellationToken.None));

        Assert.Equal(-80m, review.Lines.Single(l => l.Difference != 0).Difference);
        Assert.Equal("VOLUME_DIFFERENCE", error.Code);
    }

    [Fact]
    public async Task Discrepancy_needs_a_note_and_lets_accounting_resend()
    {
        var sent = await SendVolume();
        var line = (await Service().VolumeReview(operations, sent.Code, CancellationToken.None)).Lines[1].LineId;

        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().ReportVolume(operations, sent.Code, new(3, " ", [line]), CancellationToken.None));
        var review = await Service().ReportVolume(operations, sent.Code, new(3, "Thiếu 80 TEU·ngày", [line]), CancellationToken.None);
        var detail = await Service().Get(accountant, sent.Code, CancellationToken.None);

        Assert.Equal("VALIDATION", missing.Code);
        Assert.Equal("Discrepancy", review.Result.Status);
        Assert.Equal([line], detail.Reconciliation.Volume!.DiscrepancyLineIds);
        Assert.True(detail.CanSendVolume);
    }

    [Fact]
    public async Task Relocked_volume_makes_the_request_stale()
    {
        var sent = await SendVolume();
        repository.Period = repository.Period with { LockedRevision = 4 };

        var review = await Service().VolumeReview(operations, sent.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmVolume(operations, sent.Code, new(3), CancellationToken.None));

        Assert.Equal("Stale", review.Result.Status);
        Assert.NotNull(review.Blocker);
        Assert.Equal("VOLUME_SOURCE_CHANGED", error.Code);
    }

    [Fact]
    public async Task Only_the_statement_creator_may_send_the_volume_request()
    {
        var draft = await CreateDraft();
        await Service().Confirm(accountant, draft.Code, CancellationToken.None);
        var colleague = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Lê Minh Châu");

        var detail = await Service().Get(colleague, draft.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().SendVolume(colleague, draft.Code, CancellationToken.None));

        Assert.False(detail.CanSendVolume);
        Assert.Equal("FORBIDDEN", error.Code);
        Assert.Empty(repository.Notices);
    }

    [Fact]
    public async Task Unassigned_operations_staff_cannot_open_or_answer_but_the_manager_can()
    {
        var sent = await SendVolume();
        var outsider = new Actor(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Ngô Hải");
        var manager = new Actor(Guid.NewGuid(), "OperationsManager", Guid.NewGuid(), "Phạm Dung");

        var hidden = await Assert.ThrowsAsync<BusinessException>(() => Service().VolumeReview(outsider, sent.Code, CancellationToken.None));
        var refused = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmVolume(outsider, sent.Code, new(3), CancellationToken.None));
        var review = await Service().ConfirmVolume(manager, sent.Code, new(3), CancellationToken.None);

        Assert.Equal("NOT_FOUND", hidden.Code);
        Assert.Equal("NOT_FOUND", refused.Code);
        Assert.Equal("Confirmed", review.Result.Status);
    }

    private async Task<PaymentDetail> ConfirmedVolume()
    {
        var sent = await SendVolume();
        await Service().ConfirmVolume(operations, sent.Code, new(3), CancellationToken.None);
        return sent;
    }

    [Fact]
    public async Task Reconciliation_completes_after_prices_match_and_the_customer_agrees()
    {
        var statement = await ConfirmedVolume();
        var early = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().SendToCustomer(accountant, statement.Code, new("Đặng Mỹ Linh", "linh@saobienport.vn"), CancellationToken.None));

        var view = await Service().ConfirmPrices(accountant, statement.Code, CancellationToken.None);
        await Service().SendToCustomer(accountant, statement.Code, new("Đặng Mỹ Linh", "linh@saobienport.vn"), CancellationToken.None);
        var incomplete = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().CompleteReconciliation(accountant, statement.Code, new(null), CancellationToken.None));
        await Service().RecordCustomerResponse(accountant, statement.Code, new("Agreed", null), CancellationToken.None);
        var done = await Service().CompleteReconciliation(accountant, statement.Code, new("Đã đối chiếu với bảng giá."), CancellationToken.None);

        Assert.Equal("PRICE_NOT_CONFIRMED", early.Code);
        Assert.All(view.Lines, l => Assert.True(l.Matched));
        Assert.Equal("linh@saobienport.vn", Assert.Single(mail.Sent));
        Assert.Equal("RECONCILIATION_INCOMPLETE", incomplete.Code);
        Assert.Equal("Reconciled", done.Status);
        Assert.Empty(done.Missing);
        Assert.Equal("PAYMENT_RECONCILE", repository.History[^1].Item1);
    }

    [Fact]
    public async Task Reconciliation_needs_confirmed_volume_and_the_statement_creator()
    {
        var sent = await SendVolume();
        var colleague = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Lê Minh Châu");

        var pending = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmPrices(accountant, sent.Code, CancellationToken.None));
        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().GetReconciliation(colleague, sent.Code, CancellationToken.None));

        Assert.Equal("PAYMENT_NOT_RECONCILABLE", pending.Code);
        Assert.Equal("FORBIDDEN", forbidden.Code);
    }

    [Fact]
    public async Task Price_mismatch_and_customer_disagreement_need_a_note_and_stop_the_flow()
    {
        var statement = await ConfirmedVolume();

        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().RecordPriceMismatch(accountant, statement.Code, new(" "), CancellationToken.None));
        var view = await Service().RecordPriceMismatch(accountant, statement.Code, new("Đơn giá nâng hạ 40ft sai thỏa thuận"), CancellationToken.None);
        var confirm = await Assert.ThrowsAsync<BusinessException>(() => Service().ConfirmPrices(accountant, statement.Code, CancellationToken.None));

        Assert.Equal("VALIDATION", missing.Code);
        Assert.Equal("Mismatched", view.Price.Status);
        Assert.Equal("PRICE_ALREADY_CHECKED", confirm.Code);
    }

    [Fact]
    public async Task Customer_disagreement_needs_feedback_and_blocks_completion()
    {
        var statement = await ConfirmedVolume();
        await Service().ConfirmPrices(accountant, statement.Code, CancellationToken.None);
        await Service().SendToCustomer(accountant, statement.Code, new("Đặng Mỹ Linh", "linh@saobienport.vn"), CancellationToken.None);

        var noFeedback = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().RecordCustomerResponse(accountant, statement.Code, new("Disagreed", ""), CancellationToken.None));
        var view = await Service().RecordCustomerResponse(accountant, statement.Code, new("Disagreed", "Lưu bãi thiếu 80 TEU·ngày"),
            CancellationToken.None);
        var resend = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().SendToCustomer(accountant, statement.Code, new("Đặng Mỹ Linh", "linh@saobienport.vn"), CancellationToken.None));

        Assert.Equal("VALIDATION", noFeedback.Code);
        Assert.Equal(["Khách hàng đồng ý số liệu"], view.Missing);
        Assert.Equal("CUSTOMER_ALREADY_ANSWERED", resend.Code);
    }

    [Fact]
    public async Task Edit_applies_new_locked_volume_and_returns_to_draft()
    {
        var sent = await SendVolume();
        repository.Period = repository.Period with { LockedRevision = 4 };
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };

        var view = await Service().EditView(accountant, sent.Code, CancellationToken.None);

        Assert.Null(view.Blocker);
        Assert.True(view.HasChanges);
        Assert.False(view.NoAmountChange);
        Assert.Equal(845_000_000m, Assert.Single(view.Lines, l => l.Changed).NewAmount);

        var saved = await Service().SaveEdit(accountant, sent.Code, new(view.Token), CancellationToken.None);

        Assert.Equal("Draft", saved.Status);
        Assert.Equal(4, repository.Saved!.VolumeRevision);
        Assert.Equal(1_033_640_000m, saved.Subtotal);
        Assert.Null(saved.Reconciliation.Volume);
        Assert.Equal(("PAYMENT_EDIT", PaymentStatus.Calculated, PaymentStatus.Draft), repository.History[^1]);
    }

    [Fact]
    public async Task Edit_rejects_stale_token_no_changes_and_other_users()
    {
        var draft = await CreateDraft();
        var view = await Service().EditView(accountant, draft.Code, CancellationToken.None);

        var none = await Assert.ThrowsAsync<BusinessException>(() => Service().SaveEdit(accountant, draft.Code, new(view.Token), CancellationToken.None));
        Assert.Equal("NO_CHANGES", none.Code);

        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };
        var stale = await Assert.ThrowsAsync<BusinessException>(() => Service().SaveEdit(accountant, draft.Code, new(view.Token), CancellationToken.None));
        Assert.Equal("PAYMENT_CHANGED", stale.Code);

        var forbidden = await Assert.ThrowsAsync<BusinessException>(() => Service().EditView(operations, draft.Code, CancellationToken.None));
        Assert.Equal("FORBIDDEN", forbidden.Code);
    }

    [Fact]
    public async Task Submitted_statement_cannot_be_edited_directly()
    {
        var draft = await CreateDraft();
        repository.Saved!.Status = PaymentStatus.Submitted;
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };

        var view = await Service().EditView(accountant, draft.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().SaveEdit(accountant, draft.Code, new(view.Token), CancellationToken.None));

        Assert.NotNull(view.Blocker);
        Assert.Equal("PAYMENT_NOT_EDITABLE", error.Code);
    }

    [Fact]
    public async Task Statement_under_revision_shows_the_approved_request_as_a_reason()
    {
        var draft = await CreateDraft();
        repository.Saved!.Status = PaymentStatus.Revision;
        repository.ApprovedRevision = "Ghi trùng 38 cont. Lý do: Giảm 38 cont.";

        var view = await Service().EditView(accountant, draft.Code, CancellationToken.None);

        Assert.Equal("Yêu cầu chỉnh sửa đã được Giám đốc duyệt: Ghi trùng 38 cont. Lý do: Giảm 38 cont.", view.Reasons[0]);
    }

    [Fact]
    public async Task Keep_source_needs_basis_and_unchanged_amounts()
    {
        var sent = await SendVolume();
        repository.Period = repository.Period with { LockedRevision = 4 };

        var view = await Service().EditView(accountant, sent.Code, CancellationToken.None);
        Assert.True(view.NoAmountChange);
        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().KeepSource(accountant, sent.Code, new(view.Token, " "), CancellationToken.None));
        Assert.Equal("VALIDATION", missing.Code);

        var kept = await Service().KeepSource(accountant, sent.Code, new(view.Token, "Chỉ đổi mã khu vực con."), CancellationToken.None);

        Assert.Equal("Calculated", kept.Status);
        Assert.Null(kept.SourceChange);
        Assert.Equal(4, repository.Saved!.VolumeRevision);
        Assert.Equal("Pending", kept.Reconciliation.Volume!.Status);
        Assert.Equal(("PAYMENT_SOURCE_KEEP", PaymentStatus.Calculated, PaymentStatus.Calculated), repository.History[^1]);

        repository.Period = repository.Period with { LockedRevision = 5 };
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };
        view = await Service().EditView(accountant, sent.Code, CancellationToken.None);
        var changed = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().KeepSource(accountant, sent.Code, new(view.Token, "Không đổi."), CancellationToken.None));
        Assert.Equal("AMOUNT_CHANGED", changed.Code);
    }

    private sealed class FakeMail : IPriceMailSender
    {
        public readonly List<string> Sent = [];

        public Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct)
        {
            Sent.Add(recipient);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Check_options_create_and_confirm_block_locked_period_with_active_unlock_before_any_line_edit()
    {
        var initialCheck = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        var draft = await CreateDraft();

        // Special unlock keeps Status = Locked while setting ActiveUnlockId != null, before any quantity is edited.
        repository.Period = repository.Period with { ActiveUnlockId = Guid.NewGuid() };

        var check = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        Assert.False(check.CanCreate);
        Assert.Equal("PERIOD_NOT_LOCKED", Assert.Single(check.Issues).Code);
        Assert.Contains("đang mở khóa để điều chỉnh", check.Issues[0].Message);
        Assert.Null(check.Preview);

        var options = await Service().Options(CancellationToken.None);
        Assert.Empty(options.Contracts);

        var createError = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().Create(accountant, new(repository.ContractId, Period, initialCheck.Preview!.SourceToken), CancellationToken.None));
        Assert.Equal("PAYMENT_NOT_ELIGIBLE", createError.Code);

        var detail = await Service().Get(accountant, draft.Code, CancellationToken.None);
        Assert.True(detail.SourceChange!.PeriodUnlocked);
        Assert.False(detail.Checks.Single(c => c.Code == "PERIOD").Passed);

        var confirmError = await Assert.ThrowsAsync<BusinessException>(() => Service().Confirm(accountant, draft.Code, CancellationToken.None));
        Assert.Equal("PERIOD_UNLOCKED", confirmError.Code);

        // Once relocked with a new revision, the statement must detect the unhandled newer locked version.
        repository.Period = repository.Period with { ActiveUnlockId = null, LockedRevision = 4 };
        var relockedDetail = await Service().Get(accountant, draft.Code, CancellationToken.None);
        Assert.False(relockedDetail.SourceChange!.PeriodUnlocked);
        Assert.Equal(4, relockedDetail.SourceChange.NewVolumeRevision);
        Assert.False(relockedDetail.Checks.Single(c => c.Code == "PERIOD").Passed);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 3, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeRepository : IPaymentRepository
    {
        public readonly Guid ContractId = Guid.NewGuid();
        public readonly Guid OwnerId = Guid.NewGuid();
        private static readonly Guid PriceListId = Guid.NewGuid();
        public ActiveStatus CustomerStatus = ActiveStatus.Active;
        public PaymentPeriod Period = new(Guid.NewGuid(), VolumeStatus.Locked, 3, "Võ Thanh Sơn", new DateTime(2026, 12, 8, 2, 40, 0, DateTimeKind.Utc));
        public PaymentExisting? Processing;
        public readonly List<PaymentSourceLine> Lines =
        [
            new(Guid.NewGuid(), Guid.NewGuid(), "Nâng hạ container 20ft", true, Guid.NewGuid(), "KV-CL-B1", "cont", 1_320, Price(650_000)),
            new(Guid.NewGuid(), Guid.NewGuid(), "Lưu bãi container", true, Guid.NewGuid(), "KV-CL-B1-A1", "TEU·ngày", 10_480, Price(18_000)),
        ];
        public readonly List<Guid> Notified = [];
        private readonly HashSet<string> keys = [];
        public PaymentStatement? Saved;
        public PaymentStatement? Adjustment;
        private List<PaymentStatementLine> savedLines = [];
        public readonly List<(string, PaymentStatus?, PaymentStatus)> History = [];

        private static PaymentPrice Price(decimal unitPrice) =>
            new(Guid.NewGuid(), PriceListId, "BG-2025-040", 3, new DateOnly(2026, 1, 1), unitPrice, 8);

        public Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentContractOption>>(
                [new(ContractId, "HD-2025-061", "Active", Guid.NewGuid(), "CTCP Cảng Sao Biển", false, ["2026-12", "2026-11"])]);

        public Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct) =>
            Task.FromResult<PaymentSource?>(new PaymentSource(
                new PaymentContract(ContractId, "HD-2025-061", ContractStatus.Active, new DateOnly(2025, 1, 1), new DateOnly(2027, 12, 31), OwnerId,
                    new PaymentCustomer(Guid.NewGuid(), "CTCP Cảng Sao Biển", "0315550123", "TP.HCM", "Nguyễn Văn A", CustomerStatus, null)),
                Period, Lines.ToList(), true, Processing, null));

        public Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(PaymentListQuery query, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct)
        {
            if (Saved?.Code != code) return Task.FromResult<PaymentStatementRecord?>(null);
            var lines = savedLines.Select(l => new PaymentStatementLineRecord(l,
                Lines.First(s => s.VolumeLineId == l.VolumeLineId).ServiceName, null, "cont", 8)).ToList();
            return Task.FromResult<PaymentStatementRecord?>(new(Saved, "HD-2025-061", "Bùi Thu Hà", "BG-2025-040", 3, new DateOnly(2026, 1, 1), lines));
        }

        public Task<string> NextCodeAsync(int year, CancellationToken ct) => Task.FromResult($"BTT-{year}-001");

        public string? ApprovedRevision;

        public Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct) => Task.FromResult(ApprovedRevision);

        public Task NotifyOnceAsync(Guid recipient, Guid contractId, string key, string text, DateTime now, CancellationToken ct)
        {
            if (keys.Add(key)) Notified.Add(recipient);
            return Task.CompletedTask;
        }

        public void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines)
        {
            if (statement.OriginalStatementId is not null)
            {
                Adjustment = statement;
                return;
            }
            Saved = statement;
            savedLines = lines.ToList();
        }

        public void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after, string? valueBefore = null,
            string? valueAfter = null, string? note = null) =>
            History.Add((action, before, after));

        public Task ReplaceLinesAsync(Guid statementId, IReadOnlyList<PaymentStatementLine> lines, CancellationToken ct)
        {
            savedLines = lines.ToList();
            return Task.CompletedTask;
        }

        public readonly Guid ReviewerId = Guid.NewGuid();
        public readonly Dictionary<Guid, PaymentOperationalLine> Operational = [];
        public readonly List<(Guid Recipient, string Text)> Notices = [];
        private Reconciliation? reconciliation;

        public Task<PaymentReconciliationRecord?> ReconciliationAsync(Guid statementId, bool forUpdate, CancellationToken ct) =>
            Task.FromResult(reconciliation is null ? null : new PaymentReconciliationRecord(reconciliation, "Bùi Thu Hà",
                reconciliation.VolumeConfirmedBy is null ? null : "Đỗ Văn Khoa"));

        public void AddReconciliation(Reconciliation row) => reconciliation = row;

        public void RemoveReconciliation(Reconciliation row) => reconciliation = null;

        public Task<IReadOnlyDictionary<Guid, PaymentOperationalLine>> OperationalAsync(IReadOnlyCollection<Guid> volumeLineIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, PaymentOperationalLine>>(volumeLineIds.ToDictionary(id => id,
                id => Operational.TryGetValue(id, out var o) ? o : new PaymentOperationalLine(Lines.First(l => l.VolumeLineId == id).Quantity, "PCN-1182")));

        public Task<IReadOnlyList<Guid>> VolumeReviewersAsync(Guid statementId, DateTime now, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Guid>>([ReviewerId]);

        public Task<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)> VolumeQueueAsync(PaymentVolumeQuery query,
            Guid? assignee, DateTime now, CancellationToken ct) => throw new NotSupportedException();

        public readonly HashSet<Guid> Assigned = [];

        public Task<IReadOnlyList<PaymentCustomerContact>> ContactsAsync(Guid customerId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentCustomerContact>>([new("Đặng Mỹ Linh", "linh@saobienport.vn", true)]);

        public Task<bool> AssignedToStatementAsync(Guid userId, Guid statementId, DateTime now, CancellationToken ct) =>
            Task.FromResult(Assigned.Contains(userId));

        public void Notify(Guid recipient, Guid statementId, string text, DateTime now) => Notices.Add((recipient, text));

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
