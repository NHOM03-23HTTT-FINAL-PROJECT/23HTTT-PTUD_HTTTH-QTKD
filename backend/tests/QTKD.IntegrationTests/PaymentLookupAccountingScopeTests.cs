using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PaymentLookupAccountingScopeTests
{
    [Fact]
    public async Task Current_round_controls_lookup_detail_and_files_for_accountants()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        await using var db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();

        var accountant = new Actor(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Accounting");
        var manager = new Actor(Guid.NewGuid(), "AccountingManager", Guid.NewGuid(), "Accounting manager");
        var other = Guid.NewGuid();
        var customer = new Customer { CustomerId = Guid.NewGuid(), CustomerCode = "KH-DEMO", CustomerName = "Test customer" };
        var contract = new Contract
        {
            ContractId = Guid.NewGuid(), ContractCode = "HD-DEMO", CustomerId = customer.CustomerId, OwnerId = other,
            Title = "Test", ContractType = "Logistics", SourceMode = "blank", DocumentType = ContractDocumentType.Contract,
            CustomerSnapshot = "{}", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31),
            PaymentTerms = "30 days", Content = "Terms", Status = ContractStatus.Active
        };
        db.AddRange(customer, contract, new UserAccount
        {
            UserId = other, Username = "submitter", FullName = "Submitter",
            CompanyEmail = "submitter@example.invalid", DepartmentId = Guid.NewGuid(),
            Role = UserRole.Accountant, PasswordHash = "test fixture"
        });
        var own = Payment("BTT-OWN", accountant.Id, PaymentStatus.Draft);
        var assigned = Payment("BTT-ASSIGNED", other, PaymentStatus.Submitted);
        var reassigned = Payment("BTT-REASSIGNED", other, PaymentStatus.Submitted);
        var hiddenDraft = Payment("BTT-DRAFT", other, PaymentStatus.Draft);
        var current = Round(assigned, 1, accountant.Id);
        var old = Round(reassigned, 1, accountant.Id, withdrawn: true);
        Round(reassigned, 2, Guid.NewGuid());
        await db.SaveChangesAsync();

        var scoped = new PaymentWorkflowRepository(db, TimeProvider.System);
        var byCode = new PaymentRepository(db, null!);
        var filter = new PaymentFilter(customer.CustomerCode, null, null, null, null, PageSize: 1);

        var first = await scoped.List(accountant, filter, default);
        var second = await scoped.List(accountant, filter with { Page = 2 }, default);
        Assert.Equal(2, first.Total);
        Assert.Equal(new[] { assigned.Code, own.Code }, new[] { Assert.Single(first.Items).Code, Assert.Single(second.Items).Code }.Order());
        Assert.Equal(4, (await scoped.List(manager, filter, default)).Total);
        var sales = new Actor(other, "SalesStaff", Guid.NewGuid(), "Sales owner");
        var salesOutside = new Actor(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Another sales employee");
        Assert.Equal(4, (await scoped.List(sales, filter, default)).Total);
        Assert.Equal(0, (await scoped.List(salesOutside, filter, default)).Total);
        Assert.True(await byCode.CanReadAsAccountant(assigned.Code, accountant.Id, default));
        Assert.False(await byCode.CanReadAsAccountant(reassigned.Code, accountant.Id, default));
        Assert.False(await byCode.CanReadAsAccountant(hiddenDraft.Code, accountant.Id, default));

        var main = await byCode.ListAsync(accountant, new PaymentListQuery(Tab: "approval"), default);
        Assert.Equal(2, main.Counts.All);
        Assert.Equal(1, main.Total);
        Assert.Equal(new PaymentTabCounts(2, 1, 1, 0), main.Counts);
        var pendingInbox = await byCode.ApprovalInboxAsync(accountant.Id, false, default);
        Assert.Equal((1, 0), (pendingInbox.PendingCount, pendingInbox.ProcessedCount));
        var pending = Assert.Single(pendingInbox.Items);
        Assert.Equal((assigned.Code, current.RoundId), (pending.Code, pending.RoundId));
        var doneInbox = await byCode.ApprovalInboxAsync(accountant.Id, true, default);
        Assert.Equal((1, 0, 0), (doneInbox.PendingCount, doneInbox.ProcessedCount, doneInbox.Items.Count));
        db.AddRange(new[] { (own, "Pending"), (assigned, "Confirmed"), (reassigned, "Discrepancy") }.Select(x => new Reconciliation
        {
            ReconciliationId = Guid.NewGuid(), StatementId = x.Item1.StatementId,
            VolumeStatus = x.Item2, VolumeRequestedAt = DateTime.UtcNow
        }));
        await db.SaveChangesAsync();
        var open = await byCode.VolumeQueueAsync(new(), null, DateTime.UtcNow, default);
        Assert.Equal((1, 1, 2), (open.Total, open.Pending, open.Done));
        var closed = await byCode.VolumeQueueAsync(new(Tab: "done"), null, DateTime.UtcNow, default);
        Assert.Equal((2, 1, 2), (closed.Total, closed.Pending, closed.Done));

        var authorizedRound = await scoped.Round(accountant, assigned.StatementId, current.RoundId, default);
        Assert.Single(authorizedRound.Round.Steps);
        var unauthorizedRound = await Assert.ThrowsAsync<BusinessException>(
            () => scoped.Round(accountant, reassigned.StatementId, old.RoundId, default));
        var unauthorizedDetail = await Assert.ThrowsAsync<BusinessException>(
            () => scoped.Detail(accountant, reassigned.StatementId, default));
        var unauthorizedFile = await Assert.ThrowsAsync<BusinessException>(
            () => scoped.File(accountant, reassigned.StatementId, Guid.NewGuid(), default));
        Assert.All(new[] { unauthorizedRound, unauthorizedDetail, unauthorizedFile }, error => Assert.Equal(404, error.Status));

        var cancellationRepository = new PaymentCancellationRepository(db);
        var cancellation = new PaymentCancellationService(cancellationRepository);
        var legacyList = await cancellation.Search(accountant, new(null, null, null, null, null), default);
        Assert.Equal(2, legacyList.Total);
        Assert.Equal(new[] { own.StatementId, assigned.StatementId }.Order(), legacyList.Items.Select(item => item.Id).Order());
        Assert.Equal(4, (await cancellation.Search(manager, new(null, null, null, null, null), default)).Total);
        Assert.Equal(assigned.StatementId, (await cancellation.Get(accountant, assigned.StatementId, default)).Statement.Id);

        var reads = new PaymentService(byCode, TimeProvider.System);
        var issuance = new PaymentIssueService(byCode, reads, TimeProvider.System);
        var revisions = new PaymentRevisionService(byCode, new PaymentRevisionRepository(db), cancellationRepository, null!, reads);
        var unavailable = await Assert.ThrowsAsync<BusinessException>(() => cancellation.Get(accountant, reassigned.StatementId, default));
        var issuePreview = await Assert.ThrowsAsync<BusinessException>(() => issuance.IssuePreview(accountant, reassigned.Code, default));
        var revision = await Assert.ThrowsAsync<BusinessException>(() => revisions.View(accountant, reassigned.Code, default));
        var attachment = await Assert.ThrowsAsync<BusinessException>(() => revisions.File(accountant, reassigned.Code, Guid.NewGuid(), default));
        Assert.All(new[] { unavailable, issuePreview, revision, attachment }, error => Assert.Equal(404, error.Status));

        PaymentStatement Payment(string code, Guid creator, PaymentStatus status)
        {
            var statement = new PaymentStatement
            {
                StatementId = Guid.NewGuid(), Code = code, CreatedBy = creator, ContractId = contract.ContractId,
                Status = status, BillingPeriod = "2026-11", CreatedAt = DateTime.UtcNow, PriceListId = Guid.NewGuid(),
                VolumePeriodId = Guid.NewGuid(), CustomerNameSnapshot = customer.CustomerName
            };
            db.Add(statement);
            return statement;
        }

        ApprovalRound Round(PaymentStatement statement, int number, Guid assignee, bool withdrawn = false)
        {
            var round = new ApprovalRound
            {
                RoundId = Guid.NewGuid(), StatementId = statement.StatementId, RecordType = DocumentRecordType.PaymentStatement,
                RoundNo = number, SubmittedBy = statement.CreatedBy, SubmittedAt = DateTime.UtcNow,
                RecordSnapshot = "{}", RecordVersion = number,
                Result = withdrawn ? ApprovalResult.Withdrawn : ApprovalResult.Running,
                EndedAt = withdrawn ? DateTime.UtcNow : null
            };
            db.AddRange(round, new ApprovalStep
            {
                StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = 1, AssigneeId = assignee,
                StepName = "Duyệt kế toán", AssignedAt = round.SubmittedAt,
                StepStatus = withdrawn ? ApprovalStepStatus.Skipped : ApprovalStepStatus.Pending
            });
            return round;
        }
    }
}
