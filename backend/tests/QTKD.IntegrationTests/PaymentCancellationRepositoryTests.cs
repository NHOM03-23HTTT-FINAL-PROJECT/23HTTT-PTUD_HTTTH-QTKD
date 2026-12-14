using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using RolePermission = QTKD.Domain.Identity.RolePermission;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Payments;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed partial class PaymentCancellationRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid accountant = Guid.NewGuid(), colleague = Guid.NewGuid(), manager = Guid.NewGuid(), member = Guid.NewGuid(), chair = Guid.NewGuid(), retired = Guid.NewGuid();
    private readonly Guid submitted = Guid.NewGuid(), signing = Guid.NewGuid(), issued = Guid.NewGuid(), round = Guid.NewGuid(), session = Guid.NewGuid();

    public PaymentCancellationRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        User(accountant, UserRole.Accountant, UserStatus.Active);
        User(colleague, UserRole.Accountant, UserStatus.Active);
        User(manager, UserRole.AccountingManager, UserStatus.Active);
        User(member, UserRole.BoardMember, UserStatus.Active);
        User(chair, UserRole.BoardChair, UserStatus.Active);
        User(retired, UserRole.BoardMember, UserStatus.Disabled);
        var alpha = Contract("HD-001");
        var beta = Contract("HD-002");
        Statement(submitted, alpha, "2026-10", PaymentStatus.Submitted, "Cong ty Alpha", new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc));
        Statement(signing, beta, "2026-10", PaymentStatus.Signing, "Cong ty Beta", new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc));
        Statement(issued, alpha, "2026-09", PaymentStatus.Issued, "Cong ty Alpha", new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc));
        db.Add(new ApprovalRound { RoundId = round, RecordType = DocumentRecordType.PaymentStatement, StatementId = submitted, RecordVersion = 1, RoundNo = 1,
            SubmittedBy = accountant, SubmittedAt = DateTime.UnixEpoch, Result = ApprovalResult.Running, RecordSnapshot = "{}" });
        db.Add(new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round, StepName = "Kế toán trưởng", StepOrder = 1, StepStatus = ApprovalStepStatus.Completed,
            Decision = ApprovalDecision.Approve });
        db.Add(new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round, StepName = "Giám đốc", StepOrder = 2, StepStatus = ApprovalStepStatus.Pending,
            AssignedAt = DateTime.UnixEpoch });
        db.Add(new SigningSession { SigningSessionId = session, RecordType = DocumentRecordType.PaymentStatement, StatementId = signing,
            ProviderSessionId = "local", Status = SigningStatus.Signing, CompanySignerId = chair, CustomerSignerName = "Khach", CustomerSignerEmail = "k@example.invalid",
            SentBy = accountant, SentAt = DateTime.UnixEpoch });
        db.Add(new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, PaymentStatementId = signing, SigningSessionId = session,
            Recipient = "k@example.invalid", Body = "invite", State = "Pending", NextAttemptAt = DateTime.UnixEpoch, CreatedAt = DateTime.UnixEpoch });
        db.Add(new Reconciliation { ReconciliationId = Guid.NewGuid(), StatementId = signing, SentToCustomerAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            CustomerContactName = "Chị Lan", CustomerEmail = "lan@khach.invalid" });
        db.SaveChanges(); db.ChangeTracker.Clear();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
    private PaymentCancellationRepository Repository() => new(db);
    private Actor Accountant => new(accountant, "Accountant", Guid.NewGuid(), "Kế toán");
    private Actor Member => new(member, "BoardMember", Guid.NewGuid(), "Giám đốc");
    private static PaymentStatementFilter All => new(null, "", null, 1, 20);
    private static readonly PaymentStatus[] Open = PaymentCancellationService.Cancellable;
    private const string Code = "HD-002 kỳ 2026-10";

    private void User(Guid id, UserRole role, UserStatus status) =>
        db.Add(new UserAccount { UserId = id, Username = id.ToString(), CompanyEmail = id + "@example.invalid", FullName = role.ToString(),
            DepartmentId = Guid.NewGuid(), Role = role, Status = status, PasswordHash = "test-only" });

    private Guid Contract(string code)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(new Contract { ContractId = id, ContractCode = code, Title = code, ContractType = "Logistics", SourceMode = "blank",
            DocumentType = ContractDocumentType.Contract, CustomerId = Guid.NewGuid(), CustomerSnapshot = "{}", OwnerId = accountant, OwningDepartmentId = Guid.NewGuid(),
            StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), PaymentTerms = "30 ngày", Content = "Điều khoản", Status = ContractStatus.Active,
            CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch });
        return id;
    }

    private void Statement(Guid id, Guid contract, string period, PaymentStatus status, string customer, DateTime created) =>
        db.Add(new PaymentStatement { StatementId = id, Code = $"BTT-{id:N}", ContractId = contract, BillingPeriod = period, PriceListId = Guid.NewGuid(), VolumePeriodId = Guid.NewGuid(),
            CustomerNameSnapshot = customer, Status = status, Subtotal = 1_000, TotalAmount = 1_000, CreatedBy = accountant, CreatedAt = created,
            IssuedAt = status == PaymentStatus.Issued ? created : null, IsLocked = status == PaymentStatus.Issued });

    [Fact]
    public async Task Search_filters_by_text_status_and_period()
    {
        var repository = Repository();
        var (items, total) = await repository.SearchAsync(All, default);
        Assert.Equal(3, total);
        Assert.Equal(new[] { submitted, signing, issued }, items.Select(i => i.Id));
        Assert.Equal(new[] { submitted, issued }, (await repository.SearchAsync(All with { Term = "hd-001" }, default)).Items.Select(i => i.Id));
        Assert.Equal(new[] { signing }, (await repository.SearchAsync(All with { Term = "beta" }, default)).Items.Select(i => i.Id));
        Assert.Equal(new[] { issued }, (await repository.SearchAsync(All with { Status = PaymentStatus.Issued }, default)).Items.Select(i => i.Id));
        Assert.Equal(new[] { issued }, (await repository.SearchAsync(All with { Period = "2026-09" }, default)).Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Accountant_scope_covers_own_statements_and_steps_of_the_latest_round()
    {
        var repository = Repository();
        var scoped = All with { Accountant = colleague };
        Assert.Empty((await repository.SearchAsync(scoped, default)).Items);
        Assert.Equal(3, (await repository.SearchAsync(All with { Accountant = accountant }, default)).Total);

        db.Add(new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round, StepName = "Duyệt kế toán", StepOrder = 3,
            StepStatus = ApprovalStepStatus.Pending, AssigneeId = colleague });
        await db.SaveChangesAsync();
        Assert.Equal(new[] { submitted }, (await repository.SearchAsync(scoped, default)).Items.Select(i => i.Id));
        Assert.True(await repository.InScopeAsync(colleague, submitted, default));
        Assert.False(await repository.InScopeAsync(colleague, signing, default));

        db.Add(new ApprovalRound { RoundId = Guid.NewGuid(), RecordType = DocumentRecordType.PaymentStatement, StatementId = submitted, RecordVersion = 2,
            RoundNo = 2, SubmittedBy = accountant, SubmittedAt = DateTime.UnixEpoch, Result = ApprovalResult.Running, RecordSnapshot = "{}" });
        await db.SaveChangesAsync();
        Assert.False(await repository.InScopeAsync(colleague, submitted, default));
    }

    [Fact]
    public async Task Request_rechecks_the_accountant_scope_on_the_locked_statement()
    {
        var repository = Repository();
        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            repository.RequestAsync(new Actor(colleague, "Accountant", Guid.NewGuid(), "Kế toán"), signing, Open, Code, "Lý do", default, colleague));
        Assert.Equal(404, error.Status);
        Assert.False(await repository.HasPendingCancellationAsync(signing, default));
        Assert.NotNull(await repository.RequestAsync(Accountant, signing, Open, Code, "Lý do", default, accountant));
    }

    [Fact]
    public async Task Permission_follows_the_role_grants_of_active_users()
    {
        var repository = Repository();
        db.Add(new RolePermission { Role = UserRole.AccountingManager, PermissionCode = "payments.cancel" });
        await db.SaveChangesAsync();
        Assert.True(await repository.HasPermissionAsync(manager, "payments.cancel", default));
        Assert.False(await repository.HasPermissionAsync(manager, "payments.cancel-approve", default));
        Assert.False(await repository.HasPermissionAsync(colleague, "payments.cancel", default));
    }

    [Fact]
    public async Task Decision_on_a_chief_accountant_request_reaches_the_requester_and_the_creator_once()
    {
        var repository = Repository();
        var chief = new Actor(manager, "AccountingManager", Guid.NewGuid(), "Kế toán trưởng");
        var request = (await repository.RequestAsync(chief, signing, Open, Code, "Sai đơn giá", default))!.Value;
        Assert.True(await repository.DecideAsync(Member, signing, request, Open, true, Code, "Đồng ý", default));
        var decided = $"Đề nghị hủy bảng thanh toán {Code} đã được chấp thuận. Ý kiến: Đồng ý";
        var recipients = await db.Notifications.Where(n => n.Content == decided).Select(n => n.RecipientId).ToArrayAsync();
        Assert.Equal(new[] { accountant, manager }.Order(), recipients.Order());
    }

    [Fact]
    public async Task Detail_reads_the_running_step_signing_session_and_customer_send()
    {
        var repository = Repository();
        Assert.Equal(new RunningStepRow("Giám đốc", null, ApprovalStepStatus.Pending), await repository.RunningStepAsync(submitted, default));
        Assert.Null(await repository.RunningSigningAsync(submitted, default));
        Assert.Equal(SigningStatus.Signing, (await repository.RunningSigningAsync(signing, default))!.Status);
        Assert.Equal(new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), (await repository.FindAsync(signing, default))!.SentToCustomerAt);
        Assert.Null((await repository.FindAsync(submitted, default))!.SentToCustomerAt);
    }

    [Fact]
    public async Task Request_is_pending_notifies_the_active_board_and_blocks_a_second_one()
    {
        var repository = Repository();
        var request = await repository.RequestAsync(Accountant, signing, Open, Code, "Khách chấm dứt", default);
        Assert.NotNull(request);
        Assert.Null(await repository.RequestAsync(Accountant, signing, Open, Code, "Lần hai", default));
        Assert.True(await repository.HasPendingCancellationAsync(signing, default));
        Assert.True((await repository.FindAsync(signing, default))!.PendingCancellation);

        var notices = await db.Notifications.Where(n => n.RecordId == signing).ToArrayAsync();
        Assert.Equal(new[] { chair, member }.Order(), notices.Select(n => n.RecipientId).Order());
        Assert.All(notices, n => Assert.Equal($"Đề nghị hủy bảng thanh toán {Code} chờ Ban Giám đốc quyết định. Lý do: Khách chấm dứt", n.Content));
        Assert.All(notices, n => Assert.Equal(SendStatus.Pending, n.SendStatus));

        var pending = (await repository.PendingAsync(default)).Single();
        Assert.Equal((request!.Value, signing, "Accountant", "Khách chấm dứt"), (pending.RequestId, pending.Statement.Id, pending.RequestedBy, pending.Reason));
        var audit = await db.AuditLogs.SingleAsync(a => a.EntityId == signing);
        Assert.Equal((PaymentCancellationRepository.Requested, "Signing", "Signing"), (audit.Action, audit.StatusBefore, audit.StatusAfter));
    }

    [Fact]
    public async Task Request_is_refused_while_a_revision_request_is_pending()
    {
        db.Add(new ChangeRequest { RequestId = Guid.NewGuid(), RequestType = ChangeRequestType.Revision, RecordType = DocumentRecordType.PaymentStatement,
            StatementId = signing, Reason = "Sai đơn giá", Status = ChangeRequestStatus.Pending, RequestedBy = accountant, RequestedAt = DateTime.UnixEpoch });
        await db.SaveChangesAsync();
        var repository = Repository();
        Assert.True((await repository.FindAsync(signing, default))!.PendingRevision);
        Assert.Null(await repository.RequestAsync(Accountant, signing, Open, Code, "Lý do", default));
        Assert.Null(await repository.RequestAsync(Accountant, issued, Open, Code, "Lý do", default));
    }

    [Fact]
    public async Task Approval_cancels_the_signing_statement_in_one_step()
    {
        var repository = Repository();
        var request = (await repository.RequestAsync(Accountant, signing, Open, Code, "Khách chấm dứt", default))!.Value;
        Assert.True(await repository.DecideAsync(Member, signing, request, Open, true, Code, "Đồng ý", default));
        Assert.False(await repository.DecideAsync(Member, signing, request, Open, false, Code, "Lại", default));
        db.ChangeTracker.Clear();

        Assert.Equal(PaymentStatus.Cancelled, (await db.Set<PaymentStatement>().SingleAsync(s => s.StatementId == signing)).Status);
        var signingSession = await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == session);
        Assert.Equal((SigningStatus.Cancelled, "Khách chấm dứt"), (signingSession.Status, signingSession.Reason));
        Assert.Equal("Cancelled", (await db.Set<MailOutbox>().SingleAsync(m => m.SigningSessionId == session)).State);
        var decided = (await repository.RequestsAsync(signing, default)).Single();
        Assert.Equal((ChangeRequestStatus.Approved, "BoardMember", "Đồng ý"), (decided.Status, decided.DecidedBy, decided.Comment));
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content == $"Đề nghị hủy bảng thanh toán {Code} đã được chấp thuận. Ý kiến: Đồng ý");
        Assert.Equal(new[] { PaymentCancellationRepository.Approved, PaymentCancellationRepository.Requested, PaymentCancellationRepository.Cancelled },
            (await db.AuditLogs.Where(a => a.EntityId == signing).Select(a => a.Action).ToArrayAsync()).Order());
        Assert.False(await repository.HasPendingCancellationAsync(signing, default));
    }

    [Fact]
    public async Task Approval_ends_the_running_approval_round_and_notifies_its_assignee()
    {
        var repository = Repository();
        var open = await db.Set<ApprovalStep>().SingleAsync(s => s.RoundId == round && s.StepOrder == 2);
        open.AssigneeId = chair;
        await db.SaveChangesAsync();
        var request = (await repository.RequestAsync(Accountant, submitted, Open, "HD-001 kỳ 2026-10", "Sai kỳ", default))!.Value;
        Assert.True(await repository.DecideAsync(Member, submitted, request, Open, true, "HD-001 kỳ 2026-10", "Đồng ý", default));
        db.ChangeTracker.Clear();
        Assert.Equal(PaymentStatus.Cancelled, (await db.Set<PaymentStatement>().SingleAsync(s => s.StatementId == submitted)).Status);
        var ended = await db.Set<ApprovalRound>().SingleAsync(r => r.RoundId == round);
        Assert.Equal((ApprovalResult.Withdrawn, "StatementCancelled"), (ended.Result, ended.EndReason));
        Assert.NotNull(ended.EndedAt);
        var steps = await db.Set<ApprovalStep>().Where(s => s.RoundId == round).OrderBy(s => s.StepOrder).Select(s => s.StepStatus).ToArrayAsync();
        Assert.Equal(new[] { ApprovalStepStatus.Completed, ApprovalStepStatus.Skipped }, steps);
        Assert.Contains(db.Notifications, n => n.RecipientId == chair && n.RecordId == submitted
            && n.Content == "Đề nghị hủy bảng thanh toán HD-001 kỳ 2026-10 đã được chấp thuận. Ý kiến: Đồng ý");
    }

    [Fact]
    public async Task Rejection_keeps_the_statement_in_its_flow()
    {
        var repository = Repository();
        var request = (await repository.RequestAsync(Accountant, signing, Open, Code, "Lý do", default))!.Value;
        Assert.True(await repository.DecideAsync(Member, signing, request, Open, false, Code, "Chưa đủ căn cứ", default));
        db.ChangeTracker.Clear();
        var decided = (await repository.RequestsAsync(signing, default)).Single();
        Assert.Equal((ChangeRequestStatus.Rejected, "Chưa đủ căn cứ"), (decided.Status, decided.Comment));
        Assert.Equal(PaymentStatus.Signing, (await db.Set<PaymentStatement>().SingleAsync(s => s.StatementId == signing)).Status);
        Assert.Equal(SigningStatus.Signing, (await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == session)).Status);
        Assert.Contains(db.Notifications, n => n.RecipientId == accountant && n.Content == $"Đề nghị hủy bảng thanh toán {Code} không được chấp thuận. Ý kiến: Chưa đủ căn cứ");
        Assert.Empty(await repository.PendingAsync(default));
        Assert.False(await db.Set<MailOutbox>().AnyAsync(m => m.Purpose == PaymentCancellationRepository.CustomerNotice));
    }

    [Fact]
    public async Task Approval_emails_the_customer_only_when_the_figures_were_sent()
    {
        var repository = Repository();
        var sent = (await repository.RequestAsync(Accountant, signing, Open, Code, "Khách chấm dứt", default))!.Value;
        var unsent = (await repository.RequestAsync(Accountant, submitted, Open, "HD-001 kỳ 2026-10", "Sai kỳ", default))!.Value;
        Assert.True(await repository.DecideAsync(Member, signing, sent, Open, true, Code, "Đồng ý", default));
        Assert.True(await repository.DecideAsync(Member, submitted, unsent, Open, true, "HD-001 kỳ 2026-10", "Đồng ý", default));
        db.ChangeTracker.Clear();

        var notice = await db.Set<MailOutbox>().SingleAsync(m => m.Purpose == PaymentCancellationRepository.CustomerNotice);
        Assert.Equal((signing, "lan@khach.invalid", "customer", "Pending"), (notice.PaymentStatementId!.Value, notice.Recipient, notice.Party, notice.State));
        Assert.Equal($"Hủy bảng thanh toán BTT-{signing:N} · kỳ 10/2026", notice.Subject);
        Assert.StartsWith("Kính gửi Chị Lan,", notice.Body);
    }

    [Fact]
    public async Task Notice_worker_sends_due_emails_and_backs_off_after_a_failure()
    {
        var repository = Repository();
        var request = (await repository.RequestAsync(Accountant, signing, Open, Code, "Khách chấm dứt", default))!.Value;
        await repository.DecideAsync(Member, signing, request, Open, true, Code, "Đồng ý", default);
        db.ChangeTracker.Clear();
        var worker = new PaymentNoticeWorker(null!, TimeProvider.System, NullLogger<PaymentNoticeWorker>.Instance);

        var failing = new Mail(fail: true);
        await worker.DeliverDue(db, failing, default);
        db.ChangeTracker.Clear();
        var notice = await db.Set<MailOutbox>().SingleAsync(m => m.Purpose == PaymentCancellationRepository.CustomerNotice);
        Assert.Equal(("Failed", 1), (notice.State, notice.Attempts));
        Assert.True(notice.NextAttemptAt > DateTime.UtcNow);

        notice.NextAttemptAt = DateTime.UnixEpoch;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var working = new Mail(fail: false);
        await worker.DeliverDue(db, working, default);
        await worker.DeliverDue(db, working, default);
        db.ChangeTracker.Clear();
        Assert.Equal("Sent", (await db.Set<MailOutbox>().SingleAsync(m => m.Id == notice.Id)).State);
        Assert.Equal(["lan@khach.invalid"], working.Recipients);
    }

    private sealed class Mail(bool fail) : IPriceMailSender
    {
        public List<string> Recipients { get; } = [];
        public Task Send(string recipient, string subject, string body, string htmlBody, string attachmentName, byte[] attachment, CancellationToken ct)
        {
            if (fail) throw new InvalidOperationException("smtp down");
            Recipients.Add(recipient);
            return Task.CompletedTask;
        }
    }
}
