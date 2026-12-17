using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Signatures;
using QTKD.Infrastructure.Persistence;
using Xunit;
using DomainUser = QTKD.Domain.Identity.UserAccount;
using DomainUserRole = QTKD.Domain.Identity.UserRole;
using DomainUserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.IntegrationTests;

[CollectionDefinition("PaymentWorkflowDb", DisableParallelization = true)]
public sealed class PaymentWorkflowDbCollection;

/// <summary>TASK-191 (#798): Real PostgreSQL HTTP integration tests for 1-step (KTT) and 2-step (NVKT) payment approval routes.</summary>
[Collection("PaymentWorkflowDb")]
public sealed class PaymentApprovalRoutingTests : IDisposable
{
    private readonly ApiFactory factory = new() { SigningPublicBaseUrl = "https://localhost:7156" };
    private readonly Guid nvktCreatorId = Guid.NewGuid();
    private readonly Guid nvktReviewerId = Guid.NewGuid();
    private readonly Guid kttManagerId = Guid.NewGuid();
    private readonly Guid salesViewerId = Guid.NewGuid();
    // Deterministic GUIDs for tie-breaker verification (UserId ASC)
    private readonly Guid boardMemberLowId = Guid.Parse($"00000001-0000-4000-8000-{Random.Shared.NextInt64(100000000000, 999999999999):D12}");
    private readonly Guid boardMemberHighId = Guid.Parse($"00000002-0000-4000-8000-{Random.Shared.NextInt64(100000000000, 999999999999):D12}");
    private readonly Guid boardChairLowId = Guid.Parse($"00000003-0000-4000-8000-{Random.Shared.NextInt64(100000000000, 999999999999):D12}");
    private readonly Guid boardChairManagerId = Guid.Parse($"00000004-0000-4000-8000-{Random.Shared.NextInt64(100000000000, 999999999999):D12}");

    private Guid? originalKtoanManagerId;
    private Guid? originalBgdManagerId;
    private readonly List<(DomainUserRole Role, string Permission)> removedGrants = [];
    private readonly List<Guid> temporarilyDisabledUsers = [];
    private readonly List<Guid> createdStatements = [];
    private static int periodSeq;

    public void Dispose()
    {
        try
        {
            if (originalKtoanManagerId.HasValue || originalBgdManagerId.HasValue || removedGrants.Count > 0
                || temporarilyDisabledUsers.Count > 0 || createdStatements.Count > 0)
            {
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
                if (originalKtoanManagerId.HasValue)
                    db.Departments.Where(d => d.Code == "KTOAN").ExecuteUpdate(s => s.SetProperty(d => d.ManagerId, originalKtoanManagerId));
                if (originalBgdManagerId.HasValue)
                    db.Departments.Where(d => d.Code == "BGD").ExecuteUpdate(s => s.SetProperty(d => d.ManagerId, originalBgdManagerId));
                if (temporarilyDisabledUsers.Count > 0)
                    db.UserAccounts.Where(u => temporarilyDisabledUsers.Contains(u.UserId))
                        .ExecuteUpdate(s => s.SetProperty(u => u.Status, DomainUserStatus.Active));
                foreach (var (role, perm) in removedGrants.Distinct())
                {
                    if (!db.Grants.Any(g => g.Role == role && g.PermissionCode == perm))
                        db.Grants.Add(new RolePermission { Role = role, PermissionCode = perm });
                }
                db.SaveChanges();

                if (createdStatements.Count > 0)
                {
                    db.Notifications.Where(n => createdStatements.Contains(n.RecordId)).ExecuteDelete();

                    using var tx = factory.PostgreSql ? db.Database.BeginTransaction() : null;
                    if (factory.PostgreSql)
                        db.Database.ExecuteSqlRaw("SELECT set_config('qtkd.history_import', 'on', true);");
                    var endedAt = DateTime.UtcNow;
                    db.Set<ApprovalRound>()
                        .Where(r => r.StatementId.HasValue && createdStatements.Contains(r.StatementId.Value) && r.Result == ApprovalResult.Running)
                        .ExecuteUpdate(s => s.SetProperty(r => r.Result, ApprovalResult.Rejected).SetProperty(r => r.EndedAt, endedAt));
                    db.Set<PaymentStatement>().Where(p => createdStatements.Contains(p.StatementId) && p.Status != PaymentStatus.Issued)
                        .ExecuteUpdate(s => s.SetProperty(p => p.Status, PaymentStatus.Rejected));
                    tx?.Commit();
                }
            }
        }
        finally
        {
            factory.Dispose();
        }
    }

