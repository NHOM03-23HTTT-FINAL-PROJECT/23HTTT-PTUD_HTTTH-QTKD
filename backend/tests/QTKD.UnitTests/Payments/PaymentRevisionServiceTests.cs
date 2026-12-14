using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Payments;

// Revision requests on top of a statement created through PaymentService with the shared fake payment repository.
public sealed partial class PaymentServiceTests
{
    private readonly RevisionRepository revisions = new();
    private readonly Files files = new();
    private readonly Actor colleague = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Lê Minh Anh");

    private PaymentRevisionService Revisions() => new(repository, revisions, new Statements(repository, revisions), files, Service());

    private async Task<string> Submitted()
    {
        var draft = await CreateDraft();
        repository.Saved!.Status = PaymentStatus.Submitted;
        return draft.Code;
    }

    private static PaymentRevisionCreate Form(params Guid[] lines) =>
        new() { Source = "Review", LineIds = [.. lines], Description = "Ghi trùng 38 cont nâng hạ 40ft.", Reason = "Giảm 38 cont × 980.000 ₫." };

    [Fact]
    public async Task Revision_request_on_submitted_statement_is_pending_and_blocks_another()
    {
        var code = await Submitted();
        repository.Period = repository.Period with { LockedRevision = 4 };
        repository.Lines[0] = repository.Lines[0] with { Quantity = 1_300 };

        var view = await Revisions().View(accountant, code, CancellationToken.None);
        Assert.True(view.CanRequest);
        Assert.NotNull(view.SourceChange);
        var changed = Assert.Single(view.Lines, l => l.Changed);
        Assert.Equal((1_300m, 845_000_000m), (changed.NewQuantity, changed.NewAmount));

        var sent = await Revisions().Create(accountant, code, Form(changed.VolumeLineId), new MemoryStream([1, 2]), "bien-ban.pdf", 2,
            CancellationToken.None);

        var request = Assert.Single(sent.Requests);
        Assert.Equal(("Pending", "Submitted", true, "bien-ban.pdf"), (request.Status, request.StatementStatus, request.CanWithdraw, request.FileName));
        Assert.Equal([changed.VolumeLineId], request.LineIds);
        Assert.Equal(("Pending", false), (sent.BlockerKind, sent.CanRequest));
        var again = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Create(accountant, code, Form(), null, null, 0, CancellationToken.None));
        Assert.Equal("REVISION_NOT_ALLOWED", again.Code);
    }

    [Fact]
    public async Task Editable_or_closed_statements_need_no_revision_request()
    {
        var draft = await CreateDraft();

        var view = await Revisions().View(accountant, draft.Code, CancellationToken.None);
        var colleague = await Revisions().View(new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Kế toán khác"), draft.Code, CancellationToken.None);
        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Create(accountant, draft.Code, Form(), null, null, 0, CancellationToken.None));
        repository.Saved!.Status = PaymentStatus.Cancelled;
        var closed = await Revisions().View(accountant, draft.Code, CancellationToken.None);

        Assert.Equal(("Editable", "REVISION_NOT_ALLOWED"), (view.BlockerKind, error.Code));
        Assert.Equal("Closed", colleague.BlockerKind);
        Assert.Equal("Closed", closed.BlockerKind);
    }

    [Fact]
    public async Task Revision_request_needs_description_reason_and_own_lines()
    {
        var code = await Submitted();

        var missing = await Assert.ThrowsAsync<BusinessException>(() => Revisions().Create(accountant, code,
            new PaymentRevisionCreate { Source = "Review", Description = " " }, null, null, 0, CancellationToken.None));
        var foreign = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Create(accountant, code, Form(Guid.NewGuid()), null, null, 0, CancellationToken.None));
        var file = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Create(accountant, code, Form(), new MemoryStream([1]), "script.exe", 1, CancellationToken.None));

        Assert.All([missing, foreign, file], e => Assert.Equal("VALIDATION", e.Code));
        Assert.Empty(revisions.Rows);
    }

    [Fact]
    public async Task Changed_state_discards_the_uploaded_evidence()
    {
        var code = await Submitted();
        revisions.Refuse = true;

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Create(accountant, code, Form(), new MemoryStream([1]), "bien-ban.pdf", 1, CancellationToken.None));

        Assert.Equal("STATE_CHANGED", error.Code);
        Assert.Equal(1, files.Discarded);
    }

    [Fact]
    public async Task Only_the_requester_withdraws_a_pending_request()
    {
        var code = await Submitted();
        var id = (await Revisions().Create(accountant, code, Form(), null, null, 0, CancellationToken.None)).Requests[0].Id;

        var other = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Withdraw(colleague, code, id, new("Không cần nữa."), CancellationToken.None));
        var view = await Revisions().Withdraw(accountant, code, id, new("Đã đối chiếu lại, số liệu đúng."), CancellationToken.None);
        var twice = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Withdraw(accountant, code, id, new("Rút lại."), CancellationToken.None));

        Assert.Equal("FORBIDDEN", other.Code);
        Assert.Equal(("Withdrawn", true), (view.Requests[0].Status, view.CanRequest));
        Assert.Equal("REQUEST_DECIDED", twice.Code);
    }

    [Fact]
    public async Task Decision_needs_a_comment_and_confirmation_when_the_statement_was_signed_meanwhile()
    {
        var code = await Submitted();
        var id = (await Revisions().Create(accountant, code, Form(), null, null, 0, CancellationToken.None)).Requests[0].Id;
        var director = new Actor(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "Vũ Hải Long");

        var empty = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Decide(director, code, id, new(true, " ", false), CancellationToken.None));
        revisions.Outcome = RevisionDecisionOutcome.SignedConfirm;
        var signed = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Decide(director, code, id, new(true, "Đồng ý.", false), CancellationToken.None));
        revisions.Outcome = RevisionDecisionOutcome.Done;
        var view = await Revisions().Decide(director, code, id, new(true, "Đồng ý.", true), CancellationToken.None);
        var twice = await Assert.ThrowsAsync<BusinessException>(() =>
            Revisions().Decide(director, code, id, new(false, "Không.", false), CancellationToken.None));

        Assert.Equal(("VALIDATION", "STATEMENT_SIGNED", "REQUEST_DECIDED"), (empty.Code, signed.Code, twice.Code));
        Assert.Equal(("Approved", "Đồng ý."), (view.Requests[0].Status, view.Requests[0].Comment));
        Assert.Single(await Revisions().Pending(CancellationToken.None), r => r.Code == "pending");
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    public async Task Approved_request_on_a_signed_statement_drafts_one_adjustment_from_current_source(string creatorRole)
    {
        var code = await Submitted();
        var id = (await Revisions().Create(accountant, code, Form(), null, null, 0, CancellationToken.None)).Requests[0].Id;
        repository.Saved!.Status = PaymentStatus.Signed;
        var pending = await Assert.ThrowsAsync<BusinessException>(() => Revisions().Adjust(accountant, code, CancellationToken.None));
        await Revisions().Decide(new Actor(Guid.NewGuid(), "BoardMember", Guid.NewGuid(), "Vũ Hải Long"), code, id, new(true, "Đồng ý.", true),
            CancellationToken.None);

        var ready = await Revisions().View(accountant, code, CancellationToken.None);
        accountant.Role = creatorRole;
        await Revisions().Adjust(accountant, code, CancellationToken.None);
        var adjustment = repository.Adjustment!;
        Assert.Equal(creatorRole, adjustment.CreatedByRole.ToString());
        Assert.Equal("Accountant", repository.Saved.CreatedByRole.ToString());
        revisions.Adjustments.Add(new(adjustment.Code, adjustment.Status, adjustment.TotalAmount, adjustment.VolumeRevision, DateTime.UtcNow));
        var again = await Assert.ThrowsAsync<BusinessException>(() => Revisions().Adjust(accountant, code, CancellationToken.None));

        Assert.Equal(("ADJUSTMENT_NOT_ALLOWED", "ADJUSTMENT_NOT_ALLOWED"), (pending.Code, again.Code));
        Assert.Equal((true, "Adjust"), (ready.CanAdjust, ready.BlockerKind));
        Assert.Equal((repository.Saved.StatementId, PaymentStatus.Draft, accountant.Id),
            (adjustment.OriginalStatementId!.Value, adjustment.Status, adjustment.CreatedBy));
        Assert.Equal(PaymentStatus.Signed, repository.Saved.Status);
        Assert.False((await Revisions().View(accountant, code, CancellationToken.None)).CanAdjust);
    }

    private sealed class RevisionRepository : IPaymentRevisionRepository
    {
        public readonly List<PaymentRevisionRow> Rows = [];
        public bool Refuse;
        public RevisionDecisionOutcome Outcome = RevisionDecisionOutcome.Done;

        public Task<IReadOnlyList<PendingRevisionRow>> PendingAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PendingRevisionRow>>(
            [new(Guid.NewGuid(), "pending", "HD-2025-061", "CTCP Cảng Sao Biển", "2026-11", PaymentStatus.Submitted, 1, "Review", "Sai", "Kế toán", DateTime.UnixEpoch)]);

        public Task<RevisionDecisionOutcome> DecideAsync(Actor actor, Guid statementId, Guid requestId, string code, bool approve, string comment,
            bool confirmSigned, CancellationToken ct)
        {
            var i = Rows.FindIndex(r => r.Id == requestId && r.Status == ChangeRequestStatus.Pending);
            if (i < 0) return Task.FromResult(RevisionDecisionOutcome.Decided);
            if (Outcome == RevisionDecisionOutcome.Done)
                Rows[i] = Rows[i] with
                {
                    Status = approve ? ChangeRequestStatus.Approved : ChangeRequestStatus.Rejected, DecidedBy = actor.Name, Comment = comment,
                    DecidedAt = DateTime.UtcNow,
                };
            return Task.FromResult(Outcome);
        }

        public Task<IReadOnlyList<PaymentRevisionRow>> RequestsAsync(Guid statementId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentRevisionRow>>(Rows.ToList());

        public Task<string?> AdjustmentInProgressAsync(Guid statementId, CancellationToken ct) => Task.FromResult<string?>(null);

        public readonly List<PaymentAdjustmentRow> Adjustments = [];

        public Task<IReadOnlyList<PaymentAdjustmentRow>> AdjustmentsAsync(Guid statementId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentAdjustmentRow>>(Adjustments.ToList());

        public Task<Guid?> RequestAsync(Actor actor, Guid statementId, PaymentStatus[] from, string code, NewPaymentRevision request, CancellationToken ct)
        {
            if (Refuse) return Task.FromResult<Guid?>(null);
            var id = Guid.NewGuid();
            Rows.Add(new(id, request.Source, PaymentStatus.Submitted, request.LineIds, request.Description, request.Reason, ChangeRequestStatus.Pending,
                actor.Id, actor.Name, DateTime.UtcNow, null, null, null, null, null,
                request.File is null ? null : new FileMetadata(Guid.NewGuid(), request.FileName!, request.File.Size, request.FileContentType!, "key")));
            return Task.FromResult<Guid?>(id);
        }

        public Task<bool> WithdrawAsync(Actor actor, Guid statementId, Guid requestId, string code, string reason, CancellationToken ct)
        {
            var i = Rows.FindIndex(r => r.Id == requestId && r.Status == ChangeRequestStatus.Pending);
            if (i < 0) return Task.FromResult(false);
            Rows[i] = Rows[i] with { Status = ChangeRequestStatus.Withdrawn, WithdrawnReason = reason, WithdrawnAt = DateTime.UtcNow };
            return Task.FromResult(true);
        }
    }

    private sealed class Statements(FakeRepository payments, RevisionRepository revisions) : IPaymentCancellationRepository
    {
        public Task<bool> InScopeAsync(Guid accountantId, Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(Guid user, string permission, CancellationToken ct) => Task.FromResult(true);
        public Task<PaymentStatementRow?> FindAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<PaymentStatementRow?>(new(id, "HD-2025-061", "CTCP Cảng Sao Biển", Period, 0, payments.Saved!.Status, DateTime.UnixEpoch,
                null, false, revisions.Rows.Any(r => r.Status == ChangeRequestStatus.Pending), null));

        public Task<RunningStepRow?> RunningStepAsync(Guid id, CancellationToken ct) => Task.FromResult<RunningStepRow?>(null);
        public Task<RunningSigningRow?> RunningSigningAsync(Guid id, CancellationToken ct) => Task.FromResult<RunningSigningRow?>(null);
        public Task<(PaymentStatementRow[] Items, int Total)> SearchAsync(PaymentStatementFilter filter, CancellationToken ct) => throw new NotSupportedException();
        public Task<CancellationRequestRow[]> RequestsAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<PendingCancellationRow[]> PendingAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasPendingCancellationAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<Guid?> RequestAsync(Actor actor, Guid id, PaymentStatus[] from, string code, string reason, CancellationToken ct, Guid? scopedAccountant = null) =>
            throw new NotSupportedException();
        public Task<bool> DecideAsync(Actor actor, Guid id, Guid request, PaymentStatus[] from, bool approve, string code, string comment,
            CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Files : IContractFileStorage
    {
        public int Discarded;

        public async Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            await content.CopyToAsync(Stream.Null, ct);
            return new() { Name = filename, Size = length, StorageKey = "key" };
        }

        public void Discard(StagedContractFile file) => Discarded++;
        public Stream Open(FileMetadata file) => new MemoryStream();
    }
}
