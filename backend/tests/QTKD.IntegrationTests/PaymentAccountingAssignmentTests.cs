using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using QTKD.Domain.Notifications;
using QTKD.Infrastructure.Persistence;
using Xunit;
using DomainUser = QTKD.Domain.Identity.UserAccount;
using DomainUserRole = QTKD.Domain.Identity.UserRole;
using DomainUserStatus = QTKD.Domain.Identity.UserStatus;

namespace QTKD.IntegrationTests;

[Collection("PaymentWorkflowDb")]
public sealed class PaymentAccountingAssignmentTests : IDisposable
{
    private readonly ApiFactory factory = new();
    private readonly Guid creatorId = Guid.NewGuid();
    private readonly Guid submitterId = Guid.NewGuid();
    private readonly Guid reviewerId = Guid.NewGuid();
    private readonly Guid managerId = Guid.NewGuid();
    private readonly Guid secondManagerId = Guid.NewGuid();
    private readonly Guid boardMemberId = Guid.NewGuid();
    private readonly Guid boardChairId = Guid.NewGuid();
    private Guid? originalKtoanManagerId;
    private Guid? originalBgdManagerId;
    private readonly List<(DomainUserRole Role, string Permission)> removedGrants = [];
    private readonly List<Guid> createdStatements = [];
    private static int periodSeq;

