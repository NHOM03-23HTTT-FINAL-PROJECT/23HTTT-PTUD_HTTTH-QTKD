using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

// Revision decisions on the statements seeded by the cancellation fixture.
public sealed partial class PaymentCancellationRepositoryTests
{
    private PaymentRevisionRepository Revisions() => new(db);

    private async Task<Guid> Revision(Guid statement) =>
        (await Revisions().RequestAsync(Accountant, statement, PaymentRevisionService.Requestable, "BTT-1",
            new NewPaymentRevision("Review", [], "Ghi trùng 38 cont", "Giảm 38 cont", null, null, null), default))!.Value;

    private Task<PaymentStatus> StatusOf(Guid statement) =>
        db.Set<PaymentStatement>().AsNoTracking().Where(s => s.StatementId == statement).Select(s => s.Status).SingleAsync();

    [Fact]
    public async Task Approved_revision_moves_an_unsigned_statement_to_revision_and_stops_its_round()
    {
        var open = await db.Set<ApprovalStep>().SingleAsync(s => s.RoundId == round && s.StepOrder == 2);
        open.AssigneeId = chair;
        await db.SaveChangesAsync();
        var request = await Revision(submitted);
        Assert.Equal(request, Assert.Single(await Revisions().PendingAsync(default)).RequestId);

        Assert.Equal(RevisionDecisionOutcome.Done, await Revisions().DecideAsync(Member, submitted, request, "BTT-1", true, "Đồng ý", false, default));
        Assert.Equal(RevisionDecisionOutcome.Decided, await Revisions().DecideAsync(Member, submitted, request, "BTT-1", false, "Lại", false, default));
        db.ChangeTracker.Clear();

        Assert.Equal(PaymentStatus.Revision, await StatusOf(submitted));
        var ended = await db.Set<ApprovalRound>().SingleAsync(r => r.RoundId == round);
        Assert.Equal((ApprovalResult.RevisionRequested, "RevisionApproved"), (ended.Result, ended.EndReason));
        Assert.Equal(ApprovalStepStatus.Skipped, (await db.Set<ApprovalStep>().SingleAsync(s => s.RoundId == round && s.StepOrder == 2)).StepStatus);
        var decided = Assert.Single(await Revisions().RequestsAsync(submitted, default));
        Assert.Equal((ChangeRequestStatus.Approved, "BoardMember", "Đồng ý"), (decided.Status, decided.DecidedBy, decided.Comment));
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content.Contains("chuyển sang Yêu cầu sửa"));
        Assert.Contains(db.Notifications, n => n.RecipientId == chair && n.Content.Contains("lượt duyệt bảng dừng lại"));
        Assert.Empty(await Revisions().PendingAsync(default));
    }

    [Fact]
    public async Task Statement_signed_after_the_request_needs_confirmation_and_keeps_its_content()
    {
        var request = await Revision(signing);
        var statement = await db.Set<PaymentStatement>().SingleAsync(s => s.StatementId == signing);
        statement.Status = PaymentStatus.Signed;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(RevisionDecisionOutcome.SignedConfirm, await Revisions().DecideAsync(Member, signing, request, "BTT-1", true, "Đồng ý", false, default));
        Assert.Equal(ChangeRequestStatus.Pending, Assert.Single(await Revisions().RequestsAsync(signing, default)).Status);
        Assert.Equal(RevisionDecisionOutcome.Done, await Revisions().DecideAsync(Member, signing, request, "BTT-1", true, "Đồng ý", true, default));
        db.ChangeTracker.Clear();

        Assert.Equal(PaymentStatus.Signed, await StatusOf(signing));
        Assert.Equal(SigningStatus.Signing, (await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == session)).Status);
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content.Contains("hãy lập bảng điều chỉnh"));
    }

    [Fact]
    public async Task Rejection_keeps_the_flow_and_a_cancelled_statement_closes_the_request()
    {
        var rejected = await Revision(signing);
        Assert.Equal(RevisionDecisionOutcome.Done, await Revisions().DecideAsync(Member, signing, rejected, "BTT-1", false, "Chưa đủ căn cứ", false, default));
        var closed = await Revision(submitted);
        var statement = await db.Set<PaymentStatement>().SingleAsync(s => s.StatementId == submitted);
        statement.Status = PaymentStatus.Cancelled;
        await db.SaveChangesAsync();
        Assert.Equal(RevisionDecisionOutcome.Closed, await Revisions().DecideAsync(Member, submitted, closed, "BTT-1", true, "Đồng ý", false, default));
        db.ChangeTracker.Clear();

        Assert.Equal((PaymentStatus.Signing, PaymentStatus.Cancelled), (await StatusOf(signing), await StatusOf(submitted)));
        Assert.Equal(SigningStatus.Signing, (await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == session)).Status);
        Assert.Equal(ChangeRequestStatus.Rejected, Assert.Single(await Revisions().RequestsAsync(signing, default)).Status);
        Assert.Equal(ChangeRequestStatus.Rejected, Assert.Single(await Revisions().RequestsAsync(submitted, default)).Status);
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content.Contains("không được Giám đốc duyệt"));
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content.Contains("đã đóng vì bảng đã bị hủy"));
    }
}
