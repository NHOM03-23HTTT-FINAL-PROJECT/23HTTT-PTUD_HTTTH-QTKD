using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Signatures;
using QTKD.Domain.Contracts;
using QTKD.Domain.Notifications;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Repositories;
using RolePermission = QTKD.Domain.Identity.RolePermission;
using UserAccount = QTKD.Domain.Identity.UserAccount;
using UserRole = QTKD.Domain.Identity.UserRole;
using UserStatus = QTKD.Domain.Identity.UserStatus;
using Xunit;

namespace QTKD.IntegrationTests;

// Exercise real EF filtering and transactional writes. PostgreSQL row locks and enum DDL are not proved by SQLite.
public sealed class SigningRepositorySqliteTests : IDisposable
{
    [Theory]
    [InlineData(ContractDocumentType.CancellationAgreement)]
    [InlineData(ContractDocumentType.TerminationRecord)]
    public async Task Exit_document_cannot_be_signed_after_its_agreed_effective_date(ContractDocumentType kind)
    {
        var parent = Document("HD-EXIT-PARENT", kind == ContractDocumentType.CancellationAgreement ? ContractStatus.Signed : ContractStatus.Active);
        var document = Document("HS-EXIT-LATE", ContractStatus.Approved);
        document.DocumentType = kind;
        document.ParentContractId = parent.ContractId;
        document.StartDate = DateOnly.FromDateTime(now).AddDays(-1);
        db.AddRange(parent, document);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var error = await Assert.ThrowsAsync<BusinessException>(() => Repository.LockedAsync<object>(null, document.ContractCode,
            _ => Task.FromResult<object>(new object()), default, requireLive: true));
        Assert.Equal("CONTRACT_EXIT_EFFECTIVE_DATE_PASSED", error.Code);
    }

    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly ReadCommands commands = new();
    private readonly QtkdDbContext db;
    private readonly DateTime now = new(2026, 11, 27, 5, 0, 0, DateTimeKind.Utc);
    private readonly Guid signer = Guid.NewGuid(), other = Guid.NewGuid(), owner = Guid.NewGuid(), customer = Guid.NewGuid(), department = Guid.NewGuid();
    private readonly TimeProvider clock;
    private SigningRepository Repository => new(db, new AppendixEffectivity(db, clock), new ContractLifecycle(db, new AppendixEffectivity(db, clock), new QTKD.Infrastructure.Repositories.Contracts.ContractRenewalRepository(db, new AppendixEffectivity(db, clock), clock), clock), clock);
    private Actor Signer => new(signer, "BoardMember", department, "Selected signer");