    public void Dispose()
    {
        try
        {
            if (originalKtoanManagerId.HasValue || originalBgdManagerId.HasValue || removedGrants.Count > 0 || createdStatements.Count > 0)
            {
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
                if (originalKtoanManagerId.HasValue)
                    db.Departments.Where(d => d.Code == "KTOAN").ExecuteUpdate(s => s.SetProperty(d => d.ManagerId, originalKtoanManagerId));
                if (originalBgdManagerId.HasValue)
                    db.Departments.Where(d => d.Code == "BGD").ExecuteUpdate(s => s.SetProperty(d => d.ManagerId, originalBgdManagerId));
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
                    db.Set<PaymentStatement>().Where(p => createdStatements.Contains(p.StatementId))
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

    private async Task SeedUsersAndGrants(QtkdDbContext db)
    {
        var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
        var bgd = await db.Departments.SingleAsync(d => d.Code == "BGD");
        originalKtoanManagerId ??= ktoan.ManagerId;
        originalBgdManagerId ??= bgd.ManagerId;

        var hash = BCrypt.Net.BCrypt.HashPassword(factory.Password, 4);
        var requiredAccountant = new[] { "payments.view", "payments.create", "approvals.approve" };
        var requiredManager = new[] { "payments.view", "payments.create", "approvals.approve", "approvals.assign" };
        foreach (var perm in requiredAccountant)
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.Accountant && g.PermissionCode == perm))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.Accountant, PermissionCode = perm });
        foreach (var perm in requiredManager)
            if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.AccountingManager && g.PermissionCode == perm))
                db.Grants.Add(new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = perm });
        if (!await db.Grants.AnyAsync(g => g.Role == DomainUserRole.BoardChair && g.PermissionCode == "approvals.assign"))
            db.Grants.Add(new RolePermission { Role = DomainUserRole.BoardChair, PermissionCode = "approvals.assign" });
        foreach (var role in new[] { DomainUserRole.BoardMember, DomainUserRole.BoardChair })
            foreach (var perm in new[] { "payments.view", "approvals.approve" })
                if (!await db.Grants.AnyAsync(g => g.Role == role && g.PermissionCode == perm))
                    db.Grants.Add(new RolePermission { Role = role, PermissionCode = perm });

        var p = factory.Prefix;
        db.UserAccounts.AddRange(
            new DomainUser
            {
                UserId = creatorId, Username = $"{p}.nvkt.a", FullName = "NVKT A", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.Accountant, CompanyEmail = $"{p}.nvkt.a@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = submitterId, Username = $"{p}.nvkt.sub", FullName = "NVKT Submitter", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.Accountant, CompanyEmail = $"{p}.nvkt.sub@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = reviewerId, Username = $"{p}.nvkt.b", FullName = "NVKT B", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.Accountant, CompanyEmail = $"{p}.nvkt.b@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = managerId, Username = $"{p}.ktt.main", FullName = "KTT Chính", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.AccountingManager, CompanyEmail = $"{p}.ktt.main@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = secondManagerId, Username = $"{p}.ktt.other", FullName = "KTT Phụ", DepartmentId = ktoan.DepartmentId,
                Role = DomainUserRole.AccountingManager, CompanyEmail = $"{p}.ktt.other@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = boardMemberId, Username = $"{p}.bgd.member", FullName = "Phó Giám đốc", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardMember, CompanyEmail = $"{p}.bgd.member@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            },
            new DomainUser
            {
                UserId = boardChairId, Username = $"{p}.bgd.chair", FullName = "Tổng Giám đốc", DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.BoardChair, CompanyEmail = $"{p}.bgd.chair@example.invalid", PasswordHash = hash,
                Status = DomainUserStatus.Active, MustChangePassword = false
            });

        await db.SaveChangesAsync();
        ktoan.ManagerId = managerId;
        bgd.ManagerId = boardChairId;
    }

    private async Task<(Guid StatementId, string Code)> SeedReconciledStatement(QtkdDbContext db, string tag)
    {
        var uniq = $"{factory.Prefix[^6..]}-{tag}";
        var code = $"BTT-2026-{Random.Shared.Next(100000, 999999)}";
        var seq = Interlocked.Increment(ref periodSeq);
        var billingPeriod = $"{2030 + (seq / 12):D4}-{(seq % 12) + 1:D2}";
        var statementId = Guid.NewGuid();
        createdStatements.Add(statementId);
        var periodId = Guid.NewGuid();
        var volumeLineId = Guid.NewGuid();
        var rawNow = DateTime.UtcNow;
        var now = new DateTime(rawNow.Ticks - (rawNow.Ticks % 10), DateTimeKind.Utc);

        var existingContract = await db.Contracts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Status == ContractStatus.Active && c.DocumentType == ContractDocumentType.Contract);
        var area = await db.Areas.AsNoTracking().FirstOrDefaultAsync();
        Guid contractId, priceListId, priceLineId, serviceId;
        Guid? lineAreaId = area?.AreaId;
        string customerName, taxCode, lineUnit = "Tấn";
        decimal unitPrice = 100000m, taxRate = 0.1m;
        if (existingContract is not null)
        {
            contractId = existingContract.ContractId;
            var cust = await db.Set<Customer>().AsNoTracking().SingleAsync(c => c.CustomerId == existingContract.CustomerId);
            customerName = cust.CustomerName;
            taxCode = cust.TaxCode;
            var pl = await db.Set<PriceList>().AsNoTracking().FirstAsync(p => p.ContractId == contractId);
            priceListId = pl.PriceListId;
            var plLine = await db.Set<PriceListLine>().AsNoTracking().FirstAsync(l => l.PriceListId == priceListId);
            priceLineId = plLine.LineId;
            serviceId = plLine.ServiceId;
            lineAreaId = plLine.AreaId;
            lineUnit = plLine.Unit;
            unitPrice = plLine.UnitPrice;
            taxRate = plLine.TaxRate;
            var usedPeriods = await db.Set<VolumePeriod>().AsNoTracking()
                .Where(v => v.ContractId == contractId).Select(v => v.BillingPeriod).ToHashSetAsync();
            billingPeriod = new[] { "2026-01", "2026-02", "2026-03", "2026-04", "2026-05", "2026-06", "2026-07", "2026-08", "2026-09", "2026-11", "2026-12" }
                .FirstOrDefault(p => !usedPeriods.Contains(p)) ?? billingPeriod;
        }
        else
        {
            var customerId = Guid.NewGuid();
            contractId = Guid.NewGuid();
            priceListId = Guid.NewGuid();
            priceLineId = Guid.NewGuid();
            serviceId = Guid.NewGuid();
            customerName = $"Khách hàng {uniq}";
            taxCode = $"031{Random.Shared.Next(1000000, 9999999)}";
            db.Set<Customer>().Add(new Customer
            {
                CustomerId = customerId, CustomerCode = $"KH-{uniq}", CustomerName = customerName,
                TaxCode = taxCode, Address = "TP.HCM", LegalRepresentative = "Đại diện",
                ServiceGroups = [],
                StatusReviewMetadata = "{}",
                AccountManagerId = factory.StaffId, CreatedBy = factory.AdminId
            });
            db.Contracts.Add(new Contract
            {
                ContractId = contractId, ContractCode = $"HD-{uniq}", CustomerId = customerId,
                OwnerId = factory.StaffId, OwningDepartmentId = factory.SalesDepartment,
                StartDate = new DateOnly(2026, 1, 1), EndDate = new DateOnly(2099, 12, 31),
                Status = ContractStatus.Active, DocumentType = ContractDocumentType.Contract,
                CustomerSnapshot = "{}"
            });
            db.Services.Add(new Service { ServiceId = serviceId, ServiceCode = $"DV-{uniq}", ServiceName = "Bốc xếp", Unit = "Tấn" });
            db.Set<PriceList>().Add(new PriceList
            {
                PriceListId = priceListId, ContractId = contractId, PriceListCode = $"BG-{uniq}", VersionNo = 1,
                EffectiveFrom = new DateOnly(2026, 1, 1), EffectiveTo = new DateOnly(2099, 12, 31),
                Status = PriceListStatus.Effective
            });
            db.Set<PriceListLine>().Add(new PriceListLine
            {
                LineId = priceLineId, PriceListId = priceListId, ServiceId = serviceId, AreaId = lineAreaId,
                Unit = lineUnit, UnitPrice = unitPrice, TaxRate = taxRate
            });
            await db.SaveChangesAsync();
        }

        int? volumeRevision = 1;
        var allLines = new List<(Guid VolLineId, Guid PlLineId, decimal Qty, decimal Price, decimal TaxRate)>();
        var existingLockedPeriod = await db.Set<VolumePeriod>().AsNoTracking()
            .FirstOrDefaultAsync(v => v.ContractId == contractId && v.Status == VolumeStatus.Locked);
        if (existingLockedPeriod is not null)
        {
            periodId = existingLockedPeriod.VolumePeriodId;
            billingPeriod = existingLockedPeriod.BillingPeriod;
            volumeRevision = await db.Set<VolumePeriodVersion>().AsNoTracking()
                .Where(v => v.VolumePeriodId == periodId).MaxAsync(v => (int?)v.Revision);
            if (volumeRevision is null)
            {
                volumeRevision = 1;
                db.Set<VolumePeriodVersion>().Add(new VolumePeriodVersion
                {
                    VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = periodId, Revision = 1,
                    LockedBy = existingLockedPeriod.LockedBy ?? creatorId, LockedAt = existingLockedPeriod.LockedAt ?? now, Snapshot = "{}"
                });
            }
            var volLines = await db.Set<VolumeLine>().AsNoTracking().Where(l => l.VolumePeriodId == periodId).ToListAsync();
            var plLines = await db.Set<PriceListLine>().AsNoTracking().Where(l => l.PriceListId == priceListId).ToListAsync();
            foreach (var vl in volLines)
            {
                var pll = plLines.First(p => p.ServiceId == vl.ServiceId && p.AreaId == vl.AreaId);
                allLines.Add((vl.VolumeLineId, pll.LineId, vl.Quantity, pll.UnitPrice, pll.TaxRate));
            }
        }
        else
        {
            var seedActorId = await db.UserAccounts.AsNoTracking()
                .Where(u => !u.Username.StartsWith("test."))
                .Select(u => u.UserId)
                .FirstOrDefaultAsync();
            var lineActorId = seedActorId != Guid.Empty ? seedActorId : creatorId;

            var period = new VolumePeriod
            {
                VolumePeriodId = periodId, ContractId = contractId, BillingPeriod = billingPeriod,
                Status = VolumeStatus.Confirmed, Revision = 1, SubmittedRevision = 1, SubmittedBy = lineActorId, SubmittedAt = now
            };
            db.Set<VolumePeriod>().Add(period);
            db.Set<VolumeLine>().Add(new VolumeLine
            {
                VolumeLineId = volumeLineId, VolumePeriodId = periodId, ServiceId = serviceId, AreaId = lineAreaId,
                PublicCode = $"VL-{uniq}", RecordCode = $"REC-{uniq}", Unit = lineUnit, Quantity = 10m,
                ConfirmationStatus = "Confirmed", RecordedBy = lineActorId, RecordedAt = now, ConfirmedBy = lineActorId, ConfirmedAt = now,
                PerformedAt = now, SourceKind = "Document", SourceKey = $"SRC-{uniq}", Version = 1,
                AreaCodeSnapshot = area?.AreaCode ?? "KV-01", AreaNameSnapshot = area?.AreaName ?? "Khu vực 1"
            });
            var attachmentId = Guid.NewGuid();
            db.Set<Attachment>().Add(new Attachment
            {
                AttachmentId = attachmentId,
                RecordType = DocumentRecordType.VolumeLine,
                VolumeLineId = volumeLineId,
                FileName = $"evidence-{uniq}.pdf",
                FilePath = $"test/{uniq}.pdf",
                ContentType = "application/pdf",
                FileSize = 128,
                UploadedBy = lineActorId,
                UploadedAt = now
            });
            db.Set<VolumeLineVersion>().Add(new VolumeLineVersion
            {
                VolumeLineId = volumeLineId,
                Version = 1,
                AfterData = "{}",
                AttachmentId = attachmentId,
                ChangedBy = lineActorId,
                ChangedAt = now
            });
            await db.SaveChangesAsync();

            period.Status = VolumeStatus.Locked;
            period.LockedBy = lineActorId;
            period.LockedAt = now;
            period.Revision = 1;
            db.Set<VolumePeriodVersion>().Add(new VolumePeriodVersion
            {
                VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = periodId, Revision = 1,
                LockedBy = lineActorId, LockedAt = now, Snapshot = "{}"
            });
            await db.SaveChangesAsync();
            allLines.Add((volumeLineId, priceLineId, 10m, unitPrice, taxRate));
        }

        // Insert as Reconciled with lines so payment_statement_line_guard & reconciliation_complete are satisfied.
        var subtotal = allLines.Sum(x => Math.Round(x.Qty * x.Price, 2));
        var tax = allLines.Sum(x => Math.Round(Math.Round(x.Qty * x.Price, 2) * x.TaxRate, 2));
        db.Set<PaymentStatement>().Add(new PaymentStatement
        {
            StatementId = statementId, Code = code, ContractId = contractId, PriceListId = priceListId,
            VolumePeriodId = periodId, BillingPeriod = billingPeriod, VolumeRevision = volumeRevision ?? 0,
            CustomerNameSnapshot = customerName, TaxCodeSnapshot = taxCode,
            AddressSnapshot = "TP.HCM", RepresentativeSnapshot = "Đại diện",
            Subtotal = subtotal, TaxAmount = tax, TotalAmount = subtotal + tax,
            Status = PaymentStatus.Reconciled, CreatedBy = creatorId, CreatedByRole = DomainUserRole.Accountant,
            CreatedAt = now, Version = 1
        });
        foreach (var line in allLines)
        {
            db.Set<PaymentStatementLine>().Add(new PaymentStatementLine
            {
                LineId = Guid.NewGuid(), StatementId = statementId, VolumeLineId = line.VolLineId, PriceListLineId = line.PlLineId,
                Quantity = line.Qty, UnitPrice = line.Price, Amount = Math.Round(line.Qty * line.Price, 2)
            });
        }
        db.Set<Reconciliation>().Add(new Reconciliation
        {
            ReconciliationId = Guid.NewGuid(), StatementId = statementId,
            VolumeConfirmedAt = now, VolumeConfirmedBy = creatorId,
            PriceConfirmedAt = now, SentToCustomerAt = now,
            CustomerResult = CustomerResult.Agreed, ReconciledBy = creatorId, CompletedAt = now
        });

        return (statementId, code);
    }

    private async Task<HttpClient> Login(string usernameSuffix)
    {
        var client = await factory.Client();
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            identifier = $"{factory.Prefix}.{usernameSuffix}",
            password = factory.Password
        });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("accessToken").GetString());
        var csrf = res.Headers.GetValues("Set-Cookie")
            .SelectMany(c => c.Split(';'))
            .FirstOrDefault(p => p.TrimStart().StartsWith("qtkd_csrf=", StringComparison.Ordinal))?
            .Split('=', 2)[1];
        if (!string.IsNullOrEmpty(csrf))
            client.DefaultRequestHeaders.Add("X-CSRF-Token", csrf);
        return client;
    }

    private async Task<(Guid RoundId, Guid Step1Id, Guid Step2Id)> SubmitViaApi(HttpClient creatorClient, string code)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/submit")
        {
            Content = JsonContent.Create(new { baseVersion = 1, note = "Trình duyệt kiểm thử" })
        };
        req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var res = await creatorClient.SendAsync(req);
        if (res.StatusCode != HttpStatusCode.OK)
            Assert.Fail($"Submit failed ({res.StatusCode}): {await res.Content.ReadAsStringAsync()}");
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        var roundId = body.GetProperty("roundId").GetGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        var steps = await db.Set<ApprovalStep>().AsNoTracking()
            .Where(s => s.RoundId == roundId).OrderBy(s => s.StepOrder).ToListAsync();
        return (roundId, steps[0].StepId, steps[1].StepId);
    }

    [PostgreSqlFact]
    public async Task Chief_accountant_can_submit_view_queue_lookup_assign_nvkt_and_enforce_rules()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "01");
        });

        using var nvktA = await Login("nvkt.a");
        using var ktt = await Login("ktt.main");
        using var nvktB = await Login("nvkt.b");
        using var nonManagerKtt = await Login("ktt.other");

        // A01: NVKT A submits via real API -> KTT receives notification
        var (roundId, step1Id, step2Id) = await SubmitViaApi(nvktA, code);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            Assert.True(await db.Notifications.AnyAsync(n => n.RecipientId == managerId && n.RecordId == statementId));
        }

        // A02: Queue returns 200 with submitted statement; non-manager KTT gets 403
        var queue = await ktt.GetFromJsonAsync<JsonElement>("/api/v1/payments/assignments");
        Assert.Contains(queue.EnumerateArray(), x => x.GetProperty("id").GetGuid() == statementId);
        Assert.Equal(HttpStatusCode.Forbidden, (await nonManagerKtt.GetAsync("/api/v1/payments/assignments")).StatusCode);

        // B09 & A03: Lookup & Detail visible with sensitive data and canAssign = true
        var lookup = await ktt.GetFromJsonAsync<JsonElement>("/api/v1/payments/lookup");
        Assert.Contains(lookup.GetProperty("items").EnumerateArray(), x => x.GetProperty("id").GetGuid() == statementId);
        var detail = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/lookup/{statementId}");
        Assert.True(detail.GetProperty("canAssign").GetBoolean());
        Assert.True(detail.GetProperty("lines")[0].GetProperty("unitPrice").GetDecimal() > 0);
        var payDetail = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{code}");
        Assert.True(payDetail.GetProperty("approval").GetProperty("canAssign").GetBoolean());

        // A04: Candidates include NVKT B and KTT Chính, exclude NVKT A and KTT Phụ
        var options = await ktt.GetFromJsonAsync<JsonElement>($"/api/v1/payments/{statementId}/assignments");
        var candidateIds = options.GetProperty("candidates").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(reviewerId, candidateIds);
        Assert.Contains(managerId, candidateIds);
        Assert.DoesNotContain(creatorId, candidateIds);
        Assert.DoesNotContain(secondManagerId, candidateIds);

        // B01 & B02: NVKT cannot access assignment endpoints
        Assert.Equal(HttpStatusCode.Forbidden, (await nvktB.GetAsync("/api/v1/payments/assignments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await nvktB.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // B07: KTT cannot assign Board step
        Assert.Equal(HttpStatusCode.Forbidden, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step2Id, managerId, true))).StatusCode);

        // A09: Cannot assign creator
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, creatorId, false))).StatusCode);

        // A05: Assign NVKT B
        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // A10: Re-sending same assignee is idempotent (200); different assignee returns 409
        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, managerId, true))).StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_nvkt_assigned_by_ktt_can_approve_and_ktt_cannot_decide_for_nvkt()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "pg1");
        });

        using var nvktA = await Login("nvkt.a");
        using var ktt = await Login("ktt.main");
        using var nvktB = await Login("nvkt.b");

        var (roundId, step1Id, _) = await SubmitViaApi(nvktA, code);
        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // B06: KTT cannot decide step assigned to NVKT B
        using var kttReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/decisions")
        {
            Content = JsonContent.Create(new { roundId, stepId = step1Id, baseVersion = 1, action = "approve", comment = "KTT duyệt thay" })
        };
        kttReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await ktt.SendAsync(kttReq)).StatusCode);

        // A06: NVKT B approves successfully
        using var nvktReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/decisions")
        {
            Content = JsonContent.Create(new { roundId, stepId = step1Id, baseVersion = 1, action = "approve", comment = "NVKT B đồng ý" })
        };
        nvktReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await nvktB.SendAsync(nvktReq)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_chief_accountant_can_self_assign_and_approve()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "pg2");
        });

        using var nvktA = await Login("nvkt.a");
        using var ktt = await Login("ktt.main");

        var (roundId, step1Id, _) = await SubmitViaApi(nvktA, code);
        Assert.Equal(HttpStatusCode.OK, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, null, true))).StatusCode);

        using var decideReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/decisions")
        {
            Content = JsonContent.Create(new { roundId, stepId = step1Id, baseVersion = 1, action = "approve", comment = "KTT tự nhận và duyệt" })
        };
        decideReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await ktt.SendAsync(decideReq)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_concurrent_assignments_create_single_assignee_audit_and_notification()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "pg3");
        });

        using var nvktA = await Login("nvkt.a");
        using var ktt1 = await Login("ktt.main");
        using var ktt2 = await Login("ktt.main");

        var (roundId, step1Id, _) = await SubmitViaApi(nvktA, code);

        var responses = await Task.WhenAll(
            ktt1.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments", new AssignPayment(roundId, step1Id, reviewerId, false)),
            ktt2.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments", new AssignPayment(roundId, step1Id, managerId, true)));

        var okCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var conflictCount = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);
        if (okCount != 1 || conflictCount != 1)
        {
            var bodies = await Task.WhenAll(responses.Select(async r => $"{(int)r.StatusCode} {r.StatusCode}: {await r.Content.ReadAsStringAsync()}"));
            Assert.Fail($"Expected 1 OK + 1 Conflict, got: {string.Join(" | ", bodies)}");
        }

        var okRes = responses.Single(r => r.StatusCode == HttpStatusCode.OK);
        var conflictRes = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        using var okDoc = JsonDocument.Parse(await okRes.Content.ReadAsStringAsync());
        var winnerAssigneeId = okDoc.RootElement.GetProperty("assigneeId").GetGuid();
        using var conflictDoc = JsonDocument.Parse(await conflictRes.Content.ReadAsStringAsync());
        Assert.Equal("PAYMENT_STEP_ALREADY_ASSIGNED", conflictDoc.RootElement.GetProperty("code").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        var step = await db.Set<ApprovalStep>().AsNoTracking().SingleAsync(s => s.StepId == step1Id);
        Assert.Equal(winnerAssigneeId, step.AssigneeId);
        Assert.Equal(managerId, step.AssignedBy);
        var audits = await db.Set<AuditLog>().CountAsync(a => a.EntityId == statementId && a.Action == "PAYMENT_APPROVER_ASSIGNED");
        var notice = await db.Notifications.AsNoTracking().SingleAsync(n => n.RecordId == statementId && n.SourceEventKey == $"payment:assignment:{step1Id:D}");
        Assert.Equal(1, audits);
        Assert.Equal(winnerAssigneeId, notice.RecipientId);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_revoking_permission_or_changing_manager_mid_session_blocks_post_assign()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "pg4");
        });

        using var nvktA = await Login("nvkt.a");
        using var ktt = await Login("ktt.main");
        var (roundId, step1Id, _) = await SubmitViaApi(nvktA, code);

        // Open dialog (GET options) succeeds
        Assert.Equal(HttpStatusCode.OK, (await ktt.GetAsync($"/api/v1/payments/{statementId}/assignments")).StatusCode);

        // B10: Revoke approvals.assign mid-session -> POST fails with 403
        await Mutate(async db =>
        {
            var grant = await db.Grants.SingleAsync(g => g.Role == DomainUserRole.AccountingManager && g.PermissionCode == "approvals.assign");
            db.Grants.Remove(grant);
            removedGrants.Add((DomainUserRole.AccountingManager, "approvals.assign"));
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // Restore grant, then change Department.ManagerId mid-session -> POST fails with 403
        await Mutate(async db =>
        {
            db.Grants.Add(new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = "approvals.assign" });
            removedGrants.Clear();
            var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
            ktoan.ManagerId = secondManagerId;
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_ineligible_candidates_and_submitter_distinct_from_creator_are_rejected()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        Guid roundId = Guid.NewGuid();
        Guid step1Id = Guid.NewGuid();
        string code = "";
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            (statementId, code) = await SeedReconciledStatement(db, "pg5");
            await db.SaveChangesAsync();
            var stmt = await db.Set<PaymentStatement>().SingleAsync(p => p.StatementId == statementId);
            stmt.Status = PaymentStatus.Submitted;
            db.Set<ApprovalRound>().Add(new ApprovalRound
            {
                RoundId = roundId,
                RecordType = DocumentRecordType.PaymentStatement,
                StatementId = statementId,
                RoundNo = 1,
                RecordVersion = 1,
                RecordSnapshot = "{}",
                SubmittedBy = submitterId,
                SubmittedAt = DateTime.UtcNow,
                Result = ApprovalResult.Running
            });
            db.Set<ApprovalStep>().AddRange(
                new ApprovalStep
                {
                    StepId = step1Id,
                    RoundId = roundId,
                    StepOrder = 1,
                    StepName = "Duyệt kế toán",
                    StepStatus = ApprovalStepStatus.NotStarted
                },
                new ApprovalStep
                {
                    StepId = Guid.NewGuid(),
                    RoundId = roundId,
                    StepOrder = 2,
                    StepName = "Duyệt Ban Giám đốc",
                    StepStatus = ApprovalStepStatus.NotStarted
                });
        });

        using var ktt = await Login("ktt.main");

        // Both creator (nvkt.a) and distinct submitter (nvkt.sub) must be excluded from candidates and rejected on POST
        using var optRes = await ktt.GetAsync($"/api/v1/payments/{statementId}/assignments");
        Assert.Equal(HttpStatusCode.OK, optRes.StatusCode);
        using var optDoc = JsonDocument.Parse(await optRes.Content.ReadAsStringAsync());
        var candidateIds = optDoc.RootElement.GetProperty("candidates").EnumerateArray()
            .Select(c => c.GetProperty("id").GetGuid()).ToHashSet();
        Assert.DoesNotContain(creatorId, candidateIds);
        Assert.DoesNotContain(submitterId, candidateIds);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, creatorId, false))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, submitterId, false))).StatusCode);

        // Candidate with MustChangePassword = true -> 422
        await Mutate(async db =>
        {
            var b = await db.UserAccounts.SingleAsync(u => u.UserId == reviewerId);
            b.MustChangePassword = true;
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // Candidate disabled -> 422
        await Mutate(async db =>
        {
            var b = await db.UserAccounts.SingleAsync(u => u.UserId == reviewerId);
            b.MustChangePassword = false;
            b.Status = DomainUserStatus.Disabled;
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // Candidate active but Accountant loses approvals.approve -> 422
        await Mutate(async db =>
        {
            var b = await db.UserAccounts.SingleAsync(u => u.UserId == reviewerId);
            b.Status = DomainUserStatus.Active;
            var g = await db.Grants.SingleAsync(x => x.Role == DomainUserRole.Accountant && x.PermissionCode == "approvals.approve");
            db.Grants.Remove(g);
            removedGrants.Add((DomainUserRole.Accountant, "approvals.approve"));
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);

        // Restore approvals.approve, then Accountant loses payments.view -> 422
        await Mutate(async db =>
        {
            db.Grants.Add(new RolePermission { Role = DomainUserRole.Accountant, PermissionCode = "approvals.approve" });
            removedGrants.Remove((DomainUserRole.Accountant, "approvals.approve"));
            var g = await db.Grants.SingleAsync(x => x.Role == DomainUserRole.Accountant && x.PermissionCode == "payments.view");
            db.Grants.Remove(g);
            removedGrants.Add((DomainUserRole.Accountant, "payments.view"));
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ktt.PostAsJsonAsync($"/api/v1/payments/{statementId}/assignments",
            new AssignPayment(roundId, step1Id, reviewerId, false))).StatusCode);
    }

    [PostgreSqlFact]
    public async Task PostgreSql_submit_fails_when_accounting_manager_lacks_assign_permission_or_wrong_department()
    {
        using var initClient = await factory.Client();
        Guid statementId = Guid.Empty;
        string code = "";
        var wrongDeptManagerId = Guid.NewGuid();
        await Mutate(async db =>
        {
            await SeedUsersAndGrants(db);
            var bgd = await db.Departments.SingleAsync(d => d.Code == "BGD");
            db.UserAccounts.Add(new DomainUser
            {
                UserId = wrongDeptManagerId,
                Username = $"{factory.Prefix}.ktt.bgd",
                FullName = "KTT Sai Phòng",
                DepartmentId = bgd.DepartmentId,
                Role = DomainUserRole.AccountingManager,
                CompanyEmail = $"{factory.Prefix}.ktt.bgd@example.invalid",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(factory.Password, 4),
                Status = DomainUserStatus.Active,
                MustChangePassword = false
            });
            (statementId, code) = await SeedReconciledStatement(db, "pg6");
        });

        using var nvktA = await Login("nvkt.a");

        async Task AssertSubmitRejectedNoAccountingManager()
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/payments/{code}/submit")
            {
                Content = JsonContent.Create(new { baseVersion = 1, note = "Kiểm tra điều kiện KTT" })
            };
            req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            using var res = await nvktA.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();
            Assert.True(res.StatusCode == HttpStatusCode.Conflict, $"Expected 409 Conflict, got {(int)res.StatusCode}: {body}");
            using var doc = JsonDocument.Parse(body);
            Assert.Equal("NO_ACCOUNTING_MANAGER", doc.RootElement.GetProperty("code").GetString());

            await using var checkScope = factory.Services.CreateAsyncScope();
            var checkDb = checkScope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            var stmt = await checkDb.Set<PaymentStatement>().AsNoTracking().SingleAsync(p => p.StatementId == statementId);
            Assert.Equal(PaymentStatus.Reconciled, stmt.Status);
            Assert.Equal(0, await checkDb.Set<ApprovalRound>().CountAsync(r => r.StatementId == statementId));
            Assert.Equal(0, await checkDb.Notifications.CountAsync(n => n.RecordId == statementId));
        }

        // Case 1: AccountingManager lacks approvals.assign -> 409 NO_ACCOUNTING_MANAGER
        await Mutate(async db =>
        {
            var g = await db.Grants.SingleAsync(x => x.Role == DomainUserRole.AccountingManager && x.PermissionCode == "approvals.assign");
            db.Grants.Remove(g);
            removedGrants.Add((DomainUserRole.AccountingManager, "approvals.assign"));
        });
        await AssertSubmitRejectedNoAccountingManager();

        // Case 2: Restore approvals.assign, point KTOAN.ManagerId to an AccountingManager in BGD (wrong department) -> 409 NO_ACCOUNTING_MANAGER
        await Mutate(async db =>
        {
            db.Grants.Add(new RolePermission { Role = DomainUserRole.AccountingManager, PermissionCode = "approvals.assign" });
            removedGrants.Remove((DomainUserRole.AccountingManager, "approvals.assign"));
            var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
            ktoan.ManagerId = wrongDeptManagerId;
        });
        await AssertSubmitRejectedNoAccountingManager();

        // Case 3: Restore valid KTOAN.ManagerId -> same statement submits successfully
        await Mutate(async db =>
        {
            var ktoan = await db.Departments.SingleAsync(d => d.Code == "KTOAN");
            ktoan.ManagerId = managerId;
        });
        var (roundId, _, _) = await SubmitViaApi(nvktA, code);
        Assert.NotEqual(Guid.Empty, roundId);
    }
}
