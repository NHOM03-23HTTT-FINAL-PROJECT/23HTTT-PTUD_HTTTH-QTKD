using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Payments;

// Payment statement creation with a fake repository: eligibility, amounts, stale source data and confirmation.
public sealed class PaymentServiceTests
{
    private const string Period = "2026-11";
    private readonly Actor accountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Bùi Thu Hà");
    private readonly FakeRepository repository = new();

    private PaymentService Service() => new(repository, new Clock());

    private async Task<PaymentDetail> CreateDraft()
    {
        var check = await Service().Check(new(repository.ContractId, Period), CancellationToken.None);
        return await Service().Create(accountant, new(repository.ContractId, Period, check.Preview!.SourceToken), CancellationToken.None);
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

        var detail = await Service().Get(draft.Code, CancellationToken.None);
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

        var detail = await Service().Get(draft.Code, CancellationToken.None);
        Assert.True(detail.SourceChange!.PeriodUnlocked);
        Assert.False(detail.Checks.Single(c => c.Code == "PERIOD").Passed);

        var confirmError = await Assert.ThrowsAsync<BusinessException>(() => Service().Confirm(accountant, draft.Code, CancellationToken.None));
        Assert.Equal("PERIOD_UNLOCKED", confirmError.Code);

        // Once relocked with a new revision, the statement must detect the unhandled newer locked version.
        repository.Period = repository.Period with { ActiveUnlockId = null, LockedRevision = 4 };
        var relockedDetail = await Service().Get(draft.Code, CancellationToken.None);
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

        public Task NotifyOnceAsync(Guid recipient, Guid contractId, string key, string text, DateTime now, CancellationToken ct)
        {
            if (keys.Add(key)) Notified.Add(recipient);
            return Task.CompletedTask;
        }

        public void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines)
        {
            Saved = statement;
            savedLines = lines.ToList();
        }

        public void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after,
            string? note = null, string? valueBefore = null, string? valueAfter = null) =>
            History.Add((action, before, after));

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
