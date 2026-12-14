using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Customers;

public sealed class BillingDossierServiceTests
{
    private static readonly DateTime SuspendedAt = new(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc);

    private sealed class Repository : IBillingDossierRepository
    {
        public string Status = "Suspended";
        public DossierLine[] Lines = [];
        public DossierStatement[] Statements = [];
        public (Guid Line, string Mark, string? Note)? Marked;
        public string Metadata = """{"reasonGroup":"CONG_NO","plan":[{"id":"1","kind":"Contract","code":"HD-001","department":"KT","planNote":"","option":"Tiếp tục đến hết hợp đồng"}]}""";

        public Task<DossierCustomerRow[]> SuspendedAsync(CancellationToken ct) => Task.FromResult(new[] { new DossierCustomerRow("KH-001", "Alpha", SuspendedAt, "Công nợ") });
        public Task<DossierCustomer?> CustomerAsync(string code, CancellationToken ct) => Task.FromResult<DossierCustomer?>(code == "KH-001"
            ? new(Guid.Empty, "KH-001", "Alpha", Status, 1, Status == "Suspended" ? SuspendedAt : null, "Công nợ", "HD-001: Tiếp tục", Metadata)
            : null);
        public Task<DossierLine[]> LinesAsync(Guid customer, int suspensionNo, CancellationToken ct) => Task.FromResult(Lines);
        public Task<DossierStatement[]> StatementsAsync(Actor actor, Guid customer, CancellationToken ct) => Task.FromResult(Statements);
        public Task MarkAsync(Actor actor, Guid customer, int suspensionNo, Guid line, string mark, string? note, CancellationToken ct)
        { Marked = (line, mark, note); return Task.CompletedTask; }
    }

    private static Actor As(string role) => new(Guid.NewGuid(), role, Guid.NewGuid(), role);
    private static readonly Actor Accountant = As("Accountant");

