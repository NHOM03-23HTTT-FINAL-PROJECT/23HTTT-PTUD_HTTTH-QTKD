using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Service = QTKD.Domain.Entities.Service;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class BillingDossierRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Guid accountant = Guid.NewGuid(), customer = Guid.NewGuid(), other = Guid.NewGuid(), decision = Guid.NewGuid(), service = Guid.NewGuid();
    private readonly Guid locked = Guid.NewGuid(), draftLine = Guid.NewGuid(), pending = Guid.NewGuid(), billed = Guid.NewGuid(), elsewhere = Guid.NewGuid();
    private readonly Guid contract = Guid.NewGuid();

    public BillingDossierRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount { UserId = accountant, Username = "acc", CompanyEmail = "acc@example.invalid", FullName = "Kế toán",
            DepartmentId = Guid.NewGuid(), Role = UserRole.Accountant, Status = UserStatus.Active, PasswordHash = "test-only" });
        Customer(customer, "KH-1", "Beta", ActiveStatus.Suspended);
        Customer(other, "KH-2", "Alpha", ActiveStatus.Active);
        db.Add(new Service { ServiceId = service, ServiceCode = "DV-1", ServiceName = "Vận chuyển", Unit = "chuyến" });
        var otherContract = Contract(other, "HD-2");
        Contract(customer, "HD-1", contract);
        var lockedPeriod = Period(contract, "2026-11", VolumeStatus.Locked);
        var draftPeriod = Period(contract, "2026-12", VolumeStatus.Draft);
        Line(locked, lockedPeriod, "Confirmed");
        Line(pending, lockedPeriod, "Pending");
        Line(billed, lockedPeriod, "Confirmed");
        Line(draftLine, draftPeriod, "Confirmed");
        Line(elsewhere, Period(otherContract, "2026-11", VolumeStatus.Locked), "Confirmed");
        var statement = Guid.NewGuid();
        db.Add(new PaymentStatement { StatementId = statement, Code = "BTT-TEST-1", ContractId = contract, BillingPeriod = "2026-11", PriceListId = Guid.NewGuid(),
            VolumePeriodId = lockedPeriod, CustomerNameSnapshot = "Beta", Status = PaymentStatus.Approved, TotalAmount = 500, CreatedBy = accountant,
            CreatedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) });
        db.Add(new PaymentStatementLine { LineId = Guid.NewGuid(), StatementId = statement, PriceListLineId = Guid.NewGuid(), VolumeLineId = billed, Quantity = 1 });
        db.Add(new Attachment { AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.VolumeLine, VolumeLineId = locked, FileName = "phieu.pdf",
            FilePath = "x", FileSize = 2048, ContentType = "application/pdf", UploadedBy = accountant, UploadedAt = DateTime.UnixEpoch });
        db.SaveChanges(); db.ChangeTracker.Clear();
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private void Customer(Guid id, string code, string name, ActiveStatus status) =>
        db.Add(new Customer { CustomerId = id, CustomerCode = code, CustomerName = name, TaxCode = code == "KH-1" ? "0123456789" : "0987654321", Address = "A", LegalRepresentative = "R",
            AccountManagerId = accountant, Status = status, StatusDecisionId = status == ActiveStatus.Suspended ? decision : null,
            StatusDecidedAt = status == ActiveStatus.Suspended ? new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc) : null, StatusReason = "Công nợ",
            StatusReviewMetadata = JsonSerializer.Serialize(new { plan = Array.Empty<object>() }) });

    private Guid Contract(Guid owner, string code, Guid? id = null)
    {
        var contractId = id ?? Guid.NewGuid();
        db.Contracts.Add(new Contract { ContractId = contractId, ContractCode = code, Title = code, ContractType = "Logistics", SourceMode = "blank",
            DocumentType = ContractDocumentType.Contract, CustomerId = owner, CustomerSnapshot = "{}", OwnerId = accountant, OwningDepartmentId = Guid.NewGuid(),
            StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), PaymentTerms = "30 ngày", Content = "Điều khoản", Status = ContractStatus.Active,
            CreatedAt = DateTime.UnixEpoch, UpdatedAt = DateTime.UnixEpoch });
        return contractId;
    }

    private Guid Period(Guid contractId, string billing, VolumeStatus status)
    {
        var id = Guid.NewGuid();
        db.Add(new VolumePeriod { VolumePeriodId = id, ContractId = contractId, BillingPeriod = billing, Status = status, Revision = 1 });
        return id;
    }

    private void Line(Guid id, Guid period, string confirmation) =>
        db.Add(new VolumeLine { VolumeLineId = id, VolumePeriodId = period, ServiceId = service, Quantity = 2, Unit = "chuyến", RecordCode = "SL-" + id.ToString()[..4], PublicCode = "SL-" + id.ToString("N")[..12],
            PerformedAt = new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc), ConfirmationStatus = confirmation, AreaNameSnapshot = "Kho A" });

    private Actor Accountant => new(accountant, "Accountant", Guid.NewGuid(), "Kế toán");
    private static Actor As(string role) => new(Guid.NewGuid(), role, Guid.NewGuid(), role);

    [Fact]
    public async Task Lists_suspended_customers_only()
    {
        var rows = await new BillingDossierRepository(db).SuspendedAsync(default);
        Assert.Equal(new[] { "KH-1" }, rows.Select(r => r.Code));
        Assert.Equal(1, (await new BillingDossierRepository(db).CustomerAsync("KH-1", default))!.SuspensionNo);
        Assert.Equal("Suspended", (await new BillingDossierRepository(db).CustomerAsync("KH-1", default))!.Status);
    }

    [Fact]
    public async Task Reads_confirmed_lines_of_the_customer_with_billing_and_evidence()
    {
        var lines = await new BillingDossierRepository(db).LinesAsync(customer, 1, default);
        Assert.Equal(new[] { billed, locked }.Order(), lines.Select(l => l.Id).Order());
        var line = lines.Single(l => l.Id == locked);
        Assert.Equal(("HD-1", "2026-11", VolumeStatus.Locked, "Vận chuyển", 2m, "Kho A"),
            (line.ContractCode, line.BillingPeriod, line.PeriodStatus, line.ServiceName, line.Quantity, line.AreaName));
        Assert.Equal("phieu.pdf", line.Files.Single().Name);
        Assert.Empty(line.StatementStatuses);
        Assert.Equal(new[] { PaymentStatus.Approved }, lines.Single(l => l.Id == billed).StatementStatuses);
        Assert.Equal((PaymentStatus.Approved, "HD-1"), (await new BillingDossierRepository(db).StatementsAsync(As("AccountingManager"), customer, default)) is [var s] ? (s.Status, s.ContractCode) : default);
        Assert.Empty(await new BillingDossierRepository(db).StatementsAsync(As("SystemAdmin"), customer, default));
    }

    [Fact]
    public async Task Marking_replaces_the_previous_mark_and_audits_each_change()
    {
        var repository = new BillingDossierRepository(db);
        await repository.MarkAsync(Accountant, customer, 1, locked, "needs-clarification", "Ngoài phương án", default);
        await repository.MarkAsync(Accountant, customer, 1, locked, "matches-plan", null, default);
        db.ChangeTracker.Clear();
        var mark = await db.Set<BillingLineMark>().SingleAsync();
        Assert.Equal(("matches-plan", (string?)null, accountant), (mark.Mark, mark.Note, mark.MarkedBy));
        Assert.Equal(1, mark.SuspensionNo);
        var line = (await repository.LinesAsync(customer, 1, default)).Single(l => l.Id == locked);
        Assert.Equal("matches-plan", line.Mark);
        Assert.Null((await repository.LinesAsync(customer, 2, default)).Single(l => l.Id == locked).Mark);
        var audits = await db.AuditLogs.Where(a => a.EntityId == customer).OrderBy(a => a.ActedAt).ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.Equal(("Customer", BillingDossierRepository.Marked), (a.EntityType, a.Action)));
        Assert.Contains("needs-clarification", audits.Single(a => a.ValueBefore != null).ValueBefore);
    }

    [Fact]
    public async Task Numbers_the_current_suspension_from_the_suspension_audits()
    {
        foreach (var at in new[] { new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc) })
            db.Add(new AuditLog { LogId = Guid.NewGuid(), EntityType = "Customer", EntityId = customer, Action = "CUSTOMER_SUSPENDED", ActorId = accountant, ActedAt = at });
        db.Add(new AuditLog { LogId = Guid.NewGuid(), EntityType = "Customer", EntityId = other, Action = "CUSTOMER_SUSPENDED", ActorId = accountant, ActedAt = DateTime.UnixEpoch });
        await db.SaveChangesAsync();
        Assert.Equal(2, (await new BillingDossierRepository(db).CustomerAsync("KH-1", default))!.SuspensionNo);
    }
}