    public SigningRepositorySqliteTests()
    {
        clock = new FixedClock(now);
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).AddInterceptors(commands).Options);
        db.Database.EnsureCreated();
        foreach (var (id, name, role) in new[] { (signer, "Selected signer", UserRole.BoardMember), (other, "Other signer", UserRole.BoardChair), (owner, "Request owner", UserRole.SalesStaff) })
            db.Add(new UserAccount { UserId = id, Username = id.ToString(), FullName = name, CompanyEmail = $"{id:N}@example.test", PasswordHash = "test-only", DepartmentId = department, Role = role, Status = UserStatus.Active, MustChangePassword = false, CanSign = id != owner });
        db.Add(new Customer { CustomerId = customer, CustomerCode = "KH-1", CustomerName = "Logistics customer", TaxCode = "0123456789", Address = "Address", LegalRepresentative = "Customer", AccountManagerId = owner });
        db.SaveChanges();
        db.Database.ExecuteSqlRaw("UPDATE user_account SET must_change_password = 0");
    }

    private Contract Document(string code, ContractStatus status = ContractStatus.Signing) => new()
    {
        ContractId = Guid.NewGuid(), ContractCode = code, Title = "Title " + code, DocumentType = ContractDocumentType.Contract,
        CustomerId = customer, OwnerId = owner, OwningDepartmentId = department, Status = status, Version = 4,
        StartDate = new(2026, 1, 1), EndDate = new(2027, 12, 31), CustomerSnapshot = "{}", CreatedAt = now, UpdatedAt = now
    };

    private async Task<(Contract Document, SigningSession Session, SigningEvidence Evidence)> Add(string code, Guid? assignee = null,
        SigningStatus status = SigningStatus.Signing, bool customerSigned = false, bool expired = false, bool ended = false, int version = 4,
        bool companySigned = false)
    {
        var document = Document(code);
        if (ended) document.EndDate = new(2026, 1, 2);
        var session = new SigningSession { SigningSessionId = Guid.NewGuid(), ContractId = document.ContractId, RecordType = DocumentRecordType.Contract,
            ProviderSessionId = Guid.NewGuid().ToString(), CompanySignerId = assignee ?? signer, SentBy = owner, SentAt = now, Status = status,
            CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test", CustomerSignedAt = customerSigned ? now : null,
            CompanySignedAt = companySigned ? now : null };
        var evidence = new SigningEvidence { SigningSessionId = session.SigningSessionId, DocumentVersion = version, Snapshot = "{}",
            ExpiresAt = expired ? now.AddMinutes(-1) : now.AddDays(1), CreatedAt = now, CompanySignerName = "Signer", CompanySignerEmail = "s@example.test",
            CustomerTokenHash = Guid.NewGuid().ToString("N"), CompanyTokenHash = Guid.NewGuid().ToString("N") };
        db.AddRange(document, session, evidence);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return (document, session, evidence);
    }

    [Theory]
    [InlineData(UserRole.BoardMember)]
    [InlineData(UserRole.BoardChair)]
    public async Task Board_signers_see_only_their_assigned_unsigned_payments_with_contracts(UserRole role)
    {
        var assigned = role == UserRole.BoardMember ? signer : other;
        var another = role == UserRole.BoardMember ? other : signer;
        await Add("HD-READY", assignee: assigned, customerSigned: true);
        var visible = Payment("BTT-READY", assigned, now.AddMinutes(-10));
        Payment("BTT-OTHER", another, now.AddMinutes(-5));
        Payment("BTT-EXPIRED", assigned, now.AddDays(-2));
        Payment("BTT-SIGNED", assigned, now.AddMinutes(-2), companySigned: true);
        var grant = new RolePermission { Role = role, PermissionCode = "payments.view" };
        db.Add(grant);
        await db.SaveChangesAsync();

        var director = new Actor(assigned, role.ToString(), department, "Company signer");
        var inbox = await Repository.InboxAsync(director, new() { Ready = true }, now, default);
        Assert.Equal(2, inbox.Total);
        var payment = Assert.Single(inbox.Items, item => item.DocumentType == "payment");
        Assert.Equal(visible, payment.PaymentId);
        Assert.True(payment.CanSign);
        Assert.Null(payment.CustomerSignedAt);
        var filtered = await Repository.InboxAsync(director, new() { Keyword = "BTT-READY", Size = 1 }, now, default);
        Assert.Equal("BTT-READY", Assert.Single(filtered.Items).Code);

        db.Remove(grant);
        await db.SaveChangesAsync();
        var contractsOnly = await Repository.InboxAsync(director, new() { Ready = true }, now, default);
        Assert.Equal("HD-READY", Assert.Single(contractsOnly.Items).Code);

        Guid Payment(string code, Guid assignee, DateTime sentAt, bool companySigned = false)
        {
            var statement = new PaymentStatement
            {
                StatementId = Guid.NewGuid(), Code = code, BillingPeriod = "2026-11", CustomerNameSnapshot = "Customer",
                ContractId = Guid.NewGuid(), PriceListId = Guid.NewGuid(), VolumePeriodId = Guid.NewGuid(),
                Status = PaymentStatus.Signing, CreatedBy = owner, CreatedAt = sentAt
            };
            var session = new SigningSession
            {
                SigningSessionId = Guid.NewGuid(), StatementId = statement.StatementId, RecordType = DocumentRecordType.PaymentStatement,
                ProviderSessionId = Guid.NewGuid().ToString(), CompanySignerId = assignee, SentBy = owner, SentAt = sentAt,
                Status = SigningStatus.Signing, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test",
                CompanySignedAt = companySigned ? now : null
            };
            db.AddRange(statement, session, new SigningEvidence
            {
                SigningSessionId = session.SigningSessionId, DocumentVersion = statement.Version,
                Snapshot = "{}", CreatedAt = sentAt, ExpiresAt = sentAt.AddDays(1), CompanySignerName = "Signer",
                CompanySignerEmail = "s@example.test", CustomerTokenHash = Guid.NewGuid().ToString("N"),
                CompanyTokenHash = Guid.NewGuid().ToString("N")
            });
            return statement.StatementId;
        }
    }

    [Fact]
    public async Task Inbox_filters_assignee_closed_expired_ended_and_version_changed_before_paging()
    {
        var pending = await Add("HD-WAIT");
        await Add("HD-READY", customerSigned: true);
        await Add("HD-OTHER", assignee: other);
        await Add("HD-CANCEL", status: SigningStatus.Cancelled);
        await Add("HD-DONE", status: SigningStatus.Succeeded);
        await Add("HD-FAILED", status: SigningStatus.Failed);
        await Add("HD-EXPIRED", expired: true);
        await Add("HD-ENDED", ended: true);
        await Add("HD-CHANGED", version: 3);
        var page = await Repository.InboxAsync(Signer, new() { Size = 1 }, now, default);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        var all = await Repository.InboxAsync(Signer, new(), now, default);
        // The company signs first, so every listed session is ready for its Board signer.
        Assert.All(all.Items, i => Assert.True(i.CanSign));
        Assert.All(all.Items, i => Assert.Equal("signing", i.Status));
        var filtered = await Repository.InboxAsync(Signer, new() { Keyword = "READY" }, now, default);
        Assert.Equal("HD-READY", Assert.Single(filtered.Items).Code);
        Assert.Null(await Repository.AssignedCodeAsync(other, pending.Session.SigningSessionId, default));
        var user = await db.Set<UserAccount>().SingleAsync(u => u.UserId == signer);
        user.CanSign = false;
        await db.SaveChangesAsync();
        Assert.Equal("FORBIDDEN", (await Assert.ThrowsAsync<BusinessException>(() => Repository.InboxAsync(Signer, new(), now, default))).Code);
    }

    [Fact]
    public async Task Inbox_reads_signed_extension_timelines_in_one_batch_and_ignores_invalid_appendices()
    {
        var (extended, _, _) = await Add("HD-EXTENDED", ended: true);
        var (draftExtension, _, _) = await Add("HD-UNSIGNED-EXTENSION", ended: true);
        var (cancelling, _, _) = await Add("HD-CANCELLING");
        var (activeAppendix, _, _) = await Add("PL-LIVE");
        var (expiredAppendix, _, _) = await Add("PL-EXPIRED");
        var (incompleteAppendix, _, _) = await Add("PL-INCOMPLETE");
        var (blockedAppendix, _, _) = await Add("PL-CANCELLING-PARENT");

        void SetParent(Contract child, Contract parent)
        {
            child.DocumentType = ContractDocumentType.Appendix;
            child.ParentContractId = parent.ContractId;
        }

        void AddExtension(Contract parent, ContractStatus status)
        {
            var extension = Document($"PL-EXT-{parent.ContractCode}", status);
            SetParent(extension, parent);
            db.AddRange(extension, new AppendixDetails
            {
                ContractId = extension.ContractId, CreatedBy = owner, EffectiveFrom = parent.EndDate,
                OriginalEndDate = parent.EndDate, NewContractEndDate = new(2027, 1, 1)
            });
        }

        AddExtension(extended, ContractStatus.Signed);
        AddExtension(draftExtension, ContractStatus.Draft);
        foreach (var appendix in new[] { activeAppendix, expiredAppendix, incompleteAppendix, blockedAppendix })
        {
            SetParent(appendix, appendix == blockedAppendix ? cancelling : extended);
            db.Update(appendix);
        }
        foreach (var appendix in new[] { activeAppendix, expiredAppendix, blockedAppendix })
            db.Add(new AppendixDetails
            {
                ContractId = appendix.ContractId, CreatedBy = owner, EffectiveFrom = new(2026, 1, 1),
                ApplicableUntil = appendix == expiredAppendix ? new DateOnly(2026, 11, 26) : null
            });
        db.Add(new ContractCancellationRequest
        {
            RequestId = Guid.NewGuid(), ContractId = cancelling.ContractId, Status = "pending-board",
            OriginalStatus = ContractStatus.Approved, RequestedBy = owner, SalesAssigneeId = signer
        });
        await db.SaveChangesAsync();
        commands.Reads.Clear();

        var page = await Repository.InboxAsync(Signer, new(), now, default);

        Assert.Equal(2, page.Total);
        Assert.Equal(new[] { "HD-EXTENDED", "PL-LIVE" }, page.Items.Select(row => row.Code).Order());
        Assert.InRange(commands.Reads.Count, 1, 6);
        Assert.DoesNotContain(commands.Reads, sql => sql.Contains("customer_canvas", StringComparison.OrdinalIgnoreCase) ||
            sql.Contains("company_canvas", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Session_creation_sets_signing_and_replaces_unsupported_legacy_session_if_present(bool withLegacySession)
    {
        var document = Document("HD-CREATE", ContractStatus.Approved);
        var legacyId = Guid.NewGuid();
        db.Add(document);
        if (withLegacySession)
            db.Add(new SigningSession
            {
                SigningSessionId = legacyId, ContractId = document.ContractId, RecordType = DocumentRecordType.Contract,
                Status = SigningStatus.Signing, CompanySignerId = signer, SentBy = owner, SentAt = now.AddDays(-1)
            });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var id = Guid.NewGuid();
        var descriptor = new SigningDocument(document.ContractId, document.ContractCode, document.Title, "Approved", 4, owner, null, "{}");
        var evidence = new SigningEvidence { SigningSessionId = id, DocumentVersion = 4, Snapshot = "{}", ExpiresAt = now.AddDays(1), CreatedAt = now };
        await using var tx = await db.Database.BeginTransactionAsync();
        await Repository.CreateAsync(descriptor, new(owner, "SalesStaff", department, "Owner"), id,
            new() { BaseVersion = 4, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test", CustomerSignerTitle = "Director" },
            new(signer, "Selected signer", "s@example.test"), evidence,
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "customer", State = "Blocked", NextAttemptAt = now },
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "company", State = "Pending", NextAttemptAt = now }, false, default);
        var persisted = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ContractId);
        Assert.Equal(ContractStatus.Signing, persisted.Status);
        Assert.Equal(4, persisted.Version);
        if (withLegacySession)
        {
            var legacy = await db.Set<SigningSession>().SingleAsync(s => s.SigningSessionId == legacyId);
            Assert.Equal(SigningStatus.Cancelled, legacy.Status);
            Assert.Equal(now, legacy.ResultAt);
            Assert.Equal(id, (await db.Set<SigningSession>().SingleAsync(s => s.Status == SigningStatus.PendingSend)).SigningSessionId);
            Assert.Equal(4, (await db.Set<SigningEvidence>().SingleAsync(e => e.SigningSessionId == id)).DocumentVersion);
        }
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal((signer, SendStatus.Pending, NotificationKinds.SigningAssigned), (notification.RecipientId, notification.SendStatus, NotificationKinds.Of(notification.Content)));
        Assert.DoesNotContain(await db.Notifications.ToListAsync(), n => n.RecipientId == other || n.RecipientId == owner);
        var session = (await Repository.SessionAsync(document.ContractId, id, default))!;
        await Repository.SignAsync(descriptor with { Status = "Signing" }, session, "company", "canvas", null, now, default);
        Assert.Equal("Pending", (await db.Set<MailOutbox>().SingleAsync(m => m.Party == "customer")).State);
        Assert.Equal(1, await db.Notifications.CountAsync());
        await Repository.CancelAsync(descriptor with { Status = "Signing" }, session, new(owner, "SalesStaff", department, "Owner"), "Cancelled", now, default);
        Assert.Equal(ContractStatus.Approved, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ContractId)).Status);
        Assert.Equal(4, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ContractId)).Version);
        await tx.CommitAsync();
    }

    [Fact]
    public async Task Sign_approval_session_keeps_the_document_under_review_and_replaces_an_unsigned_attempt()
    {
        var (document, earlier, _) = await Add("HD-SIGN-APPROVAL", status: SigningStatus.PendingSend);
        var stored = await db.Contracts.SingleAsync(c => c.ContractId == document.ContractId);
        stored.Status = ContractStatus.UnderReview;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var id = Guid.NewGuid();
        var descriptor = new SigningDocument(document.ContractId, document.ContractCode, document.Title, "UnderReview", 4, owner, null, "{}");
        await using var tx = await db.Database.BeginTransactionAsync();
        await Repository.CreateAsync(descriptor, new(signer, "", Guid.Empty, ""), id,
            new() { BaseVersion = 4, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test", CustomerSignerTitle = "Director" },
            new(signer, "Selected signer", "s@example.test"),
            new SigningEvidence { SigningSessionId = id, DocumentVersion = 4, Snapshot = "{}", ExpiresAt = now.AddDays(1), CreatedAt = now },
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "customer", State = "Blocked", NextAttemptAt = now },
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "company", State = "Blocked", NextAttemptAt = now }, true, default);
        Assert.Equal(ContractStatus.UnderReview, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ContractId)).Status);
        Assert.Equal(SigningStatus.Cancelled, (await db.Set<SigningSession>().AsNoTracking().SingleAsync(s => s.SigningSessionId == earlier.SigningSessionId)).Status);
        Assert.Empty(await db.Notifications.ToListAsync());
        await tx.CommitAsync();
    }

    [Fact]
    public async Task Customer_signature_of_a_cancellation_agreement_cancels_the_contract_and_ends_its_price_list()
    {
        var parent = Document("HD-PARENT", ContractStatus.Active);
        var (agreement, session, _) = await Add("HS-CANCEL", companySigned: true);
        var stored = await db.Contracts.SingleAsync(c => c.ContractId == agreement.ContractId);
        stored.DocumentType = ContractDocumentType.CancellationAgreement;
        stored.ParentContractId = parent.ContractId;
        stored.StartDate = DateOnly.FromDateTime(now);
        var list = new PriceList { PriceListId = Guid.NewGuid(), PriceListCode = "BG-1", ContractId = parent.ContractId, Status = PriceListStatus.Effective,
            EffectiveFrom = new(2026, 1, 1), EffectiveTo = new(2027, 12, 31), AppliedFrom = new(2026, 1, 1), AppliedTo = new(2027, 12, 31) };
        db.AddRange(parent, list);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var descriptor = new SigningDocument(agreement.ContractId, agreement.ContractCode, agreement.Title, "Signing", 4, owner, parent.ContractId, "{}");
        var record = (await Repository.SessionAsync(agreement.ContractId, session.SigningSessionId, default))!;
        await Repository.SignAsync(descriptor, record, "customer", "canvas",
            new StagedContractFile { Name = "signed.html", StorageKey = "k", Size = 1, Fingerprint = "f" }, now, default);
        var cancelled = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent.ContractId);
        Assert.Equal(ContractStatus.Cancelled, cancelled.Status);
        Assert.Equal(signer, cancelled.CancelledBy);
        Assert.Contains("HS-CANCEL", cancelled.CancellationReason);
        Assert.Equal(ContractStatus.Signed, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == agreement.ContractId)).Status);
        var ended = await db.Set<PriceList>().AsNoTracking().SingleAsync();
        Assert.Equal(PriceListStatus.Expired, ended.Status);
        Assert.Equal(DateOnly.FromDateTime(now), ended.AppliedTo);
    }

    [Fact]
    public async Task Customer_signature_delivers_the_approved_price_lists_and_notifies_only_the_chief_accountant()
    {
        var (contract, session, _) = await Add("HD-PRICED", companySigned: true);
        var chief = Guid.NewGuid();
        var staff = Guid.NewGuid();
        foreach (var (id, role) in new[] { (chief, UserRole.AccountingManager), (staff, UserRole.Accountant) })
            db.Add(new UserAccount { UserId = id, Username = id.ToString(), FullName = role.ToString(), CompanyEmail = $"{id:N}@example.test", PasswordHash = "test-only",
                DepartmentId = department, Role = role, Status = UserStatus.Active, MustChangePassword = false });
        var service = new Service { ServiceId = Guid.NewGuid(), ServiceCode = "DV-1", ServiceName = "Storage", Unit = "day" };
        var list = new PriceList { PriceListId = Guid.NewGuid(), PriceListCode = "BG-PRICED", ContractId = contract.ContractId, Version = 3,
            Status = PriceListStatus.Approved, EffectiveFrom = new(2026, 1, 1), EffectiveTo = new(2027, 12, 31) };
        db.AddRange(service, list, new PriceListLine { LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractId = contract.ContractId,
            ContractItemId = Guid.NewGuid(), ServiceId = service.ServiceId, Unit = "day", UnitPrice = 1000, TaxRate = 8 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var snapshot = await Repository.LockedAsync(null, contract.ContractCode, d => Task.FromResult(d.Snapshot), default);
        Assert.Contains("\"priceLists\":[{\"Code\":\"BG-PRICED\"", snapshot);
        Assert.Contains("\"Service\":\"Storage\"", snapshot);
        var chiefActor = new Actor(chief, "AccountingManager", department, "Chief");
        Assert.Equal("NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() =>
            Repository.LockedAsync(chiefActor, contract.ContractCode, d => Task.FromResult(d.MayViewDocument), default))).Code);

        var descriptor = new SigningDocument(contract.ContractId, contract.ContractCode, contract.Title, "Signing", 4, owner, null, "{}");
        var record = (await Repository.SessionAsync(contract.ContractId, session.SigningSessionId, default))!;
        await Repository.SignAsync(descriptor, record, "customer", "canvas",
            new StagedContractFile { Name = "signed.html", StorageKey = "priced", Size = 1, Fingerprint = "priced" }, now, default);

        var receipts = await db.Set<MailOutbox>().AsNoTracking().Where(m => m.PriceListId == list.PriceListId).ToListAsync();
        Assert.All(receipts, m => Assert.True(m is { Purpose: "PriceListOfficial", State: "Sent", ContentVersion: 3 }));
        Assert.Equal("c@example.test", Assert.Single(receipts, m => m.Party == "customer").Recipient);
        Assert.Single(receipts, m => m.Party == "accounting");
        var notice = Assert.Single(await db.Notifications.AsNoTracking().Where(n => n.RecordId == list.PriceListId).ToListAsync());
        Assert.Equal(chief, notice.RecipientId);
        Assert.Equal(NotificationKinds.PriceListOfficial, NotificationKinds.Of(notice.Content));
        var completed = Assert.Single(await db.Notifications.AsNoTracking().Where(n => n.RecordId == contract.ContractId).ToListAsync());
        Assert.Equal(owner, completed.RecipientId);
        Assert.Equal(NotificationKinds.SigningCompletedMessage(contract.ContractCode, contract.Title, true), completed.Content);
        var logs = await db.Set<AuditLog>().AsNoTracking().Where(a => a.EntityId == list.PriceListId && a.Action == "PRICE_OFFICIAL_SENT").ToListAsync();
        Assert.Equal(2, logs.Count);
        Assert.All(logs, a => Assert.Null(a.ActorId));
        Assert.True(await Repository.LockedAsync(chiefActor, contract.ContractCode, d => Task.FromResult(d.MayViewDocument), default));
        Assert.Equal((contract.ContractCode, session.SigningSessionId), await Repository.SignedWithPriceAsync("BG-PRICED", default));
    }

    [Theory]
    [InlineData(false, "Pending", 0)]
    [InlineData(true, "Sent", 1)]
    public async Task Retry_resends_a_delivered_customer_invitation_only_until_the_customer_signs(bool customerSigned, string state, int attempts)
    {
        var (contract, session, _) = await Add("HD-RESEND", companySigned: true, customerSigned: customerSigned);
        var sent = new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.Contract, ContractId = contract.ContractId,
            SigningSessionId = session.SigningSessionId, Party = "customer", Recipient = "c@example.test", Body = "link", State = "Sent",
            Attempts = 1, SentAt = now, NextAttemptAt = now, CreatedAt = now };
        db.Add(sent);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var record = (await Repository.SessionAsync(contract.ContractId, session.SigningSessionId, default))!;
        await Repository.RetryAsync(record, default);
        var mail = await db.Set<MailOutbox>().AsNoTracking().SingleAsync(m => m.Id == sent.Id);
        Assert.Equal((state, attempts, "link"), (mail.State, mail.Attempts, mail.Body));
    }

    [Fact]
    public async Task Customer_invitation_is_logged_and_the_owner_is_notified_once_it_is_sent()
    {
        var (contract, session, _) = await Add("HD-INVITE", companySigned: true);
        var sent = new MailOutbox { Id = Guid.NewGuid(), RecordType = DocumentRecordType.Contract, ContractId = contract.ContractId,
            SigningSessionId = session.SigningSessionId, Party = "customer", Recipient = "c@example.test", Body = "link", State = "Pending", NextAttemptAt = now, CreatedAt = now };
        db.Add(sent);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await Repository.DeliverAsync(sent.Id, (_, _, _) => throw new InvalidOperationException("smtp down"), now, default);
        Assert.Single(await db.Set<AuditLog>().AsNoTracking().Where(a => a.Action == "SIGNING_INVITATION_FAILED").ToListAsync());
        Assert.Empty(await db.Notifications.AsNoTracking().ToListAsync());

        var retryAt = (await db.Set<MailOutbox>().AsNoTracking().SingleAsync(m => m.Id == sent.Id)).NextAttemptAt;
        await Repository.DeliverAsync(sent.Id, (_, _, _) => Task.CompletedTask, retryAt, default);
        var log = Assert.Single(await db.Set<AuditLog>().AsNoTracking().Where(a => a.Action == "SIGNING_INVITATION_SENT").ToListAsync());
        Assert.Equal(contract.ContractId, log.EntityId);
        var notice = Assert.Single(await db.Notifications.AsNoTracking().ToListAsync());
        Assert.Equal(owner, notice.RecipientId);
        Assert.Equal(NotificationKinds.SigningInvited, NotificationKinds.Of(notice.Content));
    }

    [Fact]
    public async Task Future_cancellation_waits_for_its_effective_day()
    {
        var parent = Document("HD-FUTURE-CANCEL", ContractStatus.Signed);
        parent.StartDate = DateOnly.FromDateTime(now).AddDays(10);
        var (agreement, session, _) = await Add("HS-FUTURE-CANCEL", companySigned: true);
        var stored = await db.Contracts.SingleAsync(c => c.ContractId == agreement.ContractId);
        stored.DocumentType = ContractDocumentType.CancellationAgreement;
        stored.ParentContractId = parent.ContractId;
        stored.StartDate = DateOnly.FromDateTime(now).AddDays(2);
        db.Add(parent);
        db.Add(new ContractExitCase { Id = Guid.NewGuid(), Code = "EXIT-FUTURE", ContractId = parent.ContractId,
            DocumentId = stored.ContractId, Kind = "cancellation", EffectiveOn = stored.StartDate });
        await db.SaveChangesAsync();
        var descriptor = new SigningDocument(agreement.ContractId, agreement.ContractCode, agreement.Title, "Signing", 4, owner, parent.ContractId, "{}");
        var record = (await Repository.SessionAsync(agreement.ContractId, session.SigningSessionId, default))!;
        await Repository.SignAsync(descriptor, record, "customer", "canvas",
            new StagedContractFile { Name = "signed.html", StorageKey = "future-k", Size = 1, Fingerprint = "future-f" }, now, default);
        Assert.Equal(ContractStatus.Signed, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent.ContractId)).Status);
        var dueClock = new FixedClock(now.AddDays(2));
        await new ContractLifecycle(db, new AppendixEffectivity(db, dueClock), new QTKD.Infrastructure.Repositories.Contracts.ContractRenewalRepository(db, new AppendixEffectivity(db, dueClock), dueClock), dueClock).Run(default);
        Assert.Equal(ContractStatus.Cancelled, (await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == parent.ContractId)).Status);
    }

    [Fact]
    public async Task Customer_decline_returns_document_to_approved_cancels_mail_and_notifies_owner()
    {
        var document = Document("HD-DECLINE", ContractStatus.Approved);
        db.Add(document);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var id = Guid.NewGuid();
        var descriptor = new SigningDocument(document.ContractId, document.ContractCode, document.Title, "Approved", 4, owner, null, "{}");
        await using var tx = await db.Database.BeginTransactionAsync();
        await Repository.CreateAsync(descriptor, new(owner, "SalesStaff", department, "Owner"), id,
            new() { BaseVersion = 4, CustomerSignerName = "Customer", CustomerSignerEmail = "c@example.test", CustomerSignerTitle = "Director" },
            new(signer, "Selected signer", "s@example.test"),
            new SigningEvidence { SigningSessionId = id, DocumentVersion = 4, Snapshot = "{}", ExpiresAt = now.AddDays(1), CreatedAt = now },
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "customer", State = "Pending", NextAttemptAt = now },
            new() { Id = Guid.NewGuid(), SigningSessionId = id, Party = "company", State = "Sent", NextAttemptAt = now }, false, default);
        var session = (await Repository.SessionAsync(document.ContractId, id, default))!;
        await Repository.DeclineAsync(descriptor with { Status = "Signing" }, session, "Sai giá", now, default);

        var stored = await db.Set<SigningSession>().AsNoTracking().SingleAsync(s => s.SigningSessionId == id);
        Assert.Equal((SigningStatus.Declined, "Sai giá", (DateTime?)now), (stored.Status, stored.Reason, stored.ResultAt));
        var contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == document.ContractId);
        Assert.Equal((ContractStatus.Approved, 4), (contract.Status, contract.Version));
        Assert.Equal("Sent", (await db.Set<MailOutbox>().SingleAsync(m => m.Party == "company")).State);
        Assert.Equal("Cancelled", (await db.Set<MailOutbox>().SingleAsync(m => m.Party == "customer")).State);
        var notice = await db.Notifications.SingleAsync(n => n.RecipientId == owner);
        Assert.Equal(NotificationKinds.SigningDeclined, NotificationKinds.Of(notice.Content));
        Assert.Contains("Sai giá", notice.Content);
        var audit = await db.Set<AuditLog>().SingleAsync(a => a.Action == "CUSTOMER_DECLINED");
        Assert.Null(audit.ActorId);
        await tx.CommitAsync();
    }

    [Theory]
    [InlineData(ContractStatus.Signing, "signing")]
    [InlineData(ContractStatus.Signed, "signed")]
    [InlineData(ContractStatus.Active, "active")]
    [InlineData(ContractStatus.Expired, "expired")]
    public async Task Completed_approval_history_keeps_current_signing_lifecycle_status(ContractStatus status, string expected)
    {
        var document = Document("HD-HISTORY", status);
        db.Add(new QTKD.Domain.Identity.Department { DepartmentId = department, Code = "KD", DepartmentName = "Sales" });
        db.Add(document);
        db.Add(new ApprovalRound
        {
            RoundId = Guid.NewGuid(), ContractId = document.ContractId, RecordType = DocumentRecordType.Contract,
            RecordVersion = document.Version, RoundNo = 1, SubmittedBy = owner, SubmittedAt = now,
            Result = ApprovalResult.Completed, RecordSnapshot = "{\"workflow\":{\"stages\":[\"SalesManager\",\"LegalStaff\",\"BoardMember\"]}}"
        });
        await db.SaveChangesAsync();
        // Read does not publish notifications; use the real projection without a delivery transport.
        var history = await new ContractApprovalRepository(db, null!).Read(document.ContractId, default);
        Assert.NotNull(history);
        Assert.Equal(expected, history.Status);
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private sealed class ReadCommands : DbCommandInterceptor
    {
        public List<string> Reads { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Reads.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class FixedClock(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(now);
    }
}