    private async Task Mutate(Func<QtkdDbContext, Task> work)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        if (!factory.PostgreSql)
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF;");
            await work(db);
            await db.SaveChangesAsync();
            return;
        }
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('qtkd.history_import', 'on', true);");
        await work(db);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task SeedUsersAndGrants(QtkdDbContext db, bool includeSecondBoardPerRole = false)
    {
        var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
        var bgd = await db.Departments.SingleAsync(d => d.Code == "BGD");
        originalKtoanManagerId ??= ktoan.ManagerId;
        originalBgdManagerId ??= bgd.ManagerId;

        // Isolate from any other active BGD users that might already be active in a shared DB
        var existingEligibleBgd = await db.UserAccounts
            .Where(u => u.DepartmentId == bgd.DepartmentId && u.Status == DomainUserStatus.Active && !u.MustChangePassword
                && u.UserId != boardMemberLowId && u.UserId != boardMemberHighId
                && u.UserId != boardChairLowId && u.UserId != boardChairManagerId)
            .Select(u => u.UserId)
            .ToListAsync();
        if (existingEligibleBgd.Count > 0)
        {
            temporarilyDisabledUsers.AddRange(existingEligibleBgd);
            await db.UserAccounts.Where(u => existingEligibleBgd.Contains(u.UserId))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, DomainUserStatus.Disabled));
        }

        var hash = BCrypt.Net.BCrypt.HashPassword(factory.Password, 4);
        foreach (var perm in new[] { "payments.view", "payments.create", "approvals.approve" })
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.Accountant && g.PermissionCode == perm))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.Accountant, PermissionCode = perm });
        foreach (var perm in new[] { "payments.view", "payments.create", "approvals.approve", "approvals.assign" })
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.AccountingManager && g.PermissionCode == perm))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = perm });
        foreach (var role in new[] { DomainUserRole.BoardMember, DomainUserRole.BoardChair })
            foreach (var perm in new[] { "payments.view", "approvals.approve" })
                if (!await db.Grants.AnyAsync(g => g.Role == role && g.PermissionCode == perm))
                    db.Grants.Add(new RolePermission { Role = role, PermissionCode = perm });
        if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.SalesStaff && g.PermissionCode == "payments.view"))
            db.Grants.Add(new RolePermission { Role = DomainUserRole.SalesStaff, PermissionCode = "payments.view" });

        var p = factory.Prefix;
        var users = new List<DomainUser>
        {
            new()
            {
                UserId = nvktCreatorId, Username = $"{p}.nvkt.a", FullName = "NVKT Lập Bảng", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.Accountant, CompanyEmail = $"{p}.nvkt.a@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new()
            {
                UserId = nvktReviewerId, Username = $"{p}.nvkt.b", FullName = "NVKT Duyệt", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.Accountant, CompanyEmail = $"{p}.nvkt.b@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new()
            {
                UserId = kttManagerId, Username = $"{p}.ktt", FullName = "Kế Toán Trưởng", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.AccountingManager, CompanyEmail = $"{p}.ktt@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new()
            {
                UserId = salesViewerId, Username = $"{p}.sales.view", FullName = "NV Kinh Doanh Xem", DepartmentId = factory.SalesDepartment,
                Role = DomainUserRole.SalesStaff, CompanyEmail = $"{p}.sales.view@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new()
            {
                UserId = boardMemberLowId, Username = $"{p}.pgd.1", FullName = "Phó Giám Đốc 1", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardMember, CompanyEmail = $"{p}.pgd.1@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new()
            {
                UserId = boardChairManagerId, Username = $"{p}.tgd.mgr", FullName = "Tổng Giám Đốc Trưởng Phòng", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardChair, CompanyEmail = $"{p}.tgd.mgr@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
        };

        if (includeSecondBoardPerRole)
        {
            users.Add(new DomainUser
            {
                UserId = boardMemberHighId, Username = $"{p}.pgd.2", FullName = "Phó Giám Đốc 2", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardMember, CompanyEmail = $"{p}.pgd.2@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            });
            users.Add(new DomainUser
            {
                UserId = boardChairLowId, Username = $"{p}.tgd.other", FullName = "Tổng Giám Đốc Khác", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardChair, CompanyEmail = $"{p}.tgd.other@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            });
        }

        db.UserAccounts.AddRange(users);
        await db.SaveChangesAsync();
        ktoan.ManagerId = kttManagerId;
        bgd.ManagerId = boardChairManagerId;
    }

    private async Task<(Guid StatementId, Guid ContractId, string Code)> SeedIsolatedReconciledStatement(
        QtkdDbContext db,
        string tag,
        Guid creatorId,
        DomainUserRole createdByRole,
        decimal contractValue)
    {
        var uniq = $"{factory.Prefix[^6..]}-{tag}-{Random.Shared.Next(100, 999)}";
        var code = $"BTT-2026-{Random.Shared.Next(100000, 999999)}";
        var seq = Interlocked.Increment(ref periodSeq);
        var billingPeriod = $"{2040 + (seq / 12):D4}-{(seq % 12) + 1:D2}";
        var statementId = Guid.NewGuid();
        createdStatements.Add(statementId);

        var customerId = Guid.NewGuid();
        var contractId = Guid.NewGuid();
        var contractItemId = Guid.NewGuid();
        var priceListId = Guid.NewGuid();
        var priceLineId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var periodId = Guid.NewGuid();
        var volumeLineId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var rawNow = DateTime.UtcNow;
        var now = new DateTime(rawNow.Ticks - (rawNow.Ticks % 10), DateTimeKind.Utc);
        var area = await db.Areas.AsNoTracking().FirstAsync();
        var lineAreaId = area.AreaId;
        var seedActorId = await db.UserAccounts.AsNoTracking()
            .Where(u => !u.Username.StartsWith("test."))
            .OrderBy(u => u.UserId)
            .Select(u => u.UserId)
            .FirstAsync();
        const decimal unitPrice = 100_000m;
        const decimal taxRate = 8m;

        db.Set<Customer>().Add(new Customer
        {
            CustomerId = customerId, CustomerCode = $"KH-{uniq}", CustomerName = $"Khách hàng {uniq}",
            TaxCode = $"031{Random.Shared.Next(1000000, 9999999)}", Address = "TP.HCM", LegalRepresentative = "Đại diện",
            Email = $"kh.{uniq}@example.invalid",
            ServiceGroups = [],
            AccountManagerId = seedActorId, CreatedBy = seedActorId,
            Version = 1, FlowRevision = 1
        });
        db.Contracts.Add(new Contract
        {
            ContractId = contractId, ContractCode = $"HD-{uniq}", CustomerId = customerId,
            Title = $"Hợp đồng {uniq}", ContractType = "Dịch vụ logistics",
            PaymentTerms = "Thanh toán trong 30 ngày", Content = "Nội dung hợp đồng kiểm thử tuyến duyệt",
            SourceMode = "blank",
            OwnerId = seedActorId, OwningDepartmentId = factory.SalesDepartment,
            StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2099, 12, 31),
            ContractValue = contractValue,
            Status = ContractStatus.Active, DocumentType = ContractDocumentType.Contract,
            CustomerSnapshot = "{}", Version = 1, CreatedAt = now, UpdatedAt = now
        });
        db.Services.Add(new Service { ServiceId = serviceId, ServiceCode = $"DV-{uniq}", ServiceName = $"Dịch vụ {uniq}", Unit = "Tấn" });
        db.Set<ContractItem>().Add(new ContractItem
        {
            ItemId = contractItemId, ContractId = contractId, ServiceId = serviceId, AreaId = lineAreaId,
            AreaNameSnapshot = area.AreaName
        });
        db.Set<PriceList>().Add(new PriceList
        {
            PriceListId = priceListId, ContractId = contractId, PriceListCode = $"BG-{uniq}", VersionNo = 1, Version = 1,
            EffectiveFrom = new DateOnly(2026, 1, 1), EffectiveTo = new DateOnly(2099, 12, 31),
            AppliedFrom = new DateOnly(2026, 1, 1), AppliedTo = new DateOnly(2099, 12, 31),
            ApprovedAt = now, AppliedAt = now,
            Status = PriceListStatus.Effective,
            CreatedBy = seedActorId, OwnerId = seedActorId, CreatedAt = now, UpdatedAt = now
        });
        db.Set<PriceListLine>().Add(new PriceListLine
        {
            LineId = priceLineId, PriceListId = priceListId, ContractItemId = contractItemId, ContractId = contractId,
            ServiceId = serviceId, AreaId = lineAreaId,
            Unit = "Tấn", UnitPrice = unitPrice, TaxRate = taxRate,
            IsOpen = false, AppliedFrom = new DateOnly(2026, 1, 1), AppliedTo = new DateOnly(2099, 12, 31)
        });
        await db.SaveChangesAsync();

        var period = new VolumePeriod
        {
            VolumePeriodId = periodId, ContractId = contractId, BillingPeriod = billingPeriod,
            Status = VolumeStatus.Confirmed, Revision = 1, SubmittedRevision = 1,
            SubmittedBy = seedActorId, SubmittedAt = now
        };
        db.Set<VolumePeriod>().Add(period);
        db.Set<VolumeLine>().Add(new VolumeLine
        {
            VolumeLineId = volumeLineId, VolumePeriodId = periodId, ServiceId = serviceId, AreaId = lineAreaId,
            PublicCode = $"VL-{uniq}", RecordCode = $"REC-{uniq}", Unit = "Tấn", Quantity = 10m,
            ConfirmationStatus = "Confirmed", RecordedBy = seedActorId, RecordedAt = now,
            ConfirmedBy = seedActorId, ConfirmedAt = now, PerformedAt = now,
            SourceKind = "Document", SourceKey = $"SRC-{uniq}", Version = 1,
            AreaCodeSnapshot = area.AreaCode, AreaNameSnapshot = area.AreaName
        });
        db.Set<Attachment>().Add(new Attachment
        {
            AttachmentId = attachmentId, RecordType = DocumentRecordType.VolumeLine, VolumeLineId = volumeLineId,
            FileName = $"ev-{uniq}.pdf", FilePath = $"test/{uniq}.pdf", ContentType = "application/pdf",
            FileSize = 64, UploadedBy = seedActorId, UploadedAt = now
        });
        db.Set<VolumeLineVersion>().Add(new VolumeLineVersion
        {
            VolumeLineId = volumeLineId, Version = 1, AfterData = "{}",
            AttachmentId = attachmentId, ChangedBy = seedActorId, ChangedAt = now
        });
        await db.SaveChangesAsync();

        period.Status = VolumeStatus.Locked;
        period.LockedBy = seedActorId;
        period.LockedAt = now;
        period.Revision = 1;
        db.Set<VolumePeriodVersion>().Add(new VolumePeriodVersion
        {
            VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = periodId, Revision = 1,
            LockedBy = seedActorId, LockedAt = now, Snapshot = "{}"
        });
        await db.SaveChangesAsync();

        const decimal subtotal = 1_000_000m;
        const decimal tax = 80_000m;
        db.Set<PaymentStatement>().Add(new PaymentStatement
        {
            StatementId = statementId, Code = code, ContractId = contractId, PriceListId = priceListId,
            VolumePeriodId = periodId, BillingPeriod = billingPeriod, VolumeRevision = 1,
            CustomerNameSnapshot = $"Khách hàng {uniq}", TaxCodeSnapshot = "0315550123",
            AddressSnapshot = "TP.HCM", RepresentativeSnapshot = "Đại diện",
            Subtotal = subtotal, TaxAmount = tax, TotalAmount = subtotal + tax,
            Status = PaymentStatus.Reconciled, CreatedBy = creatorId, CreatedByRole = createdByRole,
            CreatedAt = now, Version = 1
        });
        db.Set<PaymentStatementLine>().Add(new PaymentStatementLine
        {
            LineId = Guid.NewGuid(), StatementId = statementId, VolumeLineId = volumeLineId,
            PriceListLineId = priceLineId, Quantity = 10m, UnitPrice = unitPrice, Amount = subtotal
        });
        db.Set<Reconciliation>().Add(new Reconciliation
        {
            ReconciliationId = Guid.NewGuid(), StatementId = statementId,
            VolumeStatus = "Confirmed", VolumeRevision = 1,
            VolumeConfirmedAt = now, VolumeConfirmedBy = seedActorId,
            PriceConfirmedAt = now, SentToCustomerAt = now,
            CustomerResult = CustomerResult.Agreed, ReconciledBy = creatorId, CompletedAt = now
        });

        return (statementId, contractId, code);
    }

    private async Task<HttpClient> Login(string suffix)
    {
        var client = await factory.Client();
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            identifier = $"{factory.Prefix}.{suffix}",
            password = factory.Password
        });
        if (res.StatusCode != HttpStatusCode.OK)
            Assert.Fail($"Login failed for {suffix}: {res.StatusCode} {await res.Content.ReadAsStringAsync()}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    private static HttpRequestMessage SubmitMessage(string code, int baseVersion, string? note, string idempotencyKey, string? expectedRouteKey = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/submit")
        {
            Content = expectedRouteKey is null
                ? JsonContent.Create(new { baseVersion, note })
                : JsonContent.Create(new { baseVersion, note, expectedRouteKey })
        };
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        return req;
    }

    private const string Canvas = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a4u8AAAAASUVORK5CYII=";

    private static HttpRequestMessage DecideMessage(string code, Guid roundId, Guid stepId, int baseVersion, string action,
        string comment, string? revisionDetail, string idempotencyKey, string? signatureCanvas = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/decisions")
        {
            Content = JsonContent.Create(new { roundId, stepId, baseVersion, action, comment, revisionDetail, signatureCanvas })
        };
        req.Headers.Add("Idempotency-Key", idempotencyKey);
        return req;
    }

    [PostgreSqlFact]
    public async Task Chief_accountant_routes_enforce_under_and_at_2B_threshold_concurrent_deputy_transition_and_chair_rollback()
    {
        using var init = await factory.Client();
        Guid stmtLowId = Guid.Empty, stmtAt2BId = Guid.Empty;
        string codeLow = "", codeAt2B = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (stmtLowId, _, codeLow) = await SeedIsolatedReconciledStatement(db, "k1", kttManagerId, DomainUserRole.AccountingManager, 1_999_999_999m);
            (stmtAt2BId, _, codeAt2B) = await SeedIsolatedReconciledStatement(db, "k2", kttManagerId, DomainUserRole.AccountingManager, 2_000_000_000m);
        });

        using var ktt = await Login("ktt");
        using var nvkt = await Login("nvkt.a");
        using var pgd = await Login("pgd.1");
        using var pgd2 = await Login("pgd.1");
        using var tgd = await Login("tgd.mgr");

        // Non-creator calling submit-preview gets 403 and no leaked route data
        Assert.Equal(HttpStatusCode.Forbidden, (await nvkt.GetAsync($"/api/v1/payments/{codeLow}/submit-preview")).StatusCode);

        // 1. 1,999,999,999 VND (< 2B) -> 1-step DEPUTY_SIGN -> BoardMember signs directly
        var previewLow = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{codeLow}/submit-preview");
        Assert.True(previewLow.GetProperty("canSubmit").GetBoolean());
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputySign, previewLow.GetProperty("routeKey").GetString());
        Assert.Equal("one-step", previewLow.GetProperty("routeType").GetString());
        Assert.Equal("BoardMember", previewLow.GetProperty("targetBoardRole").GetString());
        var lowStepPreview = Assert.Single(previewLow.GetProperty("steps").EnumerateArray());
        Assert.True(lowStepPreview.GetProperty("requiresSignature").GetBoolean());

        using var subLowRes = await ktt.SendAsync(SubmitMessage(codeLow, 1, "KTT trình < 2 tỷ", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyDeputySign));
        Assert.Equal(HttpStatusCode.OK, subLowRes.StatusCode);
        var round1Id = (await subLowRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roundId").GetGuid();

        Guid step1Id;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var onlyStep = Assert.Single(await db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == round1Id).ToListAsync());
            step1Id = onlyStep.StepId;
            Assert.Equal(PaymentApprovalRoute.DeputySignStepName, onlyStep.StepName);
            Assert.Equal(ApprovalStepStatus.Pending, onlyStep.StepStatus);
            Assert.Equal(boardMemberLowId, onlyStep.AssigneeId);
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == boardMemberLowId && n.RecordId == stmtLowId));
            Assert.False(await db.Notifications.AnyAsync(n => n.RecipientId == kttManagerId && n.RecordId == stmtLowId));
        }

        // Inbox shows StepDepartment = BGD & RequiresSignature = true even though StepOrder == 1
        var pgdInbox = await pgd.GetFromJsonAsync<JsonElement>("/api/v1/payments/approvals/inbox?done=false");
        var inboxRow = Assert.Single(pgdInbox.GetProperty("items").EnumerateArray(), x => x.GetProperty("code").GetString() == codeLow);
        Assert.Equal(1, inboxRow.GetProperty("stepOrder").GetInt32());
        Assert.Equal("BGD", inboxRow.GetProperty("stepDepartment").GetString());
        Assert.True(inboxRow.GetProperty("requiresSignature").GetBoolean());

        // TGD (wrong Board user) gets 403
        using var wrongBoardRes = await tgd.SendAsync(DecideMessage(codeLow, round1Id, step1Id, 1, "approve", "Duyệt nhầm", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Forbidden, wrongBoardRes.StatusCode);

        // PGD returns for revision -> back to KTT -> KTT resubmits Round 2 -> still 1-step route -> PGD signs to Approved
        using var revRes = await pgd.SendAsync(DecideMessage(codeLow, round1Id, step1Id, 1, "revision", "Cần bổ sung thuyết minh", "Bổ sung căn cứ đơn giá", Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.OK, revRes.StatusCode);

        await Mutate(async db =>
        {
            var stmt = await db.Set<PaymentStatement>().SingleAsync(p => p.StatementId == stmtLowId);
            stmt.Status = PaymentStatus.Reconciled;
            stmt.Version = 2;
        });

        using var subLowR2Res = await ktt.SendAsync(SubmitMessage(codeLow, 2, "KTT trình lại lượt 2", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyDeputySign));
        Assert.Equal(HttpStatusCode.OK, subLowR2Res.StatusCode);
        var subLowR2Body = await subLowR2Res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, subLowR2Body.GetProperty("roundNo").GetInt32());
        var round2Id = subLowR2Body.GetProperty("roundId").GetGuid();

        Guid r2StepId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var onlyR2 = Assert.Single(await db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == round2Id).ToListAsync());
            r2StepId = onlyR2.StepId;
            Assert.Equal(boardMemberLowId, onlyR2.AssigneeId);
        }

        HttpRequestMessage OpenSigning()
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{codeLow}/sign-approval")
            {
                Content = JsonContent.Create(new { roundId = round2Id, stepId = r2StepId, baseVersion = 2, comment = "PGĐ ký duyệt" })
            };
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            return request;
        }
        using var allowedForm = await pgd.SendAsync(OpenSigning());
        Assert.Equal(HttpStatusCode.OK, allowedForm.StatusCode);
        var signPath = (await allowedForm.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString()!;
        using var leakedPage = await init.GetAsync(signPath);
        Assert.Equal(HttpStatusCode.Unauthorized, leakedPage.StatusCode);
        using var otherSessionPage = await tgd.GetAsync(signPath);
        Assert.Equal(HttpStatusCode.Unauthorized, otherSessionPage.StatusCode);
        using var signingPage = await pgd.GetAsync(signPath);
        Assert.Equal(HttpStatusCode.OK, signingPage.StatusCode);
        var signingHtml = await signingPage.Content.ReadAsStringAsync();
        Assert.Contains("<canvas", signingHtml);
        Assert.Contains(codeLow, signingHtml);
        Assert.Contains("Tổng tiền thanh toán", signingHtml);
        Assert.DoesNotContain("postMessage", signingHtml);
        using var wrongForm = await tgd.SendAsync(OpenSigning());
        Assert.Equal(HttpStatusCode.Conflict, wrongForm.StatusCode);

        using var unsignedDecision = await pgd.SendAsync(DecideMessage(codeLow, round2Id, r2StepId, 2,
            "approve", "PGĐ duyệt chưa ký", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, unsignedDecision.StatusCode);
        Assert.Equal("PAYMENT_BOARD_SIGNATURE_REQUIRED",
            (await unsignedDecision.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        HttpRequestMessage CompanySign(string canvas)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, signPath + "/sign")
            {
                Content = JsonContent.Create(new { canvas })
            };
            request.Headers.Add("X-QTKD-Signing", "1");
            return request;
        }
        using var leakedSign = await init.SendAsync(CompanySign(Canvas));
        Assert.Equal(HttpStatusCode.Unauthorized, leakedSign.StatusCode);
        using var otherSessionSign = await tgd.SendAsync(CompanySign(Canvas));
        Assert.Equal(HttpStatusCode.Unauthorized, otherSessionSign.StatusCode);
        using var invalidCanvas = await pgd.SendAsync(CompanySign("invalid"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidCanvas.StatusCode);
        using var approveLowRes = await pgd.SendAsync(CompanySign(Canvas));
        Assert.Equal(HttpStatusCode.OK, approveLowRes.StatusCode);
        Assert.Equal("Approved", (await approveLowRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());

        Guid approvalSessionId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var companySession = await db.Set<SigningSession>().SingleAsync(session => session.StatementId == stmtLowId);
            approvalSessionId = companySession.SigningSessionId;
            Assert.Equal(SigningStatus.PendingSend, companySession.Status);
            Assert.NotNull(companySession.CompanySignedAt);
            var evidence = await db.Set<SigningEvidence>().SingleAsync(e => e.SigningSessionId == approvalSessionId);
            Assert.Equal(Canvas, evidence.CompanyCanvas);
            Assert.Null(evidence.CustomerCanvas);
        }

        using var send = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{stmtLowId}/signing")
        {
            Content = JsonContent.Create(new { customerName = "Đại diện khách hàng", customerEmail = "board-approval@example.invalid" })
        };
        send.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var sent = await ktt.SendAsync(send);
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        var signing = (await sent.Content.ReadFromJsonAsync<PaymentSigningStatus>())!;
        Assert.NotNull(signing.CompanySignedAt);
        Assert.Equal(approvalSessionId, signing.Id);
        string invitationPath;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var evidence = await db.Set<SigningEvidence>().SingleAsync(e => e.SigningSessionId == signing.Id);
            Assert.Equal(Canvas, evidence.CompanyCanvas);
            var invite = await db.Set<MailOutbox>().SingleAsync(m => m.SigningSessionId == signing.Id);
            Assert.Equal("Pending", invite.State);
            Assert.Equal("board-approval@example.invalid", invite.Recipient);
            invitationPath = "/" + PaymentPublicLinks.CustomerPath(signing.Id, invite.Body);
            var service = scope.ServiceProvider.GetRequiredService<PaymentSigningService>();
            var hasSigningLink = false;
            await service.Deliver(signing.Id, (_, subject, _, html, _) =>
            {
                hasSigningLink = subject.Contains(codeLow) && html.Contains("https://localhost:7156" + invitationPath);
                return Task.CompletedTask;
            }, default);
            Assert.True(hasSigningLink);
            Assert.Equal("Sent", invite.State);
        }

        using var customerReview = await init.GetAsync(invitationPath);
        Assert.Equal(HttpStatusCode.OK, customerReview.StatusCode);
        Assert.Contains(Canvas, await customerReview.Content.ReadAsStringAsync());
        using var customerSign = new HttpRequestMessage(HttpMethod.Post, invitationPath + "/sign")
        {
            Content = JsonContent.Create(new { canvas = Canvas })
        };
        customerSign.Headers.Add("X-QTKD-Signing", "1");
        using var customerSigned = await init.SendAsync(customerSign);
        Assert.Equal(HttpStatusCode.OK, customerSigned.StatusCode);
        Assert.Equal("Succeeded", (await customerSigned.Content.ReadFromJsonAsync<PaymentSigningStatus>())!.Status);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var evidence = await db.Set<SigningEvidence>().AsNoTracking().SingleAsync(e => e.SigningSessionId == signing.Id);
            Assert.Equal(Canvas, evidence.CustomerCanvas);
            Assert.Equal(Canvas, evidence.CompanyCanvas);
        }
        using var signedDownload = await ktt.GetAsync($"/api/v1/payments/{codeLow}/signed-file?download=true");
        Assert.Equal(HttpStatusCode.OK, signedDownload.StatusCode);
        Assert.Equal("application/pdf", signedDownload.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", signedDownload.Content.Headers.ContentDisposition!.DispositionType);
        Assert.EndsWith(".pdf", signedDownload.Content.Headers.ContentDisposition.FileNameStar ?? signedDownload.Content.Headers.ContentDisposition.FileName!.Trim('"'));
        var signedPdf = await signedDownload.Content.ReadAsByteArrayAsync();
        Assert.True(signedPdf.AsSpan().StartsWith("%PDF-"u8));



        var issuePreview = (await ktt.GetFromJsonAsync<PaymentIssuePreview>($"/api/v1/payments/{codeLow}/issue-preview"))!;
        Assert.True(issuePreview.CanIssue, string.Join(", ", issuePreview.Blockers.Select(blocker => blocker.Code)));
        Assert.True(issuePreview.MatchesApprovedVersion);
        using var issue = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{codeLow}/issue")
        {
            Content = JsonContent.Create(new PaymentIssueRequest(issuePreview.Version, signing.Id, issuePreview.SignedFileId, issuePreview.SignedFileSha256))
        };
        issue.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var issued = await ktt.SendAsync(issue);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.Equal("Issued", (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());

        using var issuedDownload = await ktt.GetAsync($"/api/v1/payments/{codeLow}/signed-file?download=true");
        Assert.Equal(HttpStatusCode.OK, issuedDownload.StatusCode);
        Assert.Equal("application/pdf", issuedDownload.Content.Headers.ContentType!.MediaType);
        Assert.Equal(signedPdf, await issuedDownload.Content.ReadAsByteArrayAsync());

        // 2. Exact 2,000,000,000 VND (>= 2B) -> 2-step DEPUTY_CHAIR_SIGN (Deputy reviews -> Chair signs)
        var previewAt2B = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{codeAt2B}/submit-preview");
        Assert.Equal(PaymentApprovalRoute.RouteKeyDeputyChairSign, previewAt2B.GetProperty("routeKey").GetString());
        Assert.Equal("two-step", previewAt2B.GetProperty("routeType").GetString());
        var at2BPreviewSteps = previewAt2B.GetProperty("steps").EnumerateArray().ToArray();
        Assert.Equal(2, at2BPreviewSteps.Length);
        Assert.False(at2BPreviewSteps[0].GetProperty("requiresSignature").GetBoolean());
        Assert.True(at2BPreviewSteps[1].GetProperty("requiresSignature").GetBoolean());

        using var subHighRes = await ktt.SendAsync(SubmitMessage(codeAt2B, 1, "KTT trình đúng 2 tỷ", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyDeputyChairSign));
        Assert.Equal(HttpStatusCode.OK, subHighRes.StatusCode);
        var highRoundId = (await subHighRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roundId").GetGuid();

        Guid highStep1Id, highStep2Id;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var hSteps = await db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == highRoundId).OrderBy(s => s.StepOrder).ToListAsync();
            Assert.Equal(2, hSteps.Count);
            highStep1Id = hSteps[0].StepId;
            highStep2Id = hSteps[1].StepId;
            Assert.Equal(PaymentApprovalRoute.DeputyReviewStepName, hSteps[0].StepName);
            Assert.Equal(boardMemberLowId, hSteps[0].AssigneeId);
            Assert.Equal(PaymentApprovalRoute.ChairSignStepName, hSteps[1].StepName);
            Assert.Null(hSteps[1].AssigneeId);
        }

        // Chair trying to decide before Deputy -> 409 STEP_OUT_OF_ORDER; trying Step 1 -> 403 NOT_ASSIGNEE
        using var chairEarly = await tgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep2Id, 1, "approve", "TGĐ duyệt sớm", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, chairEarly.StatusCode);
        using var chairStep1 = await tgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep1Id, 1, "approve", "TGĐ duyệt thay PGĐ", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Forbidden, chairStep1.StatusCode);

        // Revoke BoardChair approvals.approve -> Deputy approve MUST fail 409 NO_BOARD_APPROVER and roll back completely!
        await Mutate(async db =>
        {
            removedGrants.Add((DomainUserRole.BoardChair, "approvals.approve"));
            await db.Grants.Where(g => g.Role == DomainUserRole.BoardChair && g.PermissionCode == "approvals.approve").ExecuteDeleteAsync();
        });
        using var noChairRes = await pgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep1Id, 1, "approve", "PGĐ duyệt khi thiếu TGĐ", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, noChairRes.StatusCode);
        Assert.Equal("NO_BOARD_APPROVER", (await noChairRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var s1 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == highStep1Id);
            var s2 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == highStep2Id);
            Assert.Equal(ApprovalStepStatus.Pending, s1.StepStatus);
            Assert.Equal(ApprovalStepStatus.NotStarted, s2.StepStatus);
            Assert.False(await db.Notifications.AnyAsync(n => n.RecipientId == boardChairManagerId && n.RecordId == stmtAt2BId));
        }

        // Restore BoardChair grant -> TWO concurrent Deputy approve requests -> exactly 1 OK + 1 Conflict, 1 transition to Chair, stays Submitted!
        await Mutate(async db =>
        {
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.BoardChair && g.PermissionCode == "approvals.approve"))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.BoardChair, PermissionCode = "approvals.approve" });
        });
        var depTasks = await Task.WhenAll(
            pgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep1Id, 1, "approve", "PGĐ duyệt đồng thời 1", null, Guid.NewGuid().ToString())),
            pgd2.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep1Id, 1, "approve", "PGĐ duyệt đồng thời 2", null, Guid.NewGuid().ToString())));
        var depStatuses = depTasks.Select(r => r.StatusCode).ToArray();
        Assert.Single(depStatuses, s => s == HttpStatusCode.OK);
        Assert.Single(depStatuses, s => s == HttpStatusCode.Conflict);
        var depWinner = depTasks.Single(r => r.StatusCode == HttpStatusCode.OK);
        var depWinnerBody = await depWinner.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("step-approved", depWinnerBody.GetProperty("result").GetString());
        Assert.Equal("Submitted", depWinnerBody.GetProperty("statement").GetProperty("status").GetString());
        foreach (var r in depTasks) r.Dispose();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var s2 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == highStep2Id);
            Assert.Equal(ApprovalStepStatus.Pending, s2.StepStatus);
            Assert.Equal(boardChairManagerId, s2.AssigneeId);
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.RecipientId == boardChairManagerId && n.RecordId == stmtAt2BId));
        }

        // Deputy CANNOT sign Step 2 (>= 2B) -> 403
        using var depTrySign = await pgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep2Id, 1, "approve", "PGĐ ký thay TGĐ", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Forbidden, depTrySign.StatusCode);

        // A failed evidence write rolls back the final decision and its receipt, so a redrawn retry can succeed.
        var chairKey = Guid.NewGuid().ToString();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            await db.Database.ExecuteSqlRawAsync($$"""
                CREATE FUNCTION qtkd.test_payment_signing_failure() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW.snapshot ->> 'PaymentId' = '{{stmtAt2BId:D}}' THEN
                        RAISE EXCEPTION 'Simulated signing evidence storage failure';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER test_payment_signing_failure BEFORE INSERT ON qtkd.signing_evidence
                FOR EACH ROW EXECUTE FUNCTION qtkd.test_payment_signing_failure();
                """);
        }
        try
        {
            using var failedSign = await tgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep2Id, 1,
                "approve", "TGĐ ký duyệt", null, chairKey, Canvas[..^4] + "AAAA"));
            Assert.Equal(HttpStatusCode.InternalServerError, failedSign.StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.Equal(PaymentStatus.Submitted, (await db.Set<PaymentStatement>().SingleAsync(p => p.StatementId == stmtAt2BId)).Status);
            Assert.Null((await db.Set<ApprovalStep>().SingleAsync(step => step.StepId == highStep2Id)).Decision);
            Assert.False(await db.Set<SigningSession>().AnyAsync(session => session.StatementId == stmtAt2BId));
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER test_payment_signing_failure ON qtkd.signing_evidence;
                DROP FUNCTION qtkd.test_payment_signing_failure();
                """);
        }

        // The same request key with a redrawn signature succeeds after rollback.
        using var chairSignRes = await tgd.SendAsync(DecideMessage(codeAt2B, highRoundId, highStep2Id, 1, "approve", "TGĐ ký duyệt", null, chairKey, Canvas));
        Assert.Equal(HttpStatusCode.OK, chairSignRes.StatusCode);
        Assert.Equal("Approved", (await chairSignRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());
        await CompleteCustomerSigningAndIssue(ktt, init, stmtAt2BId, codeAt2B, boardChairManagerId);
    }

    private async Task CompleteCustomerSigningAndIssue(HttpClient accountant, HttpClient customer,
        Guid statementId, string code, Guid companySignerId)
    {
        Guid sessionId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var companySession = await db.Set<SigningSession>().SingleAsync(session => session.StatementId == statementId);
            sessionId = companySession.SigningSessionId;
            Assert.Equal(companySignerId, companySession.CompanySignerId);
            Assert.Equal(SigningStatus.PendingSend, companySession.Status);
            Assert.NotNull(companySession.CompanySignedAt);
            Assert.Null(companySession.CustomerSignedAt);
            Assert.False(await db.Database.SqlQueryRaw<bool>(
                "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='qtkd' AND table_name='approval_step' AND column_name='company_signature_canvas') AS \"Value\"")
                .SingleAsync());
        }

        var invitationKey = Guid.NewGuid().ToString();
        HttpRequestMessage Invitation(string name = "Người ký khách hàng")
        {
            var message = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{statementId}/signing")
            {
                Content = JsonContent.Create(new { customerName = name, customerEmail = "customer@example.invalid", customerTitle = "Giám đốc" })
            };
            message.Headers.Add("Idempotency-Key", invitationKey);
            return message;
        }
        using var sent = await accountant.SendAsync(Invitation());
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode);
        Assert.Equal(sessionId, (await sent.Content.ReadFromJsonAsync<PaymentSigningStatus>())!.Id);
        using var replayed = await accountant.SendAsync(Invitation());
        Assert.Equal(HttpStatusCode.OK, replayed.StatusCode);
        Assert.Equal(sessionId, (await replayed.Content.ReadFromJsonAsync<PaymentSigningStatus>())!.Id);
        using var mismatched = await accountant.SendAsync(Invitation("Người khác"));
        Assert.Equal(HttpStatusCode.Conflict, mismatched.StatusCode);

        string path;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.Single(await db.Set<SigningSession>().Where(session => session.StatementId == statementId).ToListAsync());
            var mail = await db.Set<MailOutbox>().SingleAsync(m => m.SigningSessionId == sessionId);
            path = "/" + PaymentPublicLinks.CustomerPath(sessionId, mail.Body);
            await scope.ServiceProvider.GetRequiredService<PaymentSigningService>()
                .Deliver(sessionId, (_, _, _, _, _) => Task.CompletedTask, default);
        }
        using var review = await customer.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        Assert.Contains(Canvas, await review.Content.ReadAsStringAsync());
        HttpRequestMessage CustomerSign()
        {
            var message = new HttpRequestMessage(HttpMethod.Post, path + "/sign")
            {
                Content = JsonContent.Create(new { canvas = Canvas })
            };
            message.Headers.Add("X-QTKD-Signing", "1");
            return message;
        }
        using var signed = await customer.SendAsync(CustomerSign());
        Assert.Equal(HttpStatusCode.OK, signed.StatusCode);
        Assert.Equal("Succeeded", (await signed.Content.ReadFromJsonAsync<PaymentSigningStatus>())!.Status);
        using var signedAgain = await customer.SendAsync(CustomerSign());
        Assert.Equal(HttpStatusCode.OK, signedAgain.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var evidence = await db.Set<SigningEvidence>().SingleAsync(e => e.SigningSessionId == sessionId);
            Assert.Equal(Canvas, evidence.CompanyCanvas);
            Assert.Equal(Canvas, evidence.CustomerCanvas);
            Assert.Equal(PaymentStatus.Signed, (await db.Set<PaymentStatement>().SingleAsync(p => p.StatementId == statementId)).Status);
        }
        using var download = await accountant.GetAsync($"/api/v1/payments/{code}/signed-file?download=true");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        var pdf = await download.Content.ReadAsByteArrayAsync();
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));


        var preview = (await accountant.GetFromJsonAsync<PaymentIssuePreview>($"/api/v1/payments/{code}/issue-preview"))!;
        Assert.True(preview.CanIssue, string.Join(", ", preview.Blockers.Select(b => b.Code)));
        using var issue = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/issue")
        {
            Content = JsonContent.Create(new PaymentIssueRequest(preview.Version, sessionId, preview.SignedFileId, preview.SignedFileSha256))
        };
        issue.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var issued = await accountant.SendAsync(issue);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.Equal("Issued", (await issued.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());
        using var finalDownload = await accountant.GetAsync($"/api/v1/payments/{code}/signed-file?download=true");
        Assert.Equal(HttpStatusCode.OK, finalDownload.StatusCode);
        Assert.Equal(pdf, await finalDownload.Content.ReadAsByteArrayAsync());
        Assert.EndsWith(".pdf", finalDownload.Content.Headers.ContentDisposition!.FileNameStar);
    }

    [PostgreSqlFact]
    public async Task Accountant_two_and_three_step_routes_enforce_route_drift_snapshot_immutability_and_redaction()
    {
        using var init = await factory.Client();
        Guid stmtId = Guid.Empty, contractId = Guid.Empty, stmt3Id = Guid.Empty;
        string code = "", code3 = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (stmtId, contractId, code) = await SeedIsolatedReconciledStatement(db, "snap", nvktCreatorId, DomainUserRole.Accountant, 1_999_999_999m);
            (stmt3Id, _, code3) = await SeedIsolatedReconciledStatement(db, "3stp", nvktCreatorId, DomainUserRole.Accountant, 2_000_000_001m);
        });

        using var nvktA = await Login("nvkt.a");
        using var nvktB = await Login("nvkt.b");
        using var ktt = await Login("ktt");
        using var pgd = await Login("pgd.1");
        using var tgd = await Login("tgd.mgr");
        using var sales = await Login("sales.view");

        // 1. Preview at 1,999,999,999 -> ACCOUNTING_DEPUTY_SIGN; stale expectedRouteKey -> 409 ROUTE_CHANGED
        var preview = await nvktA.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{code}/submit-preview");
        Assert.Equal(PaymentApprovalRoute.RouteKeyAccountingDeputySign, preview.GetProperty("routeKey").GetString());
        using var staleRes = await nvktA.SendAsync(SubmitMessage(code, 1, "Sai tuyến dự kiến", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyAccountingDeputyChairSign));
        Assert.Equal(HttpStatusCode.Conflict, staleRes.StatusCode);
        Assert.Equal("ROUTE_CHANGED", (await staleRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // Submit while contract value = 1,999,999,999 with matching expectedRouteKey
        using var subRes = await nvktA.SendAsync(SubmitMessage(code, 1, "NVKT trình < 2 tỷ", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyAccountingDeputySign));
        Assert.Equal(HttpStatusCode.OK, subRes.StatusCode);
        var roundId = (await subRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roundId").GetGuid();

        // Non-accounting/non-board viewer calling GET detail must NOT see contractValue in approval snapshot, while Accountant still sees it
        var salesDetail = await sales.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{code}");
        var salesSnap = salesDetail.GetProperty("approval").GetProperty("rounds")[0].GetProperty("snapshot");
        Assert.False(salesSnap.TryGetProperty("contractValue", out _));
        Assert.False(salesSnap.GetProperty("workflow").TryGetProperty("contractValue", out _));
        var nvktDetail = await nvktA.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{code}");
        var nvktSnap = nvktDetail.GetProperty("approval").GetProperty("rounds")[0].GetProperty("snapshot");
        Assert.Equal(1_999_999_999m, nvktSnap.GetProperty("contractValue").GetDecimal());

        Guid step1Id, step2Id;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var steps = await db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == roundId).OrderBy(s => s.StepOrder).ToListAsync();
            Assert.Equal(2, steps.Count);
            step1Id = steps[0].StepId;
            step2Id = steps[1].StepId;
        }

        // KTT assigns Step 1 to NVKT B
        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{stmtId}/assignments",
            new AssignPayment(roundId, step1Id, nvktReviewerId, false))).StatusCode);

        // Mutate ContractValue to 2.5B AFTER submission (via RevisionRequested to satisfy guard_contract_content trigger)
        await Mutate(async db =>
        {
            await db.Contracts.Where(c => c.ContractId == contractId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, ContractStatus.RevisionRequested));
            await db.Contracts.Where(c => c.ContractId == contractId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ContractValue, 2_500_000_000m));
            await db.Contracts.Where(c => c.ContractId == contractId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, ContractStatus.Active));
        });

        // Revoke BoardMember approvals.approve -> Step 1 approve must fail 409 NO_BOARD_APPROVER and roll back completely!
        await Mutate(async db =>
        {
            removedGrants.Add((DomainUserRole.BoardMember, "approvals.approve"));
            await db.Grants.Where(g => g.Role == DomainUserRole.BoardMember && g.PermissionCode == "approvals.approve").ExecuteDeleteAsync();
        });
        using var d1FailRes = await nvktB.SendAsync(DecideMessage(code, roundId, step1Id, 1, "approve", "Thiếu BGD", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, d1FailRes.StatusCode);
        Assert.Equal("NO_BOARD_APPROVER", (await d1FailRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var s1 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == step1Id);
            var s2 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == step2Id);
            Assert.Equal(ApprovalStepStatus.Pending, s1.StepStatus);
            Assert.Equal(ApprovalStepStatus.NotStarted, s2.StepStatus);
            Assert.False(await db.Notifications.AnyAsync(n => n.RecipientId == boardMemberLowId && n.RecordId == stmtId));
        }

        // Restore BoardMember grant and retry Step 1 approve -> MUST STILL go to BoardMember (snapshot v3), NOT BoardChair!
        await Mutate(async db =>
        {
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.BoardMember && g.PermissionCode == "approvals.approve"))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.BoardMember, PermissionCode = "approvals.approve" });
        });
        using var d1Res = await nvktB.SendAsync(DecideMessage(code, roundId, step1Id, 1, "approve", "Kế toán đồng ý", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.OK, d1Res.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var step2 = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == step2Id);
            Assert.Equal(ApprovalStepStatus.Pending, step2.StepStatus);
            Assert.Equal(boardMemberLowId, step2.AssigneeId);
            Assert.Null(step2.AssignedBy);
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == boardMemberLowId && n.RecordId == stmtId));
        }

        // PGD signs Step 2 -> Approved directly (2-step snapshot preserved)
        using var d2Res = await pgd.SendAsync(DecideMessage(code, roundId, step2Id, 1, "approve", "PGĐ ký duyệt hoàn tất", null, Guid.NewGuid().ToString(), Canvas));
        Assert.Equal(HttpStatusCode.OK, d2Res.StatusCode);
        Assert.Equal("Approved", (await d2Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());

        // 2. 2,000,000,001 VND (NVKT) -> 3-step route: Accounting -> Deputy -> Chair; Chair returns for revision -> notifies all prior approvers!
        var preview3 = await nvktA.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{code3}/submit-preview");
        Assert.Equal(PaymentApprovalRoute.RouteKeyAccountingDeputyChairSign, preview3.GetProperty("routeKey").GetString());
        Assert.Equal("three-step", preview3.GetProperty("routeType").GetString());
        Assert.Equal(3, preview3.GetProperty("steps").GetArrayLength());

        using var sub3Res = await nvktA.SendAsync(SubmitMessage(code3, 1, "NVKT trình 2 tỷ 1 đồng", Guid.NewGuid().ToString(), PaymentApprovalRoute.RouteKeyAccountingDeputyChairSign));
        Assert.Equal(HttpStatusCode.OK, sub3Res.StatusCode);
        var round3Id = (await sub3Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roundId").GetGuid();

        Guid s31, s32, s33;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var steps3 = await db.Set<ApprovalStep>().AsNoTracking().Where(s => s.RoundId == round3Id).OrderBy(s => s.StepOrder).ToListAsync();
            Assert.Equal(3, steps3.Count);
            s31 = steps3[0].StepId;
            s32 = steps3[1].StepId;
            s33 = steps3[2].StepId;
        }

        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{stmt3Id}/assignments",
            new AssignPayment(round3Id, s31, nvktReviewerId, false))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await nvktB.SendAsync(DecideMessage(code3, round3Id, s31, 1, "approve", "KT duyệt", null, Guid.NewGuid().ToString()))).StatusCode);

        using var dep3Res = await pgd.SendAsync(DecideMessage(code3, round3Id, s32, 1, "approve", "PGĐ duyệt chuyển TGĐ", null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.OK, dep3Res.StatusCode);
        Assert.Equal("Submitted", (await dep3Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());

        using var chairRev3 = await tgd.SendAsync(DecideMessage(code3, round3Id, s33, 1, "revision", "Cần bổ sung bảng kê", "Bổ sung phụ lục khối lượng", Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.OK, chairRev3.StatusCode);
        Assert.Equal("Revision", (await chairRev3.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("statement").GetProperty("status").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == nvktCreatorId && n.RecordId == stmt3Id));
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == nvktReviewerId && n.RecordId == stmt3Id));
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == boardMemberLowId && n.RecordId == stmt3Id));
        }
    }

    [PostgreSqlFact]
    public async Task Board_tie_breaker_permission_filter_and_missing_first_step_candidates_are_enforced()
    {
        using var init = await factory.Client();
        Guid stmtChairId = Guid.Empty, stmtMemberId = Guid.Empty, stmtTwoStepId = Guid.Empty;
        string codeChair = "", codeMember = "", codeTwoStep = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db, includeSecondBoardPerRole: true);
            (stmtChairId, _, codeChair) = await SeedIsolatedReconciledStatement(db, "tb-c", kttManagerId, DomainUserRole.AccountingManager, 3_000_000_000m);
            (stmtMemberId, _, codeMember) = await SeedIsolatedReconciledStatement(db, "tb-m", kttManagerId, DomainUserRole.AccountingManager, 1_000_000_000m);
            (stmtTwoStepId, _, codeTwoStep) = await SeedIsolatedReconciledStatement(db, "tb-2", nvktCreatorId, DomainUserRole.Accountant, 1_000_000_000m);
        });

        using var ktt = await Login("ktt");
        using var nvktA = await Login("nvkt.a");

        // 1. Multiple BoardChair: ManagerId (boardChairManagerId, higher Guid) beats non-manager (boardChairLowId, lower Guid)
        var previewChair = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{codeChair}/submit-preview");
        Assert.Equal("Tổng Giám Đốc Trưởng Phòng", previewChair.GetProperty("targetBoardName").GetString());

        // 2. Multiple BoardMember: UserId ASC picks boardMemberLowId ("Phó Giám Đốc 1")
        var previewMember = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{codeMember}/submit-preview");
        Assert.Equal("Phó Giám Đốc 1", previewMember.GetProperty("targetBoardName").GetString());

        // 3. Revoke approvals.approve from BoardMember -> BoardMember cannot be selected & does NOT fall back to BoardChair -> 409 NO_BOARD_APPROVER
        await Mutate(async db =>
        {
            removedGrants.Add((DomainUserRole.BoardMember, "approvals.approve"));
            await db.Grants.Where(g => g.Role == DomainUserRole.BoardMember && g.PermissionCode == "approvals.approve").ExecuteDeleteAsync();
        });

        using var noBoardRes = await ktt.SendAsync(SubmitMessage(codeMember, 1, null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, noBoardRes.StatusCode);
        Assert.Equal("NO_BOARD_APPROVER", (await noBoardRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var stmt = await db.Set<PaymentStatement>().AsNoTracking().SingleAsync(p => p.StatementId == stmtMemberId);
            Assert.Equal(PaymentStatus.Reconciled, stmt.Status);
            Assert.False(await db.Set<ApprovalRound>().AnyAsync(r => r.StatementId == stmtMemberId));
        }

        // Restore BoardMember grant
        await Mutate(async db =>
        {
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.BoardMember && g.PermissionCode == "approvals.approve"))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.BoardMember, PermissionCode = "approvals.approve" });
        });

        // 4. Disable nvktReviewer & remove approvals.approve from AccountingManager -> KTT can assign, but NO eligible accounting reviewer -> 409 NO_ACCOUNTING_REVIEWER
        await Mutate(async db =>
        {
            removedGrants.Add((DomainUserRole.AccountingManager, "approvals.approve"));
            await db.Grants.Where(g => g.Role == DomainUserRole.AccountingManager && g.PermissionCode == "approvals.approve").ExecuteDeleteAsync();
            // Disable all other active accountants in KTOAN besides nvktCreatorId
            var otherAcc = await db.UserAccounts
                .Where(u => u.Role == DomainUserRole.Accountant && u.Status == DomainUserStatus.Active && !u.MustChangePassword && u.UserId != nvktCreatorId)
                .Select(u => u.UserId).ToListAsync();
            temporarilyDisabledUsers.AddRange(otherAcc);
            await db.UserAccounts.Where(u => otherAcc.Contains(u.UserId))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, DomainUserStatus.Disabled));
        });

        using var noRevRes = await nvktA.SendAsync(SubmitMessage(codeTwoStep, 1, null, Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, noRevRes.StatusCode);
        Assert.Equal("NO_ACCOUNTING_REVIEWER", (await noRevRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.False(await db.Set<ApprovalRound>().AnyAsync(r => r.StatementId == stmtTwoStepId));
        }
    }

    [PostgreSqlFact]
    public async Task Concurrent_submissions_and_decisions_create_single_round_and_single_decision_and_replay_idempotently_AC10()
    {
        using var init = await factory.Client();
        Guid stmtId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (stmtId, _, code) = await SeedIsolatedReconciledStatement(db, "conc", kttManagerId, DomainUserRole.AccountingManager, 1_500_000_000m);
        });

        using var ktt1 = await Login("ktt");
        using var ktt2 = await Login("ktt");
        using var pgd1 = await Login("pgd.1");
        using var pgd2 = await Login("pgd.1");

        // 1. Two concurrent submissions with DIFFERENT Idempotency-Keys -> exactly one 200 and one 409, 1 ApprovalRound
        var key1 = Guid.NewGuid().ToString();
        var key2 = Guid.NewGuid().ToString();
        var subTasks = await Task.WhenAll(
            ktt1.SendAsync(SubmitMessage(code, 1, "Đồng thời 1", key1)),
            ktt2.SendAsync(SubmitMessage(code, 1, "Đồng thời 2", key2)));

        var subStatuses = subTasks.Select(r => r.StatusCode).ToArray();
        Assert.Single(subStatuses, s => s == HttpStatusCode.OK);
        Assert.Single(subStatuses, s => s == HttpStatusCode.Conflict);

        var winnerKey = subTasks[0].StatusCode == HttpStatusCode.OK ? key1 : key2;
        var winnerNote = subTasks[0].StatusCode == HttpStatusCode.OK ? "Đồng thời 1" : "Đồng thời 2";
        var winnerRes = subTasks.Single(r => r.StatusCode == HttpStatusCode.OK);
        var winnerBody = await winnerRes.Content.ReadFromJsonAsync<JsonElement>();
        var roundId = winnerBody.GetProperty("roundId").GetGuid();

        foreach (var r in subTasks) r.Dispose();

        // Retry with SAME Idempotency-Key -> replayed = true, still 1 round and 1 notification
        using var replaySub = await ktt1.SendAsync(SubmitMessage(code, 1, winnerNote, winnerKey));
        Assert.Equal(HttpStatusCode.OK, replaySub.StatusCode);
        Assert.True((await replaySub.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replayed").GetBoolean());

        Guid stepId;
        int notifCountAfterSubmit;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var rounds = await db.Set<ApprovalRound>().AsNoTracking().Where(r => r.StatementId == stmtId).ToListAsync();
            Assert.Single(rounds);
            stepId = (await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.RoundId == roundId)).StepId;
            notifCountAfterSubmit = await db.Notifications.CountAsync(n => n.RecordId == stmtId);
            Assert.Equal(1, notifCountAfterSubmit);
        }

        // 2. Two concurrent decisions on the same step with DIFFERENT Idempotency-Keys -> exactly one 200 and one 409
        var dKey1 = Guid.NewGuid().ToString();
        var dKey2 = Guid.NewGuid().ToString();
        var decTasks = await Task.WhenAll(
            pgd1.SendAsync(DecideMessage(code, roundId, stepId, 1, "approve", "Ký duyệt đồng thời 1", null, dKey1, Canvas)),
            pgd2.SendAsync(DecideMessage(code, roundId, stepId, 1, "approve", "Ký duyệt đồng thời 2", null, dKey2, Canvas)));

        var decStatuses = decTasks.Select(r => r.StatusCode).ToArray();
        Assert.Single(decStatuses, s => s == HttpStatusCode.OK);
        Assert.Single(decStatuses, s => s == HttpStatusCode.Conflict);

        var winDecKey = decTasks[0].StatusCode == HttpStatusCode.OK ? dKey1 : dKey2;
        var winDecComment = decTasks[0].StatusCode == HttpStatusCode.OK ? "Ký duyệt đồng thời 1" : "Ký duyệt đồng thời 2";
        foreach (var r in decTasks) r.Dispose();

        // Retry with SAME Idempotency-Key -> replayed = true, no extra notification or audit log
        using var replayDec = await pgd1.SendAsync(DecideMessage(code, roundId, stepId, 1, "approve", winDecComment, null, winDecKey, Canvas));
        Assert.Equal(HttpStatusCode.OK, replayDec.StatusCode);
        Assert.True((await replayDec.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replayed").GetBoolean());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var approveAudits = await db.AuditLogs.CountAsync(a => a.EntityId == stmtId && a.Action == "PAYMENT_APPROVED");
            Assert.Equal(1, approveAudits);
            var notifsAfterDecide = await db.Notifications.CountAsync(n => n.RecordId == stmtId);
            Assert.Equal(notifCountAfterSubmit + 1, notifsAfterDecide);
        }
    }
}
