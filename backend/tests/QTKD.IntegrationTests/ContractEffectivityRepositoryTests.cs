using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Repositories;
using QTKD.Infrastructure.Repositories.Contracts;
using Area = QTKD.Domain.Entities.Area;
using Service = QTKD.Domain.Entities.Service;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using Xunit;

namespace QTKD.IntegrationTests;

// Real EF Core LINQ against SQLite. PostgreSQL triggers, locks, enum DDL and concurrent
// reservations require the separate PostgreSQL/PGlite verification; this suite does not claim them.
public sealed class ContractEffectivityRepositoryTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Clock clock = new("2026-11-15T05:00:00Z");
    private readonly Guid owner = Guid.NewGuid(), department = Guid.NewGuid(), customer = Guid.NewGuid();
    private readonly Guid storage = Guid.NewGuid(), transport = Guid.NewGuid(), area = Guid.NewGuid();
    private readonly Guid parent = Guid.NewGuid();
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private static DateOnly Day(string value) => DateOnly.ParseExact(value, "yyyy-MM-dd");

    public ContractEffectivityRepositoryTests()
    {
        connection.Open();
        db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new UserAccount
        {
            UserId = owner, Username = "sales", CompanyEmail = "sales@example.invalid", FullName = "Sales owner",
            DepartmentId = department, Role = UserRole.SalesStaff, Status = UserStatus.Active, PasswordHash = "test-only"
        });
        db.Add(new Customer
        {
            CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Customer", TaxCode = "0123456789",
            Address = "Address", LegalRepresentative = "Representative", Email = "customer@example.invalid", AccountManagerId = owner
        });
        db.Services.AddRange(
            new Service { ServiceId = storage, ServiceCode = "STORAGE", ServiceName = "Storage", Unit = "day", RequiresArea = true },
            new Service { ServiceId = transport, ServiceCode = "TRANSPORT", ServiceName = "Transport", Unit = "trip", RequiresArea = true });
        db.Areas.Add(new Area
        {
            AreaId = area, AreaCode = "PORT-A", AreaName = "Port A", AreaType = "port", Level = 1,
            HierarchyPath = "/PORT-A", AreaM2 = 100, Capacity = 100
        });
        db.Contracts.Add(Document(parent, "HD-1", ContractStatus.Signed));
        db.Add(new ContractItem { ItemId = Guid.NewGuid(), ContractId = parent, ServiceId = storage, AreaId = area, AreaNameSnapshot = "Port A" });
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    private Actor Actor => new(owner, "SalesStaff", department, "Sales owner");
    private AppendixEffectivity Effectivity => new(db, clock);
    private EffectiveContractRepository Repository => new(db, new ContractRepository(db), Effectivity);
    private ContractLifecycle Lifecycle => new(db, Effectivity, new ContractRenewalRepository(db, Effectivity, clock), clock);

    private Contract Document(Guid id, string code, ContractStatus status, Guid? parentId = null) => new()
    {
        ContractId = id, ContractCode = code, DocumentType = parentId is null ? ContractDocumentType.Contract : ContractDocumentType.Appendix,
        ParentContractId = parentId, CustomerId = customer, Title = code, ContractType = "Logistics", SourceMode = "blank",
        CustomerSnapshot = "{}", OwnerId = owner, OwningDepartmentId = department, Version = 7,
        StartDate = Day("2026-10-01"), EndDate = Day("2026-12-31"), PaymentTerms = "30 days", Content = "Original terms",
        Status = status, CreatedAt = clock.GetUtcNow().UtcDateTime, UpdatedAt = clock.GetUtcNow().UtcDateTime
    };

    private async Task<Guid> Appendix(string code, ContractStatus status = ContractStatus.Signed,
        string from = "2026-11-01", string? until = null, string? previous = null, string? next = null,
        params AppendixServiceChange[] changes)
    {
        var id = Guid.NewGuid();
        db.Contracts.Add(Document(id, code, status, parent));
        db.Add(new AppendixDetails
        {
            ContractId = id, CreatedBy = owner, EffectiveFrom = Day(from), ApplicableUntil = until is null ? null : Day(until),
            OriginalEndDate = previous is null ? null : Day(previous), NewContractEndDate = next is null ? null : Day(next),
            AdjustmentTypes = next is null ? "[\"services\"]" : "[\"extension\"]",
            ServiceChanges = JsonSerializer.Serialize(changes, WebJson), Reason = "Test amendment"
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return id;
    }

    [Fact]
    public async Task End_notices_reach_every_active_accountant_and_the_chief_accountant()
    {
        UserAccount User(string name, UserRole role, UserStatus status = UserStatus.Active) => new()
        {
            UserId = Guid.NewGuid(), Username = name, CompanyEmail = $"{name}@example.invalid", FullName = name,
            DepartmentId = department, Role = role, Status = status, PasswordHash = "test-only"
        };
        db.AddRange(User("accountant", UserRole.Accountant), User("chief", UserRole.AccountingManager),
            User("disabled-chief", UserRole.AccountingManager, UserStatus.Disabled));
        await db.SaveChangesAsync();

        var recipients = await new ContractRenewalRepository(db, Effectivity, clock).EndNoticeRecipientsAsync(parent, default);

        Assert.Equal(["accountant", "chief"], recipients.Where(r => r.Group == "Phòng Kế toán").Select(r => r.Name).Order());
    }

    private static AppendixServiceChange Change(string service, string operation) =>
        new() { ServiceCode = service, AreaCode = "PORT-A", Operation = operation };

    [Fact]
    public async Task Signed_future_cancellation_waits_for_effective_date_and_preserves_signer()
    {
        var original = await db.Contracts.SingleAsync(c => c.ContractId == parent);
        original.StartDate = Day("2026-12-01");
        var agreement = Document(Guid.NewGuid(), "HS-CANCEL", ContractStatus.Signed, parent);
        agreement.DocumentType = ContractDocumentType.CancellationAgreement;
        agreement.StartDate = agreement.EndDate = Day("2026-11-20");
        db.Add(agreement);
        db.Add(new ContractExitCase { Id = Guid.NewGuid(), ContractId = parent, DocumentId = agreement.ContractId,
            Code = agreement.ContractCode, Kind = "cancellation", Status = "ready", EffectiveOn = agreement.StartDate, OwnerId = owner });
        db.Add(new SigningSession {
            SigningSessionId = Guid.NewGuid(), ContractId = agreement.ContractId, RecordType = DocumentRecordType.Contract,
            ProviderSessionId = "test-cancellation", Status = SigningStatus.Succeeded, CompanySignerId = owner,
            CompanySignedAt = clock.GetUtcNow().UtcDateTime, CustomerSignedAt = clock.GetUtcNow().UtcDateTime,
            SignedFileId = Guid.NewGuid(), SentBy = owner, SentAt = clock.GetUtcNow().UtcDateTime,
            ResultAt = clock.GetUtcNow().UtcDateTime, CustomerSignerName = "Customer", CustomerSignerEmail = "test@example.invalid"
        });
        await db.SaveChangesAsync();
        // The same helper is called after the company signature and by the worker.
        await Lifecycle.CancelByAgreement(agreement, owner, clock.GetUtcNow().UtcDateTime, default);
        await db.SaveChangesAsync();
        Assert.Equal(ContractStatus.Signed, original.Status);
        await Lifecycle.Run(default);
        Assert.Equal(ContractStatus.Signed, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        clock.Set("2026-11-20T05:00:00Z");
        await Lifecycle.Run(default);
        var cancelled = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent);
        Assert.Equal(ContractStatus.Cancelled, cancelled.Status);
        Assert.Equal(owner, cancelled.CancelledBy);
        Assert.Contains(agreement.ContractCode, cancelled.CancellationReason!);
        await Lifecycle.Run(default);
        Assert.Single(await db.Set<AuditLog>().Where(log => log.EntityId == parent && log.Action == "CONTRACT_CANCELLED").ToListAsync());
        var notice = Assert.Single(await db.Notifications.Where(n => n.RecipientId == owner && n.RecordId == parent).ToListAsync());
        Assert.Contains("HS-CANCEL", notice.Content);
    }

    [Fact]
    public async Task Ending_a_contract_early_cancels_pending_appendices_signing_rounds_and_price_lists()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var pending = Document(Guid.NewGuid(), "PL-PENDING", ContractStatus.UnderReview, parent);
        var signing = Document(Guid.NewGuid(), "PL-SIGNING", ContractStatus.Signing, parent);
        var signed = Document(Guid.NewGuid(), "PL-SIGNED", ContractStatus.Signed, parent);
        db.AddRange(pending, signing, signed);
        var round = new ApprovalRound { RoundId = Guid.NewGuid(), RecordType = DocumentRecordType.Contract, ContractId = pending.ContractId,
            RecordVersion = 1, RoundNo = 1, SubmittedBy = owner, SubmittedAt = now, RecordSnapshot = "{}" };
        db.Add(round);
        db.Add(new ApprovalStep { RoundId = round.RoundId, StepName = "Legal", StepOrder = 1, AssigneeId = owner,
            AssignedAt = now, StepStatus = ApprovalStepStatus.Reviewing });
        var session = new SigningSession
        {
            SigningSessionId = Guid.NewGuid(), ContractId = signing.ContractId, RecordType = DocumentRecordType.Contract,
            ProviderSessionId = "test-pending", Status = SigningStatus.Signing, CompanySignerId = owner, SentBy = owner, SentAt = now,
            CustomerSignerName = "Customer", CustomerSignerEmail = "test@example.invalid"
        };
        db.Add(session);
        PriceList Price(string code, PriceListStatus status) => new()
        {
            PriceListId = Guid.NewGuid(), PriceListCode = code, ContractId = parent, Status = status, CreatedBy = owner, OwnerId = owner,
            EffectiveFrom = Day("2026-10-01"), EffectiveTo = Day("2026-12-31"), CreatedAt = now, UpdatedAt = now
        };
        var reviewing = Price("BG-REVIEW", PriceListStatus.UnderReview);
        var effective = Price("BG-EFFECTIVE", PriceListStatus.Effective);
        db.AddRange(reviewing, effective);
        await db.SaveChangesAsync();

        await Lifecycle.CancelPending(parent, owner, "Hợp đồng đã kết thúc sớm.", now, default);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var statuses = await db.Contracts.AsNoTracking().Where(c => c.ParentContractId == parent).ToDictionaryAsync(c => c.ContractCode, c => c.Status);
        Assert.Equal(ContractStatus.Cancelled, statuses["PL-PENDING"]);
        Assert.Equal(ContractStatus.Cancelled, statuses["PL-SIGNING"]);
        Assert.Equal(ContractStatus.Signed, statuses["PL-SIGNED"]);
        Assert.Equal(SigningStatus.Cancelled, (await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == session.SigningSessionId)).Status);
        Assert.Equal(ApprovalResult.Withdrawn, (await db.Set<ApprovalRound>().SingleAsync(r => r.RoundId == round.RoundId)).Result);
        Assert.Equal(ApprovalStepStatus.Skipped, (await db.Set<ApprovalStep>().SingleAsync(s => s.RoundId == round.RoundId)).StepStatus);
        Assert.Equal(PriceListStatus.UnderReview, (await db.Set<PriceList>().SingleAsync(p => p.PriceListId == reviewing.PriceListId)).Status);
        Assert.Equal(PriceListStatus.Effective, (await db.Set<PriceList>().SingleAsync(p => p.PriceListId == effective.PriceListId)).Status);
    }

    [Fact]
    public async Task Appendix_list_matches_detail_and_batched_end_dates_match_single_resolution()
    {
        await Appendix("PL-signed", from: "2026-11-01", next: "2027-03-31");
        await Appendix("PL-draft", ContractStatus.Draft, from: "2026-12-01", changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-temporary", from: "2026-11-05", until: "2026-11-30");
        var contracts = new ContractRepository(db);
        var appendices = new AppendixRepository(db, contracts, contracts, Effectivity);

        var listed = await appendices.ListAsync(Actor, new AppendixQuery { Size = 20 }, default);
        Assert.Equal(3, listed.Count);
        foreach (var row in listed)
        {
            var full = (await appendices.GetAsync(Actor, row.Document.Code, false, default))!;
            Assert.Equal(full.Document with { Items = row.Document.Items, Attachments = row.Document.Attachments, Rounds = row.Document.Rounds,
                CancellationRequests = row.Document.CancellationRequests, History = row.Document.History, Cancellation = null, LastDecision = null }, row.Document);
            Assert.Equal(full.Details.ContractId, row.Details.ContractId);
            Assert.Equal(full.Parent, row.Parent);
            Assert.Equal(full.CreatorName, row.CreatorName);
        }

        var items = listed.Select(row => (row.Parent.Id, row.Document.Status, row.Details.EffectiveFrom, row.Details.ApplicableUntil)).ToList();
        var batched = await Effectivity.ResolveAppendixEndsAsync(items, default);
        for (var i = 0; i < items.Count; i++)
            Assert.Equal(await Effectivity.ResolveAppendixEndAsync(items[i].Id, items[i].Status, items[i].EffectiveFrom, items[i].ApplicableUntil, default), batched[i]);
    }

    private static AppendixDraft TermsDraft(string from, string? until = null) => new()
    {
        Title = "Terms", EffectiveFrom = from, ApplicableUntil = until, Reason = "Add terms",
        AdjustmentTypes = ["terms"], TermsAfter = "Additional terms"
    };

    [Fact]
    public async Task Effective_projection_restores_original_service_after_temporary_removal_and_keeps_other_active_additions()
    {
        await Appendix("PL-remove", until: "2026-11-30", changes: [Change("STORAGE", "remove")]);
        await Appendix("PL-add", changes: [Change("TRANSPORT", "add")]);

        var during = await Repository.GetAsync(Actor, "HD-1", Day("2026-11-15"), default);
        var after = await Repository.GetAsync(Actor, "HD-1", Day("2026-12-01"), default);

        Assert.Equal(["TRANSPORT"], during.Services.Select(s => s.ServiceCode).ToArray());
        Assert.Equal(["STORAGE", "TRANSPORT"], after.Services.Select(s => s.ServiceCode).Order().ToArray());
        Assert.Equal("Transport", during.Services.Single().ServiceName);
        Assert.Equal("Port A", during.Services.Single().AreaName);
        Assert.Equal("Original terms", after.OriginalContent);
        Assert.Equal(1, await db.Set<ContractItem>().CountAsync(i => i.ContractId == parent));
        Assert.Equal("Original terms", (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Content);
    }

    [Fact]
    public async Task Only_signed_extensions_change_effective_end_and_nullable_application_end_follows_it()
    {
        await Appendix("PL-terms", changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-extension", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");

        Assert.Equal(Day("2026-12-31"), await Effectivity.EffectiveEndAsync(parent, Day("2026-11-15"), default));
        var extension = await db.Contracts.SingleAsync(c => c.ContractCode == "PL-extension");
        extension.Status = ContractStatus.Signed;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var projected = await Repository.GetAsync(Actor, "HD-1", Day("2027-02-01"), default);

        Assert.Equal(Day("2026-12-31"), projected.OriginalEnd);
        Assert.Equal(Day("2027-03-31"), projected.EffectiveEnd);
        Assert.True(projected.IsEffective);
        Assert.Contains(projected.Services, s => s.ServiceCode == "TRANSPORT");
        Assert.Equal(Day("2026-12-31"), (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).EndDate);
    }

    [Fact]
    public async Task Effective_projection_preserves_contract_scope()
    {
        var outsider = new Actor(Guid.NewGuid(), "SalesStaff", department, "Other sales owner");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Repository.GetAsync(outsider, "HD-1", Day("2026-11-15"), default));

        Assert.Equal(("NOT_FOUND", 404), (error.Code, error.Status));
    }

    [Fact]
    public async Task Parent_end_is_inclusive_but_next_business_day_blocks_writes_without_waiting_for_worker()
    {
        clock.Set("2026-12-31T16:59:59Z");
        await Effectivity.RequireLiveParentAsync(parent, default);

        clock.Set("2026-12-31T17:00:00Z");
        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.RequireLiveParentAsync(parent, default));

        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", error.Code);
    }

    [Theory]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    public async Task Ended_parent_status_blocks_writes_even_when_calendar_end_is_future(ContractStatus status)
    {
        var document = await db.Contracts.SingleAsync(c => c.ContractId == parent);
        document.Status = status;
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.RequireLiveParentAsync(parent, default));

        Assert.Equal("CONTRACT_LIFECYCLE_ENDED", error.Code);
    }

    [Fact]
    public async Task Lifecycle_activates_signed_parent_and_child_once_with_audit_and_immutable_content()
    {
        var child = await Appendix("PL-active", changes: [Change("TRANSPORT", "add")]);

        await Lifecycle.Run(default);
        await Lifecycle.Run(default);

        var documents = await db.Contracts.AsNoTracking().Where(c => c.ContractId == parent || c.ContractId == child).ToListAsync();
        Assert.All(documents, c => Assert.Equal(ContractStatus.Active, c.Status));
        Assert.All(documents, c => Assert.Equal(7, c.Version));
        Assert.All(documents, c => Assert.Equal("Original terms", c.Content));
        Assert.All(documents, c => Assert.Equal(Day("2026-12-31"), c.EndDate));
        var audits = await db.Set<AuditLog>().AsNoTracking().ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a => Assert.Equal(("CONTRACT_ACTIVATED", "Signed", "Active"), (a.Action, a.StatusBefore, a.StatusAfter)));
        Assert.All(audits, a => Assert.Null(a.ActorId));
    }

    [Fact]
    public async Task Lifecycle_expires_parent_and_child_at_end_even_when_unsigned_extension_is_reserved()
    {
        var child = await Appendix("PL-active", changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-extension-draft", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");
        await Lifecycle.Run(default);
        clock.Set("2027-01-01T05:00:00Z");

        await Lifecycle.Run(default);

        Assert.Equal(ContractStatus.Expired, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        Assert.Equal(ContractStatus.Expired, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == child)).Status);
        Assert.Equal(ContractStatus.Draft, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractCode == "PL-extension-draft")).Status);
        Assert.Equal(2, await db.Set<AuditLog>().CountAsync(a => a.Action == "CONTRACT_EXPIRED"));
        Assert.False((await Repository.GetAsync(Actor, "HD-1", Day("2027-01-01"), default)).IsEffective);
    }

    [Fact]
    public async Task Lifecycle_does_not_activate_approved_unsigned_parent()
    {
        var document = await db.Contracts.SingleAsync(c => c.ContractId == parent);
        document.Status = ContractStatus.Approved;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await Lifecycle.Run(default);

        Assert.Equal(ContractStatus.Approved, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent)).Status);
        Assert.Empty(await db.Set<AuditLog>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Draft_extension_reservation_blocks_overlap_and_dependent_cancellation()
    {
        var first = await Appendix("PL-first", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");
        var overlap = new AppendixDraft
        {
            Title = "Overlap", EffectiveFrom = "2026-11-15", AdjustmentTypes = ["extension"],
            ExtensionBaseEndDate = "2026-12-31", NewContractEndDate = "2027-06-30", Reason = "Extend"
        };

        Assert.Equal("EXTENSION_OVERLAP", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateDraftAsync(parent, null, overlap, default))).Code);

        await Appendix("PL-next", ContractStatus.Draft, previous: "2027-03-31", next: "2027-06-30");

        Assert.Equal("APPENDIX_HAS_DEPENDENTS", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateRemovalAsync(first, default))).Code);
    }

    [Theory]
    [InlineData("2027-01-15", null)]
    [InlineData("2026-11-20", "2027-02-15")]
    public async Task Draft_can_reserve_future_dates_but_signing_requires_a_signed_extension(string from, string? until)
    {
        var extensionId = await Appendix("PL-extension", ContractStatus.Draft, from: "2026-12-01",
            previous: "2026-12-31", next: "2027-03-31");

        var planned = await Effectivity.ValidateDraftAsync(parent, null, TermsDraft(from, until), default);
        Assert.Equal(Day(until ?? "2027-03-31"), planned);
        Assert.Equal(Day("2026-12-31"), await Effectivity.EffectiveEndAsync(parent, Day("2027-01-15"), default));

        var appendixId = await Appendix("PL-terms", ContractStatus.Approved, from: from, until: until);
        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.ValidateSigningAsync(appendixId, default));
        Assert.Equal("APPENDIX_DATES_OUTSIDE_CONTRACT", error.Code);

        var extension = await db.Contracts.SingleAsync(c => c.ContractId == extensionId);
        extension.Status = ContractStatus.Signed;
        await db.SaveChangesAsync();
        await Effectivity.ValidateSigningAsync(appendixId, default);
    }

    [Fact]
    public async Task Candidate_extension_can_cover_its_own_window_when_signed_predecessor_exists()
    {
        await Appendix("PL-first", previous: "2026-12-31", next: "2027-03-31");
        var extension = await Appendix("PL-next", ContractStatus.Signing, from: "2027-01-15", until: "2027-06-30",
            previous: "2027-03-31", next: "2027-06-30");

        await Effectivity.ValidateSigningAsync(extension, default);
        Assert.Equal(Day("2027-03-31"), await Effectivity.EffectiveEndAsync(parent, Day("2027-01-15"), default));
    }

    [Fact]
    public async Task Draft_extension_cannot_be_removed_or_shortened_below_dependent_terms_dates()
    {
        var extension = await Appendix("PL-extension", ContractStatus.Draft, previous: "2026-12-31", next: "2027-03-31");
        await Appendix("PL-terms", ContractStatus.Draft, from: "2027-02-01", until: "2027-02-15");
        var shorter = new AppendixDraft
        {
            Title = "Shorten extension", EffectiveFrom = "2026-11-01", Reason = "Change dates",
            AdjustmentTypes = ["extension"], ExtensionBaseEndDate = "2026-12-31", NewContractEndDate = "2027-01-31"
        };

        Assert.Equal("APPENDIX_HAS_DEPENDENTS", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateRemovalAsync(extension, default))).Code);
        Assert.Equal("APPENDIX_HAS_DEPENDENTS", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateDraftAsync(parent, extension, shorter, default))).Code);
    }

    [Fact]
    public async Task Direct_draft_write_can_remove_pair_from_signed_appendix_but_never_from_draft_only()
    {
        var source = await Appendix("PL-add", ContractStatus.Draft, changes: [Change("TRANSPORT", "add")]);
        var removal = new AppendixDraft
        {
            Title = "Remove service", Reason = "Stop service", EffectiveFrom = "2026-11-15",
            AdjustmentTypes = ["services"], ServiceChanges = [Change("TRANSPORT", "remove")]
        };

        Assert.Equal("SERVICE_CHANGE_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() =>
            Effectivity.ValidateDraftAsync(parent, null, removal, default))).Code);

        var addition = await db.Contracts.SingleAsync(c => c.ContractId == source);
        addition.Status = ContractStatus.Signed;
        await db.SaveChangesAsync();
        Assert.Equal(Day("2026-12-31"), await Effectivity.ValidateDraftAsync(parent, null, removal, default));
    }

    [Fact]
    public async Task Draft_service_reservations_block_cancelling_source_of_later_removal()
    {
        var source = await Appendix("PL-add", ContractStatus.Draft, changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-remove", ContractStatus.Draft, from: "2026-11-15", changes: [Change("TRANSPORT", "remove")]);

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.ValidateRemovalAsync(source, default));

        Assert.Equal("SERVICE_CHANGE_CONFLICT", error.Code);
    }

    [Fact]
    public async Task Editing_away_service_addition_cannot_leave_later_reserved_removal_without_source()
    {
        var source = await Appendix("PL-add", ContractStatus.Draft, changes: [Change("TRANSPORT", "add")]);
        await Appendix("PL-remove", ContractStatus.Draft, from: "2026-11-15", changes: [Change("TRANSPORT", "remove")]);
        var replacement = new AppendixDraft
        {
            Title = "Terms only", EffectiveFrom = "2026-11-01", AdjustmentTypes = ["terms"], Reason = "Edit",
            TermsBefore = "Original", TermsAfter = "Updated"
        };

        var error = await Assert.ThrowsAsync<BusinessException>(() => Effectivity.ValidateDraftAsync(parent, source, replacement, default));

        Assert.Equal("SERVICE_CHANGE_CONFLICT", error.Code);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class Clock(string utc) : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.Parse(utc);
        public void Set(string value) => now = DateTimeOffset.Parse(value);
        public override DateTimeOffset GetUtcNow() => now;
    }
}
