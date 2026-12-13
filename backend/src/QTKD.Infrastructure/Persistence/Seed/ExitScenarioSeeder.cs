using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Infrastructure.Persistence.Seed;

/// <summary>Additive, repeatable fixtures for manual exit-workflow tests. Never resets users or existing cases.</summary>
public static class ExitScenarioSeeder
{
    private static Guid Id(int scenario, int entity) => Guid.Parse($"e8170000-0000-4000-8000-{scenario:00}{entity:0000000000}");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(QtkdDbContext db, DateOnly today, CancellationToken ct, string? storageRoot = null)
    {
        if (string.IsNullOrWhiteSpace(storageRoot)) throw new InvalidOperationException("Cần storageRoot tuyệt đối của API để tạo chứng từ test.");
        storageRoot = Path.GetFullPath(storageRoot);
        var sales = await db.UserAccounts.SingleOrDefaultAsync(u => u.Username == "demo.sales", ct)
            ?? throw new InvalidOperationException("Cần tài khoản demo.sales hiện có; không tự tạo hoặc đổi mật khẩu.");
        var operations = await db.UserAccounts.SingleOrDefaultAsync(u => u.Username == "demo.operations", ct)
            ?? throw new InvalidOperationException("Cần tài khoản demo.operations hiện có.");
        var signer = await db.UserAccounts.SingleOrDefaultAsync(u => u.Username == "demo.board.chair", ct)
            ?? throw new InvalidOperationException("Cần tài khoản demo.board.chair hiện có.");
        var customer = await db.Set<Customer>().Where(c => c.Status == ActiveStatus.Active && c.AccountManagerId == sales.UserId)
            .OrderBy(c => c.CustomerCode).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Cần khách hàng Active do demo.sales phụ trách.");
        var pair = await (from a in db.Set<AreaService>() join area in db.Set<Area>() on a.AreaId equals area.AreaId
                          join service in db.Set<Service>() on a.ServiceId equals service.ServiceId
                          where area.Status == ActiveStatus.Active orderby service.ServiceCode, area.AreaCode
                          select new { area, service }).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Cần cặp dịch vụ/khu vực đang hoạt động.");
        var month = new DateOnly(today.Year, today.Month, 1);
        var labels = new[] { "Không phát sinh, chứng từ nháp", "Đã khóa, có đơn giá", "Kỳ hiện tại chưa khóa", "Nhiều kỳ, bảng thanh toán đã duyệt", "Hủy ngang trước hiệu lực" };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('qtkd-exit-scenarios-v1', 0))", ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL qtkd.history_import = 'on'", ct);
        for (var n = 1; n <= 5; n++)
        {
            var code = $"TEST-HD-EXIT-{n:00}";
            var existing = await db.Contracts.SingleOrDefaultAsync(c => c.ContractId == Id(n, 1) || c.ContractCode == code, ct);
            if (existing is not null)
            {
                if (existing.ContractId != Id(n, 1) || existing.ContractCode != code)
                    throw new InvalidOperationException($"Xung đột dữ liệu fixture {code}; không ghi đè.");
                if (!await db.Contracts.AnyAsync(c => c.ContractId == Id(n, 2), ct) ||
                    !await db.Set<PriceList>().AnyAsync(p => p.PriceListId == Id(n, 4), ct) ||
                    !await db.Set<VolumePeriod>().AnyAsync(p => p.VolumePeriodId == Id(n, 6), ct) ||
                    !await db.Set<PaymentStatement>().AnyAsync(p => p.StatementId == Id(n, 9), ct))
                    throw new InvalidOperationException($"Fixture {code} không đầy đủ; dừng thay vì tự sửa dữ liệu đã dùng test.");
                Console.WriteLine($"KEEP {code}: giữ nguyên dữ liệu và mọi thao tác test đã có.");
                continue;
            }
            var start = n == 5 ? today.AddDays(20) : month.AddMonths(-2);
            var end = start.AddYears(1);
            var created = (n == 5 ? today.AddDays(-5) : start.AddDays(-5)).ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc);
            var contract = new Contract { ContractId = Id(n, 1), ContractCode = code, DocumentType = ContractDocumentType.Contract,
                CustomerId = customer.CustomerId, Title = $"[TEST EXIT {n:00}] {labels[n - 1]}", SourceMode = "blank",
                CustomerSnapshot = JsonSerializer.Serialize(new { customer.CustomerName, customer.TaxCode, customer.Address, customer.LegalRepresentative }, Json),
                ContractType = "Logistics", StartDate = start, EndDate = end, ContractValue = 100000000m,
                PaymentTerms = "Đối soát hàng tháng; hạn thanh toán 15 ngày sau xác nhận. Dữ liệu thử nghiệm, không phải giao dịch thật.",
                Content = "DỮ LIỆU TEST. Lịch giao dự kiến ngày 10 mỗi tháng. Báo trước chấm dứt 15 ngày. Phí và bồi thường cần Pháp lý xác nhận theo hồ sơ thực tế, không tự tính từ fixture.",
                Status = n == 5 ? ContractStatus.Signed : ContractStatus.Active, OwnerId = sales.UserId, OwningDepartmentId = sales.DepartmentId,
                Version = 1, CreatedAt = created, UpdatedAt = created };
            var appendix = new Contract { ContractId = Id(n, 2), ContractCode = $"TEST-PL-EXIT-{n:00}", DocumentType = ContractDocumentType.Appendix,
                ParentContractId = contract.ContractId, CustomerId = customer.CustomerId, Title = $"[TEST EXIT {n:00}] Phụ lục điều khoản",
                SourceMode = "blank", CustomerSnapshot = contract.CustomerSnapshot, ContractType = contract.ContractType,
                StartDate = start.AddDays(1), EndDate = end, PaymentTerms = contract.PaymentTerms,
                Content = "Phụ lục thử nghiệm: bổ sung yêu cầu đối soát và bàn giao trước khi chấm dứt toàn bộ hợp đồng.",
                Status = ContractStatus.Draft, OwnerId = sales.UserId, OwningDepartmentId = sales.DepartmentId,
                Version = 1, CreatedAt = created, UpdatedAt = created };
            db.AddRange(contract, appendix);
            await db.SaveChangesAsync(ct);
            db.Add(new AppendixDetails { ContractId = appendix.ContractId, CreatedBy = sales.UserId, AdjustmentTypes = "[\"terms\"]",
                EffectiveFrom = appendix.StartDate, ApplicableUntil = end, TermsBefore = "Đối soát hàng tháng", TermsAfter = "Đối soát và bàn giao khi chấm dứt", Reason = "Fixture test luồng chấm dứt" });
            await db.SaveChangesAsync(ct);
            if (n != 5) appendix.Status = ContractStatus.Active;
            db.Add(new ContractItem { ItemId = Id(n, 3), ContractId = contract.ContractId, ServiceId = pair.service.ServiceId,
                AreaId = pair.area.AreaId, AreaNameSnapshot = pair.area.AreaName });
            var decidedPrice = n is 2 or 3 or 4;
            db.Add(new PriceList { PriceListId = Id(n, 4), PriceListCode = $"TEST-BG-EXIT-{n:00}", ContractId = contract.ContractId,
                EffectiveFrom = start, EffectiveTo = end, Status = decidedPrice ? PriceListStatus.Effective : PriceListStatus.Draft,
                CreatedBy = sales.UserId, OwnerId = sales.UserId, CreatedAt = created, UpdatedAt = created,
                AppliedFrom = decidedPrice ? start : null, AppliedTo = decidedPrice ? end : null,
                AppliedAt = decidedPrice ? created : null, ApprovedAt = decidedPrice ? created : null });
            await db.SaveChangesAsync(ct);
            db.Add(new PriceListLine { LineId = Id(n, 5), PriceListId = Id(n, 4), ContractId = contract.ContractId, ContractItemId = Id(n, 3),
                ServiceId = pair.service.ServiceId, AreaId = pair.area.AreaId, Unit = pair.service.Unit, UnitPrice = 100000m, TaxRate = 10,
                AppliedFrom = decidedPrice ? start : null, AppliedTo = decidedPrice ? end : null, IsOpen = true });
            var billMonth = n == 4 ? month.AddMonths(-1) : n == 5 ? new DateOnly(start.Year, start.Month, 1) : month;
            var quantity = n is 1 or 5 ? 0m : 10m;
            var locked = n is 2 or 4;
            await AddPeriod(n, 6, billMonth, quantity, locked, contract, pair.service, pair.area, operations.UserId, today, db, storageRoot, ct);
            if (n is 2 or 4) await AddPeriod(n, 20, n == 4 ? month : month.AddMonths(-1), 5m, true,
                contract, pair.service, pair.area, operations.UserId, today, db, storageRoot, ct);
            var statement = new PaymentStatement { StatementId = Id(n, 9), ContractId = contract.ContractId, PriceListId = Id(n, 4), VolumePeriodId = Id(n, 6),
                BillingPeriod = billMonth.ToString("yyyy-MM"), CustomerNameSnapshot = customer.CustomerName, TaxCodeSnapshot = customer.TaxCode,
                AddressSnapshot = customer.Address, RepresentativeSnapshot = customer.LegalRepresentative, Subtotal = quantity * 100000m,
                TaxAmount = quantity * 10000m, TotalAmount = quantity * 110000m, Status = n == 4 ? PaymentStatus.Approved : PaymentStatus.Draft,
                IsLocked = false, CreatedBy = sales.UserId, CreatedAt = created };
            var hasCodeColumn = await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema='qtkd' AND table_name='payment_statement' AND column_name='payment_statement_code'").SingleAsync(ct) > 0;
            if (hasCodeColumn)
            {
                var statementCode = $"BTT-{today.Year}-81700{n}";
                var status = n == 4 ? "Approved" : "Draft";
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO qtkd.payment_statement (payment_statement_id,payment_statement_code,contract_id,billing_period,price_list_id,volume_period_id,customer_name_snapshot,tax_code_snapshot,address_snapshot,representative_snapshot,subtotal,tax_amount,total_amount,status,created_by,created_at,is_locked,volume_revision) VALUES ({statement.StatementId},{statementCode},{statement.ContractId},{statement.BillingPeriod},{statement.PriceListId},{statement.VolumePeriodId},{statement.CustomerNameSnapshot},{statement.TaxCodeSnapshot},{statement.AddressSnapshot},{statement.RepresentativeSnapshot},{statement.Subtotal},{statement.TaxAmount},{statement.TotalAmount},CAST({status} AS qtkd.payment_status),{statement.CreatedBy},{statement.CreatedAt},{statement.IsLocked},{1})", ct);
            }
            else db.Add(statement);
            await db.SaveChangesAsync(ct);
            if (quantity > 0) db.Add(new PaymentStatementLine { LineId = Id(n, 10), StatementId = Id(n, 9), PriceListLineId = Id(n, 5),
                VolumeLineId = Id(n, 7), Quantity = quantity, UnitPrice = 100000m, Amount = quantity * 100000m });
            // Historical completed signatures establish the signed date; no pending session or email is created.
            foreach (var document in n == 5 ? new[] { contract } : new[] { contract, appendix })
            {
                var attachmentId = Id(n, document == contract ? 30 : 31);
                db.Add(FixtureFile(storageRoot, attachmentId, sales.UserId, created, DocumentRecordType.Contract, document.ContractId, null));
                await db.SaveChangesAsync(ct);
                db.Add(new SigningSession { SigningSessionId = Id(n, document == contract ? 11 : 12), RecordType = DocumentRecordType.Contract,
                    ContractId = document.ContractId, ProviderSessionId = $"seed-exit-{n:00}-{document.DocumentType}", Status = SigningStatus.Succeeded,
                    CompanySignerId = signer.UserId, CompanySignedAt = created, CustomerSignedAt = created.AddMinutes(-1), ResultAt = created,
                    CustomerSignerName = customer.LegalRepresentative, CustomerSignerEmail = "seed-test@example.invalid", SentBy = sales.UserId, SentAt = created.AddMinutes(-2), SignedFileId = attachmentId });
            }
            await db.SaveChangesAsync(ct);
            Console.WriteLine($"ADD {code}: {labels[n - 1]}; {contract.Status}; {start:yyyy-MM-dd}..{end:yyyy-MM-dd}; bảng thanh toán {(n == 4 ? "Approved (chưa có đối soát thu tiền)" : "Draft (không phải công nợ chính thức)")}.");
        }
        await tx.CommitAsync(ct);
    }

    private static async Task AddPeriod(int n, int key, DateOnly month, decimal quantity, bool locked, Contract contract,
        Service service, Area area, Guid actor, DateOnly today, QtkdDbContext db, string storageRoot, CancellationToken ct)
    {
        var date = month.AddDays(Math.Min(9, Math.Max(0, today.Day - 1)));
        var now = date.ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc);
        var period = new VolumePeriod { VolumePeriodId = Id(n, key), ContractId = contract.ContractId, BillingPeriod = month.ToString("yyyy-MM"),
            Status = VolumeStatus.Draft, Revision = 1 };
        db.Add(period);
        await db.SaveChangesAsync(ct);
        if (quantity <= 0) return;
        var line = new VolumeLine { VolumeLineId = Id(n, key + 1), VolumePeriodId = period.VolumePeriodId, ServiceId = service.ServiceId, AreaId = area.AreaId,
            Quantity = quantity, Unit = service.Unit, PerformedAt = now, RecordedBy = actor, RecordedAt = now,
            ConfirmationStatus = "Confirmed", ConfirmedBy = actor, ConfirmedAt = now, Version = 1,
            RecordCode = $"TEST-OUT-{n:00}-{key}", SourceKind = "Document", SourceKey = $"seed-exit-{n:00}-{key}", AreaCodeSnapshot = area.AreaCode, AreaNameSnapshot = area.AreaName };
        db.Add(line);
        await db.SaveChangesAsync(ct);
        var evidenceId = Id(n, key + 100);
        db.Add(FixtureFile(storageRoot, evidenceId, actor, now, DocumentRecordType.VolumeLine, null, line.VolumeLineId));
        await db.SaveChangesAsync(ct);
        db.Add(new VolumeLineVersion { VolumeLineId = line.VolumeLineId, Version = 1, AttachmentId = evidenceId,
            AfterData = JsonSerializer.Serialize(line, Json), ChangedBy = actor, ChangedAt = now });
        if (locked) db.Add(new VolumePeriodVersion { VolumePeriodVersionId = Id(n, key + 2), VolumePeriodId = period.VolumePeriodId, Revision = 1,
            LockedBy = actor, LockedAt = now, Snapshot = JsonSerializer.Serialize(new { lines = new[] { new {
                id = line.VolumeLineId, code = line.RecordCode, periodId = period.VolumePeriodId, contractId = contract.ContractId,
                contractCode = contract.ContractCode, customer = "Khách hàng fixture", billingPeriod = period.BillingPeriod, periodStatus = "Locked",
                serviceId = service.ServiceId, service = service.ServiceName, areaId = area.AreaId, areaCode = area.AreaCode, areaName = area.AreaName,
                quantity, unit = service.Unit, performedAt = now, sourceKind = "Document", sourceKey = line.SourceKey,
                status = "Confirmed", recordedBy = "demo.operations", recordedAt = now, version = 1 } } }, Json) });
        await db.SaveChangesAsync(ct);
        if (locked)
        {
            period.Status = VolumeStatus.Confirmed;
            period.SubmittedRevision = 1;
            period.SubmittedBy = actor;
            period.SubmittedAt = now;
            await db.SaveChangesAsync(ct);
            period.Status = VolumeStatus.Locked;
            period.LockedBy = actor;
            period.LockedAt = now;
            await db.SaveChangesAsync(ct);
        }
    }

    private static Attachment FixtureFile(string root, Guid id, Guid actor, DateTime now, DocumentRecordType kind, Guid? contractId, Guid? lineId)
    {
        Directory.CreateDirectory(root);
        var key = id.ToString("N");
        var path = Path.Combine(root, key);
        if (!File.Exists(path)) File.WriteAllText(path, "<!doctype html><meta charset='utf-8'><h1>SYNTHETIC TEST FIXTURE</h1><p>Dữ liệu giả lập để test. Không phải chữ ký, chứng từ giao dịch hoặc văn bản có giá trị pháp lý.</p>", new System.Text.UTF8Encoding(false));
        return new Attachment { AttachmentId = id, RecordType = kind, ContractId = contractId, VolumeLineId = lineId,
            FileName = "SYNTHETIC-TEST-FIXTURE.html", FilePath = key, ContentType = "text/html", FileSize = new FileInfo(path).Length,
            UploadedBy = actor, UploadedAt = now };
    }
}
