using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class CustomerContractLookupRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid owner = Guid.NewGuid(), lawyer = Guid.NewGuid(), sales = Guid.NewGuid(), legal = Guid.NewGuid();
    private readonly Guid alpha = Guid.NewGuid(), beta = Guid.NewGuid();
    private readonly Guid reviewed, reviewedLater, unreviewed;

    public CustomerContractLookupRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        foreach (var (id, dept, role) in new[] { (owner, sales, UserRole.SalesStaff), (lawyer, legal, UserRole.LegalStaff) })
            db.Add(new UserAccount { UserId = id, Username = id.ToString(), CompanyEmail = id + "@example.invalid", FullName = "Người " + role,
                DepartmentId = dept, Role = role, Status = UserStatus.Active, PasswordHash = "test-only" });
        db.Add(new Customer { CustomerId = alpha, CustomerCode = "KH-000001", CustomerName = "Công ty Alpha", TaxCode = "0100000001",
            Address = "Hà Nội", LegalRepresentative = "Đại diện", AccountManagerId = owner, Status = ActiveStatus.Suspended,
            StatusDecisionType = CustomerDecisionType.Suspend, StatusReason = "Nợ quá hạn", StatusDecidedAt = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc) });
        db.Add(new Customer { CustomerId = beta, CustomerCode = "KH-000002", CustomerName = "Công ty Beta", TaxCode = "0100000002",
            Address = "Hải Phòng", LegalRepresentative = "Đại diện", AccountManagerId = owner });
        reviewed = Add("HD-001", alpha, new(2026, 1, 1), new(2026, 12, 31), ContractStatus.Active);
        reviewedLater = Add("HD-002", alpha, new(2027, 1, 1), new(2027, 12, 31), ContractStatus.Signed);
        unreviewed = Add("HD-003", beta, new(2026, 1, 1), new(2026, 12, 31), ContractStatus.Active);
        Add("HD-004", alpha, new(2026, 1, 1), new(2026, 12, 31), ContractStatus.Active);
        Review(reviewed); Review(reviewedLater);
        Appendix("PL-001", reviewed, ContractStatus.Active, new(2026, 6, 1));
        Appendix("PL-002", reviewed, ContractStatus.Draft, new(2026, 7, 1));
        db.SaveChanges(); db.ChangeTracker.Clear();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
    private Actor Lawyer => new(lawyer, "LegalStaff", legal, "Luật sư");
    private ContractRepository Repository() => new(db);

    private Guid Add(string code, Guid customer, DateOnly start, DateOnly end, ContractStatus status, Guid? parent = null)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(new Contract { ContractId = id, ContractCode = code, Title = "Tiêu đề " + code, ContractType = "Logistics",
            SourceMode = "blank", DocumentType = parent is null ? ContractDocumentType.Contract : ContractDocumentType.Appendix,
            ParentContractId = parent, CustomerId = customer, CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = sales,
            StartDate = start, EndDate = end, PaymentTerms = "30 ngày", Content = "Điều khoản", Status = status,
            CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch });
        return id;
    }

    private void Appendix(string code, Guid parent, ContractStatus status, DateOnly from)
    {
        var id = Add(code, alpha, from, new(2026, 12, 31), status, parent);
        db.Add(new AppendixDetails { ContractId = id, CreatedBy = owner, AdjustmentTypes = """["term"]""", EffectiveFrom = from, Reason = "Gia hạn" });
    }

    private void Review(Guid contract)
    {
        var round = Guid.NewGuid();
        db.Add(new ApprovalRound { RoundId = round, ContractId = contract, RoundNo = 1, SubmittedBy = owner, SubmittedAt = DateTime.UnixEpoch, RecordSnapshot = "{}" });
        db.Add(new ApprovalStep { StepId = Guid.NewGuid(), RoundId = round, StepName = "Pháp chế rà soát", StepOrder = 1, AssigneeId = lawyer });
    }

    [Fact]
    public async Task Customers_are_those_with_a_contract_in_scope()
    {
        var (items, total) = await Repository().CustomersAsync(Lawyer, "", 1, 20, default);
        var only = Assert.Single(items);
        Assert.Equal((1, "KH-000001", 2), (total, only.Code, only.Contracts));
        Assert.Null(await Repository().CustomerAsync(Lawyer, "KH-000002", default));
    }

    [Theory]
    [InlineData("alpha", 1)]
    [InlineData("cong ty alpha", 1)]
    [InlineData("0100000001", 1)]
    [InlineData("kh-000002", 0)]
    public async Task Customers_match_name_code_or_tax_code(string term, int expected) =>
        Assert.Equal(expected, (await Repository().CustomersAsync(Lawyer, term, 1, 20, default)).Total);

    [Fact]
    public async Task Customer_view_carries_suspension()
    {
        var customer = await Repository().CustomerAsync(Lawyer, "KH-000001", default);
        Assert.Equal(("Suspended", "Nợ quá hạn"), (customer!.Status, customer.StatusReason));
    }

    [Fact]
    public async Task Contracts_filter_by_status_and_overlapping_term()
    {
        var repository = Repository();
        var all = await repository.ContractsAsync(Lawyer, alpha, new(null, null, null), default);
        Assert.Equal(["HD-002", "HD-001"], all.Select(c => c.Code));
        Assert.Equal(1, all.Single(c => c.Code == "HD-001").Appendices);
        Assert.Equal(["HD-002"], (await repository.ContractsAsync(Lawyer, alpha, new(ContractStatus.Signed, null, null), default)).Select(c => c.Code));
        Assert.Equal(["HD-001"], (await repository.ContractsAsync(Lawyer, alpha, new(null, new(2026, 12, 1), new(2026, 12, 31)), default)).Select(c => c.Code));
        Assert.Null(await repository.ContractAsync(Lawyer, beta, "HD-003", default));
    }

    [Fact]
    public async Task Appendices_hide_drafts()
    {
        var appendix = Assert.Single(await Repository().AppendicesAsync(reviewed, default));
        Assert.Equal(("PL-001", """["term"]"""), (appendix.Code, appendix.AdjustmentTypes));
        Assert.Null(await Repository().AppendixAsync(reviewed, "PL-002", default));
    }

    [Fact]
    public async Task Supplement_request_is_logged_and_notifies_owner()
    {
        var repository = Repository();
        var document = (await repository.AppendixAsync(reviewed, "PL-001", default))!;
        await repository.AddSupplementRequestAsync(Lawyer, document, "Thiếu biên bản đối chiếu", default);
        var log = await db.Set<AuditLog>().SingleAsync();
        Assert.Equal((document.Id, ContractRepository.SupplementRequested, lawyer, "Thiếu biên bản đối chiếu"),
            (log.EntityId!.Value, log.Action, log.ActorId!.Value, log.Note));
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal((owner, document.Id), (notification.RecipientId, notification.RecordId));
        Assert.Equal(NotificationKinds.SupplementRequested, NotificationKinds.Of(notification.Content));
    }
}
