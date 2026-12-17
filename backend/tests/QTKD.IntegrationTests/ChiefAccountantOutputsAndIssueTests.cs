using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;
using DomainUser = QTKD.Domain.Identity.UserAccount;
using DomainUserRole = QTKD.Domain.Identity.UserRole;
using DomainUserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.IntegrationTests;

public sealed class ChiefAccountantOutputsAndIssueTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static readonly string[] ChiefAccountantGrants =
    [
        "areas.view", "outputs.view", "payments.view", "prices.view", "customers.billing-dossier",
        "payments.create", "payments.reconcile", "payments.cancel", "payments.request-revision",
        "approvals.track", "approvals.approve", "approvals.assign",
    ];

    [Fact]
    public async Task OutputRepository_ChiefAccountant_ReadsLockedSnapshot_ScopedPayments_AndReceivesLockAndRelockNotifications()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        await using var db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();

        var now = new DateTime(2027, 3, 15, 10, 0, 0, DateTimeKind.Utc);
        var ktoanDept = new Department { DepartmentId = Guid.NewGuid(), Code = "KTOAN", DepartmentName = "Kế toán" };
        var ktDept = new Department { DepartmentId = Guid.NewGuid(), Code = "KT", DepartmentName = "Khai thác" };
        var chiefId = Guid.NewGuid();
        var accountantId = Guid.NewGuid();
        var inactiveChiefId = Guid.NewGuid();
        var opsManagerId = Guid.NewGuid();
        var opsStaffId = Guid.NewGuid();
        var salesId = Guid.NewGuid();

        db.Departments.AddRange(ktoanDept, ktDept);
        db.UserAccounts.AddRange(
            User(chiefId, "ktt", "Kế toán trưởng", ktoanDept.DepartmentId, DomainUserRole.AccountingManager, DomainUserStatus.Active),
            User(accountantId, "nvkt", "Nhân viên Kế toán", ktoanDept.DepartmentId, DomainUserRole.Accountant, DomainUserStatus.Active),
            User(inactiveChiefId, "ktt-inactive", "KTT Ngưng", ktoanDept.DepartmentId, DomainUserRole.AccountingManager, DomainUserStatus.Disabled),
            User(opsManagerId, "tpkt", "Trưởng phòng KT", ktDept.DepartmentId, DomainUserRole.OperationsManager, DomainUserStatus.Active),
            User(opsStaffId, "nvkt-ops", "Nhân viên KT", ktDept.DepartmentId, DomainUserRole.OperationsStaff, DomainUserStatus.Active),
            User(salesId, "nvkd", "Nhân viên KD", Guid.NewGuid(), DomainUserRole.SalesStaff, DomainUserStatus.Active));
        await db.SaveChangesAsync();
        ktoanDept.ManagerId = chiefId;
        ktDept.ManagerId = opsManagerId;

        db.Grants.AddRange(
            new RolePermission { Role = DomainUserRole.Accountant, PermissionCode = "outputs.view" },
            new RolePermission { Role = DomainUserRole.Accountant, PermissionCode = "payments.view" },
            new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = "outputs.view" },
            new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = "payments.view" },
            new RolePermission { Role = DomainUserRole.OperationsManager, PermissionCode = "outputs.view" },
            new RolePermission { Role = DomainUserRole.OperationsManager, PermissionCode = "outputs.lock" });

        var customer = new Customer { CustomerId = Guid.NewGuid(), CustomerCode = "KH-OUT-194", CustomerName = "Khách hàng 194" };
        var contract = new Contract
        {
            ContractId = Guid.NewGuid(), ContractCode = "HD-194-001", CustomerId = customer.CustomerId, OwnerId = salesId,
            Title = "Hợp đồng 194", ContractType = "Logistics", SourceMode = "blank", DocumentType = ContractDocumentType.Contract,
            CustomerSnapshot = "{}", StartDate = new(2027, 1, 1), EndDate = new(2027, 12, 31),
            PaymentTerms = "30 ngày", Content = "Điều khoản", Status = ContractStatus.Active,
        };
        var service = new Service { ServiceId = Guid.NewGuid(), ServiceCode = "DV-BX", ServiceName = "Bốc xếp", Unit = "TEU", RequiresArea = false };
        db.AddRange(customer, contract, service);

        // 1. Draft period (must remain hidden from AccountingManager)
        var draftPeriod = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), ContractId = contract.ContractId, BillingPeriod = "2027-02",
            Revision = 1, Status = VolumeStatus.Draft,
        };
        var draftLine = new VolumeLine
        {
            VolumeLineId = Guid.NewGuid(), VolumePeriodId = draftPeriod.VolumePeriodId,
            RecordCode = "SL-2027-DRAFT", PublicCode = "SL-2027-000010", ServiceId = service.ServiceId,
            Quantity = 10m, Unit = "TEU", PerformedAt = now.AddDays(-20), SourceKind = "Document", SourceKey = "DRAFT-1",
            ConfirmationStatus = "Confirmed", RecordedBy = opsStaffId, RecordedAt = now.AddDays(-20), Version = 1,
        };

        // 2. Locked period with snapshot v1, currently in Adjusting status after working mutation
        var lockedPeriod = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), ContractId = contract.ContractId, BillingPeriod = "2027-03",
            Revision = 2, Status = VolumeStatus.Locked, LockedBy = opsManagerId, LockedAt = now.AddDays(-5),
        };
        var lockedLine = new VolumeLine
        {
            VolumeLineId = Guid.NewGuid(), VolumePeriodId = lockedPeriod.VolumePeriodId,
            RecordCode = "SL-2027-LOCKED", PublicCode = "SL-2027-000011", ServiceId = service.ServiceId,
            Quantity = 24m, Unit = "TEU", PerformedAt = now.AddDays(-10), SourceKind = "Document", SourceKey = "LOCKED-1",
            ConfirmationStatus = "Confirmed", RecordedBy = opsStaffId, RecordedAt = now.AddDays(-10), Version = 1,
        };
        var lockedFile = new Attachment
        {
            AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.VolumeLine, VolumeLineId = lockedLine.VolumeLineId,
            FileName = "locked-v1.pdf", FilePath = "outputs/locked-v1.pdf", FileSize = 128,
            ContentType = "application/pdf", UploadedBy = opsStaffId, UploadedAt = now.AddDays(-10),
        };
        var v1Id = Guid.NewGuid();
        var v1LineSnapshot = new OutputListItem(
            lockedLine.VolumeLineId, lockedLine.PublicCode, lockedPeriod.VolumePeriodId, contract.ContractCode, customer.CustomerName,
            lockedPeriod.BillingPeriod, "Locked", service.ServiceId, service.ServiceName, null, null, null,
            24m, "TEU", lockedLine.PerformedAt, "Document", "LOCKED-1", "Confirmed", "Nhân viên KT", lockedLine.RecordedAt, 1, null, null)
        {
            ContractId = contract.ContractId,
            LockedRevision = 1,
            Files = [new OutputFile(lockedFile.AttachmentId, lockedFile.FileName, lockedFile.FileSize, lockedFile.UploadedAt)],
        };
        var v1Snapshot = new VolumePeriodVersion
        {
            VolumePeriodVersionId = v1Id, VolumePeriodId = lockedPeriod.VolumePeriodId, Revision = 1,
            LockedBy = opsManagerId, LockedAt = now.AddDays(-5),
            Snapshot = JsonSerializer.Serialize(new
            {
                periodId = lockedPeriod.VolumePeriodId,
                contractId = contract.ContractId,
                billingPeriod = lockedPeriod.BillingPeriod,
                revision = 1,
                lines = new[] { v1LineSnapshot },
                groups = new[] { new OutputGroup(service.ServiceId, null, service.ServiceName, null, "TEU", 24m, 1) },
                warnings = Array.Empty<string>(),
            }, WebJson),
        };
        db.AddRange(draftPeriod, draftLine, lockedPeriod, lockedLine, lockedFile, v1Snapshot);

        // 3. Payment statements linked to v1 for shared scope verification
        var ownStmt = Statement("BTT-2027-001", accountantId, lockedPeriod.VolumePeriodId, v1Id, contract.ContractId, customer.CustomerName);
        var assignedStmt = Statement("BTT-2027-002", chiefId, lockedPeriod.VolumePeriodId, v1Id, contract.ContractId, customer.CustomerName);
        var reassignedStmt = Statement("BTT-2027-003", chiefId, lockedPeriod.VolumePeriodId, v1Id, contract.ContractId, customer.CustomerName);
        db.AddRange(ownStmt, assignedStmt, reassignedStmt);
        db.AddRange(
            StatementLine(ownStmt.StatementId, lockedLine.VolumeLineId),
            StatementLine(assignedStmt.StatementId, lockedLine.VolumeLineId),
            StatementLine(reassignedStmt.StatementId, lockedLine.VolumeLineId));
        AddRound(db, assignedStmt, 1, accountantId);
        AddRound(db, reassignedStmt, 1, accountantId);
        AddRound(db, reassignedStmt, 2, chiefId); // Reassigned in newer round -> Accountant loses access

        await db.SaveChangesAsync();

        var repo = new OutputRepository(db, null!);
        var chief = new Actor(chiefId, nameof(DomainUserRole.AccountingManager), ktoanDept.DepartmentId, "Kế toán trưởng", ktoanDept.DepartmentId);
        var accountant = new Actor(accountantId, nameof(DomainUserRole.Accountant), ktoanDept.DepartmentId, "Nhân viên Kế toán", null);
        var opsManager = new Actor(opsManagerId, nameof(DomainUserRole.OperationsManager), ktDept.DepartmentId, "Trưởng phòng KT", ktDept.DepartmentId);

        // A. Locked read-only visibility: Chief Accountant sees locked period & line, never Draft
        var (lines, total) = await repo.List(chief, new OutputFilter(null, null, null, null, null, null, null), now, CancellationToken.None);
        Assert.Equal(1, total);
        Assert.Equal(lockedLine.VolumeLineId, Assert.Single(lines).Id);
        await Assert.ThrowsAsync<BusinessException>(() => repo.Get(chief, draftLine.VolumeLineId, now, CancellationToken.None));
        var periods = await repo.Periods(chief, now, includePreparation: false, CancellationToken.None);
        Assert.Equal(lockedPeriod.VolumePeriodId, Assert.Single(periods).Id);
        await Assert.ThrowsAsync<BusinessException>(() => repo.HistoryAccess(chief, draftPeriod.VolumePeriodId, null, now, CancellationToken.None));

        // B. Shared payment scope in volume history (PaymentWorkflowRepository.Visible)
        var chiefRefs = await repo.HistoryPaymentReferences(chief, lockedPeriod.VolumePeriodId, v1Id, lockedLine.VolumeLineId, null, CancellationToken.None);
        Assert.Equal(
            new[] { ownStmt.StatementId, assignedStmt.StatementId, reassignedStmt.StatementId }.Order(),
            chiefRefs.Select(r => r.Id).Order());

        var accountantRefs = await repo.HistoryPaymentReferences(accountant, lockedPeriod.VolumePeriodId, v1Id, lockedLine.VolumeLineId, null, CancellationToken.None);
        Assert.Equal(
            new[] { ownStmt.StatementId, assignedStmt.StatementId }.Order(),
            accountantRefs.Select(r => r.Id).Order());

        // C. Snapshot immutability while Adjusting after working line & evidence change
        var unlockId = Guid.NewGuid();
        await InsertSqliteUnlockAsync(db, unlockId, "MK-2027-000001", lockedPeriod.VolumePeriodId, v1Id, "Adjusting", opsManagerId, now.AddHours(-2), opsManagerId, now.AddHours(-1), opsManagerId, now.AddMinutes(-30), lockedLine.VolumeLineId);
        var unlock = await db.Set<OutputUnlock>().SingleAsync(u => u.Id == unlockId);
        lockedPeriod.ActiveUnlockId = unlockId;
        // Mutate working line & attach a new uncommitted working file
        lockedLine.Quantity = 99m;
        lockedLine.Version = 2;
        var workingFile = new Attachment
        {
            AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.VolumeLine, VolumeLineId = lockedLine.VolumeLineId,
            FileName = "working-uncommitted-v2.pdf", FilePath = "outputs/working-v2.pdf", FileSize = 256,
            ContentType = "application/pdf", UploadedBy = opsStaffId, UploadedAt = now,
        };
        db.Add(workingFile);
        await db.SaveChangesAsync();

        // Live line is hidden during Adjusting
        await Assert.ThrowsAsync<BusinessException>(() => repo.Get(chief, lockedLine.VolumeLineId, now, CancellationToken.None));
        // Period endpoint returns the locked v1 snapshot with SnapshotVersionId (NOT mutated 99m or working file)
        var adjustingPeriod = await repo.Period(chief, lockedPeriod.VolumePeriodId, now, CancellationToken.None);
        Assert.Equal("Adjusting", adjustingPeriod.Period.Status);
        Assert.Equal(v1Id, adjustingPeriod.SnapshotVersionId);
        var snapLine = Assert.Single(adjustingPeriod.Lines);
        Assert.Equal(24m, snapLine.Quantity);
        Assert.Equal([lockedFile.AttachmentId], snapLine.Files.Select(f => f.Id).ToArray());

        // OutputService.VersionDetail(v1) preserves locked snapshot quantity & files, and rejects working file download via HistoricalEvidence
        var outputService = new OutputService(repo, new FakeStorage(), new FakeAudit(), TimeProvider.System);
        var v1Detail = await outputService.VersionDetail(chief, lockedPeriod.VolumePeriodId, v1Id, lockedLine.VolumeLineId, CancellationToken.None);
        Assert.Equal(24m, Assert.Single(v1Detail.Lines).Quantity);
        Assert.Equal([lockedFile.AttachmentId], v1Detail.Lines[0].Files.Select(f => f.Id).ToArray());
        var forbiddenWorkingFile = await Assert.ThrowsAsync<BusinessException>(() =>
            outputService.HistoricalEvidence(chief, lockedPeriod.VolumePeriodId, v1Id, lockedLine.VolumeLineId, workingFile.AttachmentId, CancellationToken.None));
        Assert.Equal(404, forbiddenWorkingFile.Status);

        // D. Lock & Relock notifications: exact recipients, source_event_key, and no duplicate on idempotent relock retry
        await repo.Notify(lockedPeriod, opsManager, "lock", null, "Kỳ sản lượng đã khóa.", missingPrice: false, now, CancellationToken.None);
        await repo.NotifyUnlock(unlock, "relock", "Kỳ sản lượng đã khóa lại.", now, CancellationToken.None);
        await db.SaveChangesAsync();

        var lockEventKey = $"outputs:{lockedPeriod.VolumePeriodId:N}:{lockedPeriod.Revision}:lock";
        var lockRecipients = await db.Notifications.AsNoTracking()
            .Where(n => n.SourceEventKey == lockEventKey)
            .Select(n => n.RecipientId)
            .OrderBy(id => id)
            .ToArrayAsync();
        Assert.Equal(new[] { accountantId, chiefId }.OrderBy(id => id).ToArray(), lockRecipients);

        var relockEventKey = $"outputs:unlock:{unlock.Id:N}:relock";
        var relockRecipients = await db.Notifications.AsNoTracking()
            .Where(n => n.SourceEventKey == relockEventKey)
            .Select(n => n.RecipientId)
            .OrderBy(id => id)
            .ToArrayAsync();
        Assert.Equal(new[] { accountantId, chiefId }.OrderBy(id => id).ToArray(), relockRecipients);
        Assert.DoesNotContain(inactiveChiefId, relockRecipients);

        // Idempotent relock retry (when ResultVersionId is already set): returns existing locked version without creating duplicate notifications
        var v2Id = Guid.NewGuid();
        db.Add(new VolumePeriodVersion
        {
            VolumePeriodVersionId = v2Id, VolumePeriodId = lockedPeriod.VolumePeriodId, Revision = 2,
            LockedBy = opsManagerId, LockedAt = now, Snapshot = v1Snapshot.Snapshot,
        });
        unlock.Status = "Completed";
        unlock.ResultVersionId = v2Id;
        lockedPeriod.ActiveUnlockId = null;
        await db.SaveChangesAsync();

        var retryResult = await new OutputService(new IdempotentRelockRepo(repo, lockedPeriod), new FakeStorage(), new FakeAudit(), TimeProvider.System)
            .Relock(opsManager, unlock.Id, lockedPeriod.Revision, CancellationToken.None);
        Assert.Equal(v2Id, retryResult.Id);

        var relockCountAfterRetry = await db.Notifications.AsNoTracking()
            .Where(n => n.SourceEventKey == relockEventKey)
            .GroupBy(n => n.RecipientId)
            .Select(g => new { RecipientId = g.Key, Count = g.Count() })
            .ToListAsync();
        Assert.Equal(2, relockCountAfterRetry.Count);
        Assert.All(relockCountAfterRetry, row => Assert.Equal(1, row.Count));
    }

    [Fact]
    public async Task HttpPipeline_ChiefAccountant_With795Grants_CanReadLockedOutputs_AndIsForbiddenFromAllWriteConfirmLockUnlockEndpoints()
    {
        using var factory = new ApiFactory { ForceSqlite = true };
        using var initClient = await factory.Client();

        var chiefId = Guid.NewGuid();
        var opsStaffId = Guid.NewGuid();
        var opsManagerId = Guid.NewGuid();
        var salesId = Guid.NewGuid();
        var chiefUsername = $"{factory.Prefix}.chief";
        Guid lockedPeriodId;
        Guid lockedVersionId;
        Guid lockedLineId;
        Guid unlockRequestId;
        Guid contractId;
        Guid serviceId;
        Guid statementId;
        string statementCode = "BTT-2027-VOL-194";

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
            var kt = await db.Departments.SingleAsync(d => d.Code == "KT");
            var kd = await db.Departments.SingleAsync(d => d.Code == "KD");
            var hash = BCrypt.Net.BCrypt.HashPassword(factory.Password, 4);

            // Seed exact #795 grants for AccountingManager (without any outputs write/lock/unlock or payments.confirm-volume)
            foreach (var perm in ChiefAccountantGrants)
            {
                if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.AccountingManager && g.PermissionCode == perm))
                    db.Grants.Add(new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = perm });
            }

            db.UserAccounts.AddRange(
                new DomainUser { UserId = chiefId, Username = chiefUsername, CompanyEmail = $"{chiefUsername}@example.invalid", FullName = "Kế toán trưởng HTTP", DepartmentId = ktoan.DepartmentId, Role = DomainUserRole.AccountingManager, PasswordHash = hash, MustChangePassword = false },
                new DomainUser { UserId = opsStaffId, Username = $"{factory.Prefix}.ops.staff", CompanyEmail = $"{factory.Prefix}.ops.staff@example.invalid", FullName = "NV KT HTTP", DepartmentId = kt.DepartmentId, Role = DomainUserRole.OperationsStaff, PasswordHash = hash, MustChangePassword = false },
                new DomainUser { UserId = opsManagerId, Username = $"{factory.Prefix}.ops.mgr", CompanyEmail = $"{factory.Prefix}.ops.mgr@example.invalid", FullName = "TP KT HTTP", DepartmentId = kt.DepartmentId, Role = DomainUserRole.OperationsManager, PasswordHash = hash, MustChangePassword = false },
                new DomainUser { UserId = salesId, Username = $"{factory.Prefix}.sales", CompanyEmail = $"{factory.Prefix}.sales@example.invalid", FullName = "NV KD HTTP", DepartmentId = kd.DepartmentId, Role = DomainUserRole.SalesStaff, PasswordHash = hash, MustChangePassword = false });
            await db.SaveChangesAsync();
            ktoan.ManagerId = chiefId;
            kt.ManagerId = opsManagerId;

            var customer = new Customer { CustomerId = Guid.NewGuid(), CustomerCode = "KH-HTTP-194", CustomerName = "Khách hàng HTTP 194", AccountManagerId = salesId };
            var contract = new Contract
            {
                ContractId = Guid.NewGuid(), ContractCode = "HD-HTTP-194", CustomerId = customer.CustomerId, OwnerId = salesId,
                OwningDepartmentId = kd.DepartmentId,
                Title = "HĐ HTTP 194", ContractType = "Logistics", SourceMode = "blank", DocumentType = ContractDocumentType.Contract,
                CustomerSnapshot = "{}", StartDate = new(2027, 1, 1), EndDate = new(2027, 12, 31),
                PaymentTerms = "30 ngày", Content = "Điều khoản", Status = ContractStatus.Active,
            };
            var service = new Service { ServiceId = Guid.NewGuid(), ServiceCode = "DV-HTTP-194", ServiceName = "Bốc xếp HTTP", Unit = "TEU", RequiresArea = false };
            var priceList = new PriceList
            {
                PriceListId = Guid.NewGuid(), PriceListCode = "BG-HTTP-194", ContractId = contract.ContractId,
                CreatedBy = salesId, OwnerId = salesId, EffectiveFrom = new(2027, 1, 1), EffectiveTo = new(2027, 12, 31),
                Status = PriceListStatus.Effective, VersionNo = 1,
            };
            contractId = contract.ContractId;
            serviceId = service.ServiceId;

            var now = new DateTime(2027, 3, 15, 8, 0, 0, DateTimeKind.Utc);
            lockedPeriodId = Guid.NewGuid();
            lockedVersionId = Guid.NewGuid();
            lockedLineId = Guid.NewGuid();
            unlockRequestId = Guid.NewGuid();

            var period = new VolumePeriod
            {
                VolumePeriodId = lockedPeriodId, ContractId = contractId, BillingPeriod = "2027-03",
                Revision = 1, Status = VolumeStatus.Locked, LockedBy = opsManagerId, LockedAt = now,
            };
            var line = new VolumeLine
            {
                VolumeLineId = lockedLineId, VolumePeriodId = lockedPeriodId, RecordCode = "SL-2027-HTTP1",
                PublicCode = "SL-2027-000194", ServiceId = serviceId, Quantity = 15m, Unit = "TEU",
                PerformedAt = now.AddDays(-2), SourceKind = "Document", SourceKey = "HTTP-194",
                ConfirmationStatus = "Confirmed", RecordedBy = opsStaffId, RecordedAt = now.AddDays(-2), Version = 1,
            };
            var snapItem = new OutputListItem(
                lockedLineId, line.PublicCode, lockedPeriodId, contract.ContractCode, customer.CustomerName,
                period.BillingPeriod, "Locked", serviceId, service.ServiceName, null, null, null,
                15m, "TEU", line.PerformedAt, "Document", "HTTP-194", "Confirmed", "NV KT HTTP", line.RecordedAt, 1, null, null)
            { ContractId = contractId, LockedRevision = 1 };
            var version = new VolumePeriodVersion
            {
                VolumePeriodVersionId = lockedVersionId, VolumePeriodId = lockedPeriodId, Revision = 1,
                LockedBy = opsManagerId, LockedAt = now,
                Snapshot = JsonSerializer.Serialize(new { lines = new[] { snapItem }, groups = Array.Empty<OutputGroup>(), warnings = Array.Empty<string>() }, WebJson),
            };
            var statement = new PaymentStatement
            {
                StatementId = Guid.NewGuid(), Code = statementCode, ContractId = contractId, BillingPeriod = "2027-03",
                PriceListId = priceList.PriceListId, VolumePeriodId = lockedPeriodId, VolumePeriodVersionId = lockedVersionId,
                VolumeRevision = 1, Status = PaymentStatus.Calculated, CreatedBy = chiefId,
                CreatedByRole = DomainUserRole.AccountingManager, CreatedAt = now, CustomerNameSnapshot = customer.CustomerName,
            };
            statementId = statement.StatementId;
            var reconciliation = new Reconciliation
            {
                ReconciliationId = Guid.NewGuid(), StatementId = statement.StatementId,
                VolumeStatus = "Pending", VolumeRequestedBy = chiefId, VolumeRequestedAt = now, VolumeRevision = 1,
            };

            db.AddRange(customer, service);
            await db.SaveChangesAsync();
            db.Add(contract);
            await db.SaveChangesAsync();
            db.AddRange(priceList, period);
            await db.SaveChangesAsync();
            db.AddRange(line, version);
            await db.SaveChangesAsync();
            db.Add(statement);
            await db.SaveChangesAsync();
            db.Add(reconciliation);
            await db.SaveChangesAsync();
            await InsertSqliteUnlockAsync(db, unlockRequestId, "MK-2027-000194", lockedPeriodId, lockedVersionId, "Pending", opsManagerId, now, null, null, null, null, lockedLineId);
        }

        // Log in as Chief Accountant via real /api/v1/auth/login JWT flow
        using var loginRes = await initClient.PostAsJsonAsync("/api/v1/auth/login", new { identifier = chiefUsername, password = factory.Password });
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        using var loginDoc = JsonDocument.Parse(await loginRes.Content.ReadAsStringAsync());
        var token = loginDoc.RootElement.GetProperty("accessToken").GetString()!;

        using var chiefClient = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost:7156"),
            AllowAutoRedirect = false,
        });
        chiefClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        chiefClient.DefaultRequestHeaders.Add("Origin", "https://localhost:7156");
        chiefClient.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");

        // 1. Baseline 200 OK checks FIRST — guarantees AccountingManager is authenticated and holds outputs.view + payments.view
        Assert.Equal(HttpStatusCode.OK, (await chiefClient.GetAsync("/api/v1/outputs")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chiefClient.GetAsync("/api/v1/outputs/periods")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chiefClient.GetAsync($"/api/v1/outputs/periods/{lockedPeriodId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chiefClient.GetAsync($"/api/v1/outputs/periods/{lockedPeriodId}/history")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await chiefClient.GetAsync($"/api/v1/outputs/periods/{lockedPeriodId}/history/detail?version={lockedVersionId}")).StatusCode);

        // Working data without version must be 403 FORBIDDEN even though outputs.view is granted
        using var workingRes = await chiefClient.GetAsync($"/api/v1/outputs/periods/{lockedPeriodId}/history/detail");
        Assert.Equal(HttpStatusCode.Forbidden, workingRes.StatusCode);
        using (var body = JsonDocument.Parse(await workingRes.Content.ReadAsStringAsync()))
            Assert.Equal("FORBIDDEN", body.RootElement.GetProperty("code").GetString());

        // 2. Forbidden write, confirm, lock, and unlock endpoints with valid CSRF & payloads
        using var recordForm = MultipartOutputPayload(new
        {
            contractId,
            billingPeriod = "2027-03",
            lines = new[] { new { serviceId, quantity = 5m, unit = "TEU", performedAt = "2027-03-10T09:00:00+07:00", sourceKey = "CA-TRY" } },
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsync("/api/v1/outputs", recordForm)).StatusCode);

        using var checkForm = MultipartOutputPayload(new
        {
            contractId,
            billingPeriod = "2027-03",
            lines = new[] { new { serviceId, quantity = 5m, unit = "TEU", performedAt = "2027-03-10T09:00:00+07:00", sourceKey = "CA-CHK" } },
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsync("/api/v1/outputs/check", checkForm)).StatusCode);

        using var adjustForm = MultipartOutputPayload(new
        {
            serviceId,
            quantity = 20m,
            unit = "TEU",
            performedAt = "2027-03-13T09:00:00+07:00",
            version = 1,
            reason = "KTT không được điều chỉnh",
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsync($"/api/v1/outputs/{lockedLineId}/adjust", adjustForm)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/periods/{lockedPeriodId}/submit", new { revision = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/periods/{lockedPeriodId}/return", new { revision = 1, reason = "Trả" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/periods/{lockedPeriodId}/lock", new { revision = 1 })).StatusCode);

        using var unlockQueueRes = await chiefClient.GetAsync("/api/v1/outputs/unlock-requests");
        Assert.Equal(HttpStatusCode.Forbidden, unlockQueueRes.StatusCode);
        using (var body = JsonDocument.Parse(await unlockQueueRes.Content.ReadAsStringAsync()))
            Assert.Equal("FORBIDDEN", body.RootElement.GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.GetAsync($"/api/v1/outputs/periods/{lockedPeriodId}/unlock-preview")).StatusCode);
        using var unlockSubmitForm = MultipartOutputPayload(new
        {
            baseVersionId = lockedVersionId,
            lineIds = new[] { lockedLineId },
            discrepancy = "D",
            reason = "R",
            basis = "B",
            scope = "S",
            impact = "I",
            impactToken = "T",
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsync($"/api/v1/outputs/periods/{lockedPeriodId}/unlock-requests", unlockSubmitForm)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/unlock-requests/{unlockRequestId}/decision", new { approve = true, note = "Duyệt" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/unlock-requests/{unlockRequestId}/open", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/outputs/unlock-requests/{unlockRequestId}/relock", new { revision = 1 })).StatusCode);

        // Confirm volume endpoints on payment statements
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.GetAsync("/api/v1/payments/volume-reconciliations")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/payments/volume-reconciliations/{statementCode}/confirm", new { revision = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await chiefClient.PostAsJsonAsync($"/api/v1/payments/volume-reconciliations/{statementCode}/discrepancy", new { revision = 1, note = "Sai lệch", lineIds = new[] { lockedLineId } })).StatusCode);

        // 3. Assert zero database mutations occurred across all rejected requests
        await using (var verifyScope = factory.Services.CreateAsyncScope())
        {
            var verifyDb = verifyScope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.Equal(1, await verifyDb.Set<VolumeLine>().CountAsync(l => l.VolumePeriodId == lockedPeriodId));
            var periodRow = await verifyDb.Set<VolumePeriod>().SingleAsync(p => p.VolumePeriodId == lockedPeriodId);
            Assert.Equal(VolumeStatus.Locked, periodRow.Status);
            Assert.Equal(1, periodRow.Revision);
            Assert.Null(periodRow.ActiveUnlockId);
            var unlockRow = await verifyDb.Set<OutputUnlock>().SingleAsync(u => u.Id == unlockRequestId);
            Assert.Equal("Pending", unlockRow.Status);
            Assert.Null(unlockRow.DecidedAt);
            var recRow = await verifyDb.Set<Reconciliation>().SingleAsync(r => r.StatementId == statementId);
            Assert.Equal("Pending", recRow.VolumeStatus);
            Assert.Null(recRow.VolumeConfirmedBy);
        }
    }

    private static async Task InsertSqliteUnlockAsync(
        QtkdDbContext db,
        Guid unlockId,
        string publicCode,
        Guid periodId,
        Guid baseVersionId,
        string status,
        Guid submittedBy,
        DateTime submittedAt,
        Guid? decidedBy,
        DateTime? decidedAt,
        Guid? openedBy,
        DateTime? openedAt,
        Guid lineId)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO output_unlock (id, public_code, period_id, base_version_id, status, discrepancy, reason, basis, scope, impact, payment_references, submitted_by, submitted_at, decided_by, decided_at, opened_by, opened_at)
            VALUES ({unlockId}, {publicCode}, {periodId}, {baseVersionId}, {status}, {"Sai số"}, {"Cập nhật"}, {"Biên bản"}, {"1 dòng"}, {"Đối chiếu lại"}, {"[]"}, {submittedBy}, {submittedAt}, {decidedBy}, {decidedAt}, {openedBy}, {openedAt})
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO output_unlock_line (unlock_id, line_id) VALUES ({unlockId}, {lineId})
            """);
    }

    private static MultipartFormDataContent MultipartOutputPayload(object payloadObj)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(JsonSerializer.Serialize(payloadObj, WebJson), Encoding.UTF8, "application/json"), "payload");
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-1.7\nTest"));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file-0", "proof.pdf");
        return form;
    }

    private static DomainUser User(Guid id, string username, string fullName, Guid departmentId, DomainUserRole role, DomainUserStatus status) => new()
    {
        UserId = id, Username = username, FullName = fullName, CompanyEmail = $"{username}@example.invalid",
        DepartmentId = departmentId, Role = role, Status = status, PasswordHash = "hash", MustChangePassword = false,
    };

    private static PaymentStatement Statement(string code, Guid createdBy, Guid periodId, Guid versionId, Guid contractId, string customerName) => new()
    {
        StatementId = Guid.NewGuid(), Code = code, CreatedBy = createdBy, ContractId = contractId,
        VolumePeriodId = periodId, VolumePeriodVersionId = versionId, PriceListId = Guid.NewGuid(),
        BillingPeriod = "2027-03", Status = PaymentStatus.Submitted, CreatedAt = DateTime.UtcNow, CustomerNameSnapshot = customerName,
    };

    private static PaymentStatementLine StatementLine(Guid statementId, Guid volumeLineId) => new()
    {
        LineId = Guid.NewGuid(), StatementId = statementId, PriceListLineId = Guid.NewGuid(),
        VolumeLineId = volumeLineId, Quantity = 24m, UnitPrice = 100m, Amount = 2400m, IsMandatory = true,
    };

    private static void AddRound(QtkdDbContext db, PaymentStatement statement, int roundNo, Guid assigneeId)
    {
        var round = new ApprovalRound
        {
            RoundId = Guid.NewGuid(), StatementId = statement.StatementId, RecordType = DocumentRecordType.PaymentStatement,
            RoundNo = roundNo, SubmittedBy = statement.CreatedBy, SubmittedAt = DateTime.UtcNow, RecordSnapshot = "{}",
        };
        db.AddRange(round, new ApprovalStep
        {
            StepId = Guid.NewGuid(), RoundId = round.RoundId, StepOrder = 1, AssigneeId = assigneeId,
            StepName = "Duyệt kế toán", StepStatus = ApprovalStepStatus.Pending, AssignedAt = DateTime.UtcNow,
        });
    }

    /// <summary>Delegates to real OutputRepository while avoiding PostgreSQL FOR UPDATE SQL on SQLite during idempotent Relock retry test.</summary>
    private sealed class IdempotentRelockRepo(OutputRepository inner, VolumePeriod period) : IOutputRepository
    {
        public Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct) => Task.FromResult(period);
        public Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct) => inner.Options(actor, now, ct);
        public Task<(IReadOnlyList<AreaHandoverEstimate> Estimates, IReadOnlyList<AreaOutputSource> Sources)> AreaHandoverBasis(Guid areaId, CancellationToken ct) => inner.AreaHandoverBasis(areaId, ct);
        public Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct) => inner.FilterOptions(actor, filter, now, ct);
        public Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct) => inner.InputOptions(actor, query, lineId, now, ct);
        public Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct) => inner.List(actor, filters, now, ct);
        public Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct) => inner.Get(actor, lineId, now, ct);
        public Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct) => inner.File(actor, lineId, fileId, now, ct);
        public Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct) => inner.VersionEvidence(lineId, fileId, ct);
        public Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null) => inner.Periods(actor, now, includePreparation, ct, contractId);
        public Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct) => inner.PeriodsPage(actor, filter, pageSize, now, ct);
        public Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct) => inner.Period(actor, id, now, ct);
        public Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct) => inner.InputContract(actor, id, now, ct);
        public Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct) => inner.SigningCompletedAt(contract, ct);
        public Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct) => inner.Validate(actor, contract, line, date, now, ct);
        public Task<bool> SourceExists(string kind, string key, CancellationToken ct) => inner.SourceExists(kind, key, ct);
        public Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct) => inner.AreaHandoverOptions(actor, areaId, now, ct);
        public Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct) => inner.AreaSources(actor, areaId, now, ct);
        public Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct) => inner.LockAreaSource(actor, id, areaId, now, ct);
        public Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct) => inner.AreaSourceEvidence(actor, id, revision, areaId, now, ct);
        public Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct) => inner.AreaHandoverContract(actor, areaId, contractId, now, ct);
        public Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct) => inner.ReceivedAreaSource(sourceId, ct);
        public Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string periodName, CancellationToken ct) => inner.LockExistingPeriod(contractId, periodName, ct);
        public void AddAreaSource(AreaOutputSource source) => inner.AddAreaSource(source);
        public Task<AreaOutputSource?> AreaSourceWithReference(Guid contractId, string periodName, string reference, CancellationToken ct) => inner.AreaSourceWithReference(contractId, periodName, reference, ct);
        public Task<bool> IsLocked(Guid contractId, string periodName, CancellationToken ct) => inner.IsLocked(contractId, periodName, ct);
        public Task<VolumePeriod> LockForEntry(Guid contractId, string periodName, CancellationToken ct) => inner.LockForEntry(contractId, periodName, ct);
        public Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct) => inner.Edit(actor, id, now, ct);
        public void AddLine(OutputChange change) => inner.AddLine(change);
        public void AddAdjustment(Attachment file, VolumeLineVersion version) => inner.AddAdjustment(file, version);
        public void AddSnapshot(VolumePeriodVersion snapshot) => inner.AddSnapshot(snapshot);
        public Task Notify(VolumePeriod p, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct) => inner.Notify(p, actor, action, submitter, text, missingPrice, now, ct);
        public Task Save(CancellationToken ct) => inner.Save(ct);
        public Task<Guid?> ActiveUnlock(Guid p, CancellationToken ct) => inner.ActiveUnlock(p, ct);
        public Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct) => inner.UnlockIncludes(unlock, line, ct);
        public Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? p, Guid? id, DateTime now, CancellationToken ct, string? code = null, string? status = null, bool includeQueue = false) => inner.UnlockRequests(actor, p, id, now, ct, code, status, includeQueue);
        public Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct) => inner.Unlock(id, tracking, ct);
        public Task<OutputLockedVersion[]> LockedVersions(Guid p, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null) => inner.LockedVersions(p, ct, unlockViewer, asOf);
        public Task<string> LockedSnapshot(Guid p, Guid version, CancellationToken ct) => inner.LockedSnapshot(p, version, ct);
        public Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct) => inner.PublicLineCodes(ids, ct);
        public Task<OutputPaymentReference[]> PaymentReferences(Guid p, Guid[]? lines, CancellationToken ct) => inner.PaymentReferences(p, lines, ct);
        public Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid p, Guid version, Guid? line, Guid? statement, CancellationToken ct) => inner.HistoryPaymentReferences(actor, p, version, line, statement, ct);
        public Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct) => inner.HasPermission(actor, permission, ct);
        public Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid p, Guid[] lines, CancellationToken ct) => inner.OverlappingUnlock(p, lines, ct);
        public Task<OutputUnlock[]> CurrentUnlocks(Guid p, Guid except, CancellationToken ct) => inner.CurrentUnlocks(p, except, ct);
        public Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct) => inner.NotifyUnlock(request, action, message, now, ct);
        public void AddUnlock(OutputUnlock request) => inner.AddUnlock(request);
        public Task<string> HistoryAccess(Actor actor, Guid p, Guid? line, DateTime now, CancellationToken ct) => inner.HistoryAccess(actor, p, line, now, ct);
        public Task<Guid[]> VisibleHistoryLines(Actor actor, Guid p, Guid? line, DateTime now, CancellationToken ct) => inner.VisibleHistoryLines(actor, p, line, now, ct);
        public Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct) => inner.VersionChanges(versions, ct);
        public Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct) => inner.OpenHold(line, ct);
        public void AddHold(OutputReconciliationHold hold) => inner.AddHold(hold);
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public Task<StagedContractFile> StageAsync(Stream content, string fileName, long size, CancellationToken ct) => throw new NotImplementedException();
        public Stream Open(FileMetadata file) => new MemoryStream(Encoding.UTF8.GetBytes("test"));
        public void Discard(StagedContractFile file) { }
    }

    private sealed class FakeAudit : IAuditLogRepository
    {
        public Task AppendAsync(AuditEntry entry, CancellationToken ct) => Task.CompletedTask;
        public Task<(IReadOnlyList<AuditLogRecord> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct) => throw new NotImplementedException();
        public Task<AuditLogRecord?> FindAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<AuditFilterOptions> OptionsAsync(CancellationToken ct) => throw new NotImplementedException();
    }
}