    private static DossierLine Line(DateTime? performed, params PaymentStatus[] statements) =>
        new(Guid.NewGuid(), "SL-1", Guid.NewGuid(), "HD-001", Guid.NewGuid(), "2026-11", VolumeStatus.Locked, "Vận chuyển", "chuyến", 3, performed,
            performed is null ? new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc) : null, "Kho A", statements, [], null, null, null);

    private static async Task<BusinessException> Fails(Func<Task> act) => await Assert.ThrowsAsync<BusinessException>(act);

    [Theory]
    [InlineData("SalesManager")]
    [InlineData("BoardMember")]
    [InlineData("OperationsStaff")]
    public async Task Only_accounting_reads_or_marks(string role)
    {
        var service = new BillingDossierService(new Repository());
        Assert.Equal(403, (await Fails(() => service.Customers(As(role), default))).Status);
        Assert.Equal(403, (await Fails(() => service.Get(As(role), "KH-001", default))).Status);
        Assert.Equal(403, (await Fails(() => service.Mark(As(role), "KH-001", Guid.NewGuid(), new(BillingDossierService.MatchesPlan, null), default))).Status);
    }

    [Fact]
    public async Task Chief_accountant_reads_and_marks()
    {
        var line = Line(SuspendedAt.AddDays(2));
        var repository = new Repository { Lines = [line] };
        var service = new BillingDossierService(repository);
        var chief = As("AccountingManager");
        Assert.Single(await service.Customers(chief, default));
        Assert.Equal(new[] { line.Id }, (await service.Get(chief, "KH-001", default)).AfterSuspension.Select(l => l.Id));
        await service.Mark(chief, "KH-001", line.Id, new(BillingDossierService.MatchesPlan, null), default);
        Assert.Equal((line.Id, BillingDossierService.MatchesPlan, (string?)null), repository.Marked);
    }

    [Fact]
    public async Task Active_customer_has_no_dossier()
    {
        var service = new BillingDossierService(new Repository { Status = "Active" });
        var error = await Fails(() => service.Get(Accountant, "KH-001", default));
        Assert.Equal(("CUSTOMER_NOT_SUSPENDED", 409), (error.Code, error.Status));
        Assert.Equal(404, (await Fails(() => service.Get(Accountant, "KH-404", default))).Status);
    }

    [Fact]
    public async Task Lines_split_at_the_suspension_by_performed_date()
    {
        var before = Line(SuspendedAt.AddDays(-3));
        var atSuspension = Line(SuspendedAt);
        var recordedAfter = Line(null);
        var dossier = await new BillingDossierService(new Repository { Lines = [before, atSuspension, recordedAfter] }).Get(Accountant, "KH-001", default);
        Assert.Equal(new[] { before.Id }, dossier.BeforeSuspension.Select(l => l.Id));
        Assert.Equal(new[] { atSuspension.Id, recordedAfter.Id }, dossier.AfterSuspension.Select(l => l.Id));
        Assert.Equal(SuspendedAt, dossier.SuspendedAt);
        Assert.Equal(new BillingPlanItem("HD-001", "Contract", "KT", "Tiếp tục đến hết hợp đồng"), dossier.Plan.Single());
    }

    [Fact]
    public async Task Lines_on_a_statement_in_force_are_excluded()
    {
        var free = Line(SuspendedAt.AddDays(1));
        var rejected = Line(SuspendedAt.AddDays(1), PaymentStatus.Rejected);
        var cancelledThenDraft = Line(SuspendedAt.AddDays(1), PaymentStatus.Cancelled, PaymentStatus.Draft);
        var signed = Line(SuspendedAt.AddDays(-1), PaymentStatus.Signed);
        var dossier = await new BillingDossierService(new Repository { Lines = [free, rejected, cancelledThenDraft, signed] }).Get(Accountant, "KH-001", default);
        Assert.Equal(new[] { free.Id, rejected.Id }, dossier.AfterSuspension.Select(l => l.Id));
        Assert.Empty(dossier.BeforeSuspension);
    }

    [Theory]
    [InlineData(PaymentStatus.Draft, "complete")]
    [InlineData(PaymentStatus.Revision, "complete")]
    [InlineData(PaymentStatus.Submitted, "approval")]
    [InlineData(PaymentStatus.Signed, "revision")]
    [InlineData(PaymentStatus.Issued, "revision")]
    [InlineData(PaymentStatus.Rejected, "replacement")]
    [InlineData(PaymentStatus.Cancelled, null)]
    public void Statements_carry_their_follow_up(PaymentStatus status, string? followUp) =>
        Assert.Equal(followUp, BillingDossierService.FollowUp(status));

    [Fact]
    public async Task After_line_is_marked_with_a_trimmed_note()
    {
        var line = Line(SuspendedAt.AddDays(2));
        var repository = new Repository { Lines = [line] };
        await new BillingDossierService(repository).Mark(Accountant, "KH-001", line.Id, new(BillingDossierService.NeedsClarification, "  Ngoài phương án  "), default);
        Assert.Equal((line.Id, BillingDossierService.NeedsClarification, "Ngoài phương án"), repository.Marked);
        await new BillingDossierService(repository).Mark(Accountant, "KH-001", line.Id, new(BillingDossierService.MatchesPlan, " "), default);
        Assert.Equal((line.Id, BillingDossierService.MatchesPlan, (string?)null), repository.Marked);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("other", null)]
    [InlineData("needs-clarification", null)]
    [InlineData("needs-clarification", "  ")]
    public async Task Mark_requires_a_known_value_and_a_note_when_unclear(string? mark, string? note)
    {
        var line = Line(SuspendedAt.AddDays(2));
        var repository = new Repository { Lines = [line] };
        var error = await Fails(() => new BillingDossierService(repository).Mark(Accountant, "KH-001", line.Id, new(mark, note), default));
        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
        Assert.Null(repository.Marked);
    }

    [Fact]
    public async Task Only_unbilled_lines_after_the_suspension_are_marked()
    {
        var before = Line(SuspendedAt.AddDays(-1));
        var billed = Line(SuspendedAt.AddDays(1), PaymentStatus.Approved);
        var service = new BillingDossierService(new Repository { Lines = [before, billed] });
        Assert.Equal(("LINE_BEFORE_SUSPENSION", 409),
            await Fails(() => service.Mark(Accountant, "KH-001", before.Id, new(BillingDossierService.MatchesPlan, null), default)) is var e ? (e.Code, e.Status) : default);
        Assert.Equal(404, (await Fails(() => service.Mark(Accountant, "KH-001", billed.Id, new(BillingDossierService.MatchesPlan, null), default))).Status);
    }
}
