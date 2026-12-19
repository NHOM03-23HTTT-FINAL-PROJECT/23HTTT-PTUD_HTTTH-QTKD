using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.ContractExits;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

/// <summary>
/// End-to-end exit scenarios: real service + real basis repository over an in-memory database seeded with
/// contract, price list, volume periods/snapshots, payment statements and signing data. Today is 08/12/2026.
/// </summary>
public sealed class ContractExitScenarioTests : IDisposable
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly Clock clock = new();
    private readonly Guid contractId = Guid.NewGuid(), storage = Guid.NewGuid(), proof = Guid.NewGuid();
    private readonly Actor legal = new(Guid.NewGuid(), "LegalStaff", Guid.NewGuid(), "Pháp chế");
    private readonly Actor operations = new(Guid.NewGuid(), "OperationsStaff", Guid.NewGuid(), "Khai thác");
    private readonly Actor accountant = new(Guid.NewGuid(), "Accountant", Guid.NewGuid(), "Kế toán");
    private Store store = null!;
    private ContractExitService service = null!;

    public ContractExitScenarioTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.Add(new Service { ServiceId = storage, ServiceCode = "LK", ServiceName = "Lưu kho", Unit = "ngày" });
        db.SaveChanges();
    }

    [Fact]
    public async Task ExitCodesAdvanceSeparatelyByKindAndYear()
    {
        foreach (var code in new[] { "HS-0123456789abcdef0123456789abcdef", "HN-2025-000243", "HN-2026-000003", "CD-2026-000008" })
            db.Add(new ContractExitCase { Id = Guid.NewGuid(), Code = code, ContractId = Guid.NewGuid(), OwnerId = Guid.NewGuid() });
        await db.SaveChangesAsync();
        var repository = new ContractExitRepository(db, new AppendixEffectivity(db, clock), clock);
        Assert.Equal("HN-2026-000004", await repository.NextCode("HN-2026-", CancellationToken.None));
        Assert.Equal("CD-2026-000009", await repository.NextCode("CD-2026-", CancellationToken.None));
        Assert.Equal("HN-2027-000001", await repository.NextCode("HN-2027-", CancellationToken.None));
    }

    // ---------- Data builders ----------

    private void Contract(string kind, ContractStatus status, DateOnly start, DateOnly end, DateOnly effectiveOn, bool signed = true)
    {
        db.Add(new Contract { ContractId = contractId, ContractCode = "HD-EXIT", Title = "Hợp đồng lưu kho", StartDate = start, EndDate = end, Status = status });
        if (signed) db.Add(new SigningSession { SigningSessionId = Guid.NewGuid(), ContractId = contractId, Status = SigningStatus.Succeeded,
            ProviderSessionId = "p", SentAt = new(2026, 11, 1), ResultAt = new(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc) });
        db.SaveChanges();
        store = new Store(db, contractId, new ContractExitCase
        {
            Id = Guid.NewGuid(), Code = "HS-EXIT", ContractId = contractId, OwnerId = Guid.NewGuid(), Kind = kind, Status = "review",
            Title = "Hồ sơ thử nghiệm", RequestingParty = "customer", Reason = "Khách hàng đề nghị",
            RequestedOn = new(2026, 11, 20), EffectiveOn = effectiveOn,
            Tasks =
            [
                new() { Stage = "legal", Status = "in-progress", AssigneeId = legal.Id },
                new() { Stage = "operations", Status = "in-progress", AssigneeId = operations.Id }
            ],
            Files = [new() { Id = proof, Name = "chung-tu.pdf" }]
        });
        service = new ContractExitService(store, new ContractExitBasisRepository(db, new AppendixEffectivity(db, clock), clock), null!, clock);
    }

    private void Termination(DateOnly? effectiveOn = null) =>
        Contract("termination", ContractStatus.Active, new(2026, 1, 1), new(2027, 12, 31), effectiveOn ?? new(2026, 12, 5));

    /// <summary>Price list for "Lưu kho": unit price 100, tax 10%.</summary>
    private Guid Price(DateOnly from, DateOnly to)
    {
        var list = new PriceList { PriceListId = Guid.NewGuid(), PriceListCode = $"BG-{from:MMdd}", ContractId = contractId,
            Status = PriceListStatus.Effective, EffectiveFrom = from, EffectiveTo = to };
        var line = new PriceListLine { LineId = Guid.NewGuid(), PriceListId = list.PriceListId, ContractId = contractId, ServiceId = storage,
            Unit = "ngày", UnitPrice = 100m, TaxRate = 10m, AppliedFrom = from, AppliedTo = to };
        db.AddRange(list, line);
        db.SaveChanges();
        return line.LineId;
    }

    /// <summary>Volume period with one line per (date, quantity); a locked period also gets its snapshot.</summary>
    private (Guid Period, Guid[] Lines) Volume(string month, VolumeStatus status, params (string Date, decimal Quantity)[] lines)
    {
        var period = new VolumePeriod { VolumePeriodId = Guid.NewGuid(), ContractId = contractId, BillingPeriod = month, Revision = 1, Status = status };
        var rows = lines.Select(line => new VolumeLine { VolumeLineId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, ServiceId = storage,
            PublicCode = "SL-" + Guid.NewGuid().ToString("N"), Quantity = line.Quantity, Unit = "ngày", PerformedAt = DateTime.Parse(line.Date + "T01:00:00Z").ToUniversalTime() }).ToArray();
        db.Add(period);
        db.AddRange(rows);
        if (status == VolumeStatus.Locked)
            db.Add(new VolumePeriodVersion { VolumePeriodVersionId = Guid.NewGuid(), VolumePeriodId = period.VolumePeriodId, Revision = 1,
                Snapshot = JsonSerializer.Serialize(new { lines = rows.Select(r => new { id = r.VolumeLineId, serviceId = storage, service = "Lưu kho",
                    quantity = r.Quantity, unit = "ngày", performedAt = r.PerformedAt }) }, Web) });
        db.SaveChanges();
        return (period.VolumePeriodId, rows.Select(r => r.VolumeLineId).ToArray());
    }

    private Guid Statement(string month, Guid period, PaymentStatus status, decimal total, Guid priceLine, Guid[] lines, Guid? original = null)
    {
        var statement = new PaymentStatement { StatementId = Guid.NewGuid(), ContractId = contractId, BillingPeriod = month,
            VolumePeriodId = period, Status = status, TotalAmount = total, OriginalStatementId = original };
        statement.Code = "BTT-TEST-" + statement.StatementId.ToString("N");
        db.Add(statement);
        foreach (var line in lines)
        {
            var quantity = db.Set<VolumeLine>().Single(v => v.VolumeLineId == line).Quantity;
            db.Add(new PaymentStatementLine { LineId = Guid.NewGuid(), StatementId = statement.StatementId, PriceListLineId = priceLine,
                VolumeLineId = line, Quantity = quantity, UnitPrice = 100m, Amount = quantity * 100m });
        }
        db.SaveChanges();
        return statement.StatementId;
    }

    // ---------- Workflow helpers ----------

    private Task Act(Actor actor, string stage, string action, object? result, string note = "Đã kiểm tra") =>
        service.Act(actor, store.Request.Code, stage, new(store.Request.Version, action, null, note,
            result is null ? null : JsonSerializer.SerializeToElement(result, Web), null, null), default);

    /// <summary>Confirms against the current basis version, as the UI does after loading the basis.</summary>
    private async Task Confirm(Actor actor, string stage, object result, string action = "confirm")
    {
        var basis = await service.Basis(actor, store.Request.Code, stage, default);
        await service.Act(actor, store.Request.Code, stage,
            new(store.Request.Version, action, null, "Đã kiểm tra", JsonSerializer.SerializeToElement(result, Web), basis.Version, null), default);
    }

    private async Task<string> Rejected(Actor actor, string stage, object result) =>
        (await Assert.ThrowsAsync<BusinessException>(() => Confirm(actor, stage, result))).Code;

    private static readonly object LegalResult = new
    {
        clause = "Điều 9.2", violatingParty = "customer", responsibleParty = "customer",
        obligation = new[] { "termination-fee" }, calculationBasis = "1 tháng phí dịch vụ"
    };

    private async Task ReachAccounting(object operationsResult)
    {
        await Confirm(legal, "legal", LegalResult);
        await Confirm(operations, "operations", operationsResult);
        var task = store.Request.Tasks.Single(t => t.Stage == "accounting");
        task.AssigneeId = accountant.Id;
        task.Status = "in-progress";
    }

    private async Task<JsonElement> AccountingData() =>
        JsonSerializer.SerializeToElement((await service.Basis(accountant, store.Request.Code, "accounting", default)).Data, Web);

    private static object Settled(string stop = "2026-12-05") => new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = stop, volumeDisposition = "settled", settlementBasis = "Chốt đến ngày ngừng" };
    private static readonly object Supplemental = new
    {
        preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-05", volumeDisposition = "supplemental", settlementBasis = "Chưa khóa đủ",
        supplementalDeadline = "2026-12-31", supplementalResponsible = "company"
    };
    private static object Resolution(Guid id, string key, string disposition) => disposition == "supplemental"
        ? new Dictionary<string, object> { [key] = id, ["disposition"] = disposition, ["basis"] = "Chờ đối soát", ["deadline"] = "2026-12-31", ["responsible"] = "company" }
        : new Dictionary<string, object> { [key] = id, ["disposition"] = disposition, ["basis"] = "Đối soát ngày 08/12" };

    private object Accounting(object[] periods, object[] statements, object[] selected, bool settleUnbilled, decimal debt = 0) => new
    {
        periodResolutions = periods, statementResolutions = statements, selectedStatements = selected, settleUnbilled,
        outstandingDebt = debt, noCharges = true, noChargesBasis = "Pháp chế: không phát sinh phí ngoài sản lượng"
    };

    private decimal Saved(string key) =>
        JsonDocument.Parse(store.Request.Tasks.Single(t => t.Stage == "accounting").Result!).RootElement.GetProperty(key).GetDecimal();

    [Fact]
    public void Chief_accountant_manages_the_accounting_stage_and_accountants_only_handle_it()
    {
        var department = Guid.NewGuid();
        var chief = new Actor(Guid.NewGuid(), "AccountingManager", department, "Kế toán trưởng", department);

        Assert.Equal("accounting", ContractExitService.ManagedStage(chief));
        Assert.Null(ContractExitService.StaffStage(chief));
        Assert.Null(ContractExitService.ManagedStage(accountant));
        Assert.Equal("accounting", ContractExitService.StaffStage(accountant));
    }

    // ---------- Khai thác: chấm dứt ----------

    [Fact] // K1: chưa có sản lượng nào → "Không phát sinh" được chấp nhận.
    public async Task K1_none_without_volume_is_accepted()
    {
        Termination();
        await Confirm(operations, "operations", new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-05", volumeDisposition = "none", settlementBasis = "Chưa triển khai dịch vụ" });
        Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
    }

    [Fact] // K2: có sản lượng 20/11 → không được chọn "Không phát sinh".
    public async Task K2_none_with_volume_is_rejected()
    {
        Termination();
        Volume("2026-11", VolumeStatus.Draft, ("2026-11-20", 3m));
        Assert.Equal("CONTRACT_EXIT_VOLUME_ACTIVITY_EXISTS",
            await Rejected(operations, "operations", new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-05", volumeDisposition = "none", settlementBasis = "x" }));
    }

    [Fact] // K3: kỳ 11 và 12 đều đã khóa, ngày ngừng 05/12 đã qua → "Đã chốt toàn bộ" được chấp nhận.
    public async Task K3_settled_with_all_periods_locked_is_accepted()
    {
        Termination();
        Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        await Confirm(operations, "operations", Settled());
        Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
    }

    [Fact] // K4: kỳ 12 khóa nhưng kỳ 11 còn sản lượng chưa khóa → bị từ chối.
    public async Task K4_settled_with_earlier_unlocked_period_is_rejected()
    {
        Termination();
        Volume("2026-11", VolumeStatus.Confirmed, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        Assert.Equal("CONTRACT_EXIT_VOLUME_NOT_SETTLED", await Rejected(operations, "operations", Settled()));
    }

    [Fact] // K5: ngừng dịch vụ sớm hơn ngày chấm dứt toàn bộ thuộc phạm vi phụ lục, không phải hồ sơ này.
    public async Task K5_partial_stop_before_total_termination_is_rejected()
    {
        Termination(new(2026, 12, 25));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        Assert.Equal("CONTRACT_EXIT_SCOPE_REQUIRED", await Rejected(operations, "operations", Settled("2026-12-20")));
    }

    [Fact] // K6: cùng dữ liệu K4/K5 nhưng chọn "Quyết toán bổ sung" có hạn và bên phụ trách → được chấp nhận.
    public async Task K6_supplemental_is_accepted_when_volume_is_not_final()
    {
        Termination();
        Volume("2026-11", VolumeStatus.Confirmed, ("2026-11-20", 3m));
        await Confirm(operations, "operations", Supplemental);
        Assert.Equal("confirmed", store.Request.Tasks.Single(t => t.Stage == "operations").Status);
    }

    [Fact] // K7: ngày ngừng sau ngày chấm dứt → thiếu phạm vi hợp lệ.
    public async Task K7_stop_after_effective_date_is_rejected()
    {
        Termination();
        Assert.Equal("CONTRACT_EXIT_SCOPE_REQUIRED", await Rejected(operations, "operations", Settled("2026-12-06")));
    }

    // ---------- Pháp chế ----------

    [Fact] // P1: Pháp chế yêu cầu đàm phán → hồ sơ "Đang đàm phán", Kế toán chưa mở; Kinh doanh ghi kết quả → Pháp chế xác nhận → mở Kế toán.
    public async Task P1_negotiation_keeps_accounting_closed_until_recorded()
    {
        Termination();
        await Confirm(operations, "operations", Supplemental);
        await Act(legal, "legal", "negotiate", null, "Hợp đồng chưa có điều khoản bồi thường");
        Assert.Equal("negotiating", store.Request.Status);
        Assert.DoesNotContain(store.Request.Tasks, t => t.Stage == "accounting");
        var round = JsonDocument.Parse(store.Request.Negotiations).RootElement[0].GetProperty("id").GetGuid();
        await service.RecordNegotiation(new(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Kinh doanh"), store.Request.Code, round,
            new(store.Request.Version, "agreed", "Khách hàng bồi thường 50% chi phí", "Đồng ý qua email 07/12", [proof]), default);
        Assert.Equal("review", store.Request.Status);
        await Confirm(legal, "legal", LegalResult);
        Assert.Equal("accounting", store.Request.Status);
    }

    [Fact] // P2: chọn miễn trừ nhưng không ghi căn cứ → bị từ chối.
    public async Task P2_exemption_requires_basis()
    {
        Termination();
        Assert.Equal("CONTRACT_EXIT_LEGAL_RESULT_REQUIRED", await Rejected(legal, "legal", new
        {
            clause = "Điều 12", responsibleParty = "none", obligation = new[] { "exemption" }, calculationBasis = "Bất khả kháng"
        }));
    }

    // ---------- Kế toán: chấm dứt ----------

    [Fact] // A1: Kế toán chưa thể tiếp nhận khi Pháp chế/Khai thác chưa xác nhận.
    public async Task A1_accounting_waits_for_both_confirmations()
    {
        Termination();
        store.Request.Tasks.Add(new() { Stage = "accounting", Status = "in-progress", AssigneeId = accountant.Id });
        var error = await Assert.ThrowsAsync<BusinessException>(() => Act(accountant, "accounting", "save", new { }));
        Assert.Equal("CONTRACT_EXIT_WAITING_FOR_CONFIRMATION", error.Code);
    }

    [Fact] // A2: có bảng giá phủ cả 2 kỳ, chưa lập bảng thanh toán → tự tính (3+2) × 100 × 1,1 = 550.
    public async Task A2_unbilled_volume_with_price_is_auto_calculated()
    {
        Termination();
        Price(new(2026, 1, 1), new(2027, 12, 31));
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        var december = Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        await ReachAccounting(Settled());
        var data = await AccountingData();
        Assert.Equal(550m, data.GetProperty("unbilledTotal").GetDecimal());
        await Confirm(accountant, "accounting", Accounting(
            [Resolution(november.Period, "volumePeriodId", "payable"), Resolution(december.Period, "volumePeriodId", "payable")], [], [], true));
        Assert.Equal("ready", store.Request.Status);
        Assert.Equal(550m, Saved("totalReceivable"));
    }

    [Fact] // Sau khi đủ xác nhận: trình Giám đốc → văn bản chấm dứt chỉ có bước Giám đốc; ký xong và qua ngày chấm dứt thì hợp đồng "Đã chấm dứt".
    public async Task Ready_termination_goes_to_board_then_ends_contract_after_signing()
    {
        Termination(new(2026, 12, 8));
        Price(new(2026, 1, 1), new(2027, 12, 31));
        Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        await ReachAccounting(Settled("2026-12-08"));
        var periods = db.Set<VolumePeriod>().Select(p => p.VolumePeriodId).ToArray();
        await Confirm(accountant, "accounting", Accounting(periods.Select(p => Resolution(p, "volumePeriodId", "payable")).ToArray(), [], [], true));
        var owner = new Actor(store.Request.OwnerId, "SalesStaff", Guid.NewGuid(), "Kinh doanh");
        db.Add(new QTKD.Domain.Identity.UserAccount { UserId = owner.Id, Username = "sales", CompanyEmail = "sales@example.invalid",
            FullName = "Kinh doanh", PasswordHash = "x", Role = QTKD.Domain.Identity.UserRole.SalesStaff });
        var board = new QTKD.Domain.Identity.Department { DepartmentId = Guid.NewGuid(), Code = "BGD", DepartmentName = "Ban Giám đốc" };
        var deputy = new QTKD.Domain.Identity.UserAccount { UserId = Guid.NewGuid(), Username = "deputy", CompanyEmail = "deputy@example.invalid",
            FullName = "Phó Giám đốc", PasswordHash = "x", Role = QTKD.Domain.Identity.UserRole.BoardMember, DepartmentId = board.DepartmentId,
            Status = QTKD.Domain.Identity.UserStatus.Active, MustChangePassword = false };
        db.AddRange(board, deputy, new QTKD.Domain.Identity.RolePermission { Role = QTKD.Domain.Identity.UserRole.BoardMember, PermissionCode = "approvals.approve" });
        db.Add(store.Request);
        db.SaveChanges();

        await service.SubmitApproval(owner, store.Request.Code, store.Request.Version, default);
        var document = db.Contracts.Single(c => c.ContractId == store.Request.DocumentId);
        Assert.Equal(ContractDocumentType.TerminationRecord, document.DocumentType);
        Assert.Equal(ContractStatus.UnderReview, document.Status);
        Assert.Equal(contractId, document.ParentContractId);
        Assert.Contains("Điều 9.2", document.Content);
        Assert.Contains("550 đ", document.Content);
        var round = db.Set<ApprovalRound>().Single(r => r.ContractId == document.ContractId);
        Assert.Contains("\"BoardMember\"]", round.RecordSnapshot);
        Assert.Equal(deputy.UserId, db.Set<ApprovalStep>().Single(s => s.RoundId == round.RoundId).AssigneeId);
        Assert.Equal("CONTRACT_EXIT_IN_APPROVAL", (await Assert.ThrowsAsync<BusinessException>(() =>
            Act(accountant, "accounting", "reopen", null))).Code);

        var effectivity = new AppendixEffectivity(db, clock);
        Assert.Equal(new DateOnly(2027, 12, 31), await effectivity.EffectiveEndAsync(contractId, new(2026, 12, 8), default));
        document.Status = ContractStatus.Signed;
        db.SaveChanges();
        Assert.Equal(new DateOnly(2026, 12, 8), await effectivity.EffectiveEndAsync(contractId, new(2026, 12, 8), default));
        await new ContractLifecycle(db, effectivity, new QTKD.Infrastructure.Repositories.Contracts.ContractRenewalRepository(db, effectivity, clock), clock).Run(default);
        db.ChangeTracker.Clear();
        Assert.Equal(ContractStatus.Terminated, db.Contracts.Single(c => c.ContractId == contractId).Status);
        Assert.Equal(PriceListStatus.Expired, db.Set<PriceList>().Single(p => p.ContractId == contractId).Status);
        Assert.Equal(ContractStatus.Signed, db.Contracts.Single(c => c.ContractId == document.ContractId).Status);
    }

    [Fact] // A3: không có bảng giá → không tự tính được; bật tính tự động bị từ chối, chọn "Chờ quyết toán bổ sung" thì được.
    public async Task A3_missing_price_forces_supplemental()
    {
        Termination();
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        await ReachAccounting(Settled());
        Assert.Equal(JsonValueKind.Null, (await AccountingData()).GetProperty("unbilledTotal").ValueKind);
        Assert.Equal("CONTRACT_EXIT_BASIS_UNAVAILABLE", await Rejected(accountant, "accounting",
            Accounting([Resolution(november.Period, "volumePeriodId", "payable")], [], [], true)));
        await Confirm(accountant, "accounting", Accounting([Resolution(november.Period, "volumePeriodId", "supplemental")], [], [], false));
        Assert.Equal("ready", store.Request.Status);
        Assert.Equal(0m, Saved("totalReceivable"));
    }

    [Fact] // A4: bảng giá chỉ hiệu lực từ 01/12 → kỳ 11 thiếu đơn giá nên không tự tính cả hợp đồng.
    public async Task A4_price_gap_in_earlier_period_blocks_auto_calculation()
    {
        Termination();
        Price(new(2026, 12, 1), new(2027, 12, 31));
        Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        await ReachAccounting(Settled());
        var data = await AccountingData();
        Assert.Equal(JsonValueKind.Null, data.GetProperty("unbilledTotal").ValueKind);
        Assert.Contains(data.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("đơn giá"));
    }

    [Fact] // A5: kỳ 11 đã có bảng thanh toán phát hành (330) còn phải thu; kỳ 12 chưa lập bảng (220) → tổng 550, không tính trùng.
    public async Task A5_issued_statement_plus_unbilled_period()
    {
        Termination();
        var priceLine = Price(new(2026, 1, 1), new(2027, 12, 31));
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        var december = Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        var issued = Statement("2026-11", november.Period, PaymentStatus.Issued, 330m, priceLine, november.Lines);
        await ReachAccounting(Settled());
        var data = await AccountingData();
        Assert.Equal(220m, data.GetProperty("unbilledTotal").GetDecimal());
        await Confirm(accountant, "accounting", Accounting(
            [Resolution(november.Period, "volumePeriodId", "completed"), Resolution(december.Period, "volumePeriodId", "payable")],
            [Resolution(issued, "statementId", "payable")],
            [new { statementId = issued, amount = 330m, basis = "Chưa thanh toán", attachmentId = proof }], true));
        Assert.Equal(550m, Saved("totalReceivable"));
    }

    [Fact] // A6: bảng thanh toán kỳ 11 đang trình duyệt → sản lượng kỳ 11 không bị tính tự động lần nữa; bảng không được chọn phải thu.
    public async Task A6_in_progress_statement_is_not_double_charged()
    {
        Termination(new(2026, 11, 30));
        var priceLine = Price(new(2026, 1, 1), new(2027, 12, 31));
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        var submitted = Statement("2026-11", november.Period, PaymentStatus.Submitted, 330m, priceLine, november.Lines);
        await ReachAccounting(Settled("2026-11-30"));
        var data = await AccountingData();
        Assert.Equal(0m, data.GetProperty("unbilledTotal").GetDecimal());
        Assert.Empty(data.GetProperty("unbilledPeriodIds").EnumerateArray());
        Assert.Contains(await Rejected(accountant, "accounting", Accounting(
            [Resolution(november.Period, "volumePeriodId", "completed")], [Resolution(submitted, "statementId", "payable")],
            [new { statementId = submitted, amount = 330m, basis = "x", attachmentId = proof }], false)),
            new[] { "CONTRACT_EXIT_STATEMENT_INVALID", "CONTRACT_EXIT_RESOLUTION_INVALID" });
        await Confirm(accountant, "accounting", Accounting(
            [Resolution(november.Period, "volumePeriodId", "completed")], [Resolution(submitted, "statementId", "supplemental")], [], false));
        Assert.Equal("ready", store.Request.Status);
    }

    [Fact] // A7: bảng gốc và bảng điều chỉnh cùng kỳ không được tính phải thu cả hai.
    public async Task A7_original_and_revision_cannot_both_be_charged()
    {
        Termination(new(2026, 11, 30));
        var priceLine = Price(new(2026, 1, 1), new(2027, 12, 31));
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        var original = Statement("2026-11", november.Period, PaymentStatus.Issued, 330m, priceLine, []);
        var revision = Statement("2026-11", november.Period, PaymentStatus.Issued, 300m, priceLine, november.Lines, original);
        await ReachAccounting(Settled("2026-11-30"));
        Assert.Equal("CONTRACT_EXIT_DUPLICATE_STATEMENT_FAMILY", await Rejected(accountant, "accounting", Accounting(
            [Resolution(november.Period, "volumePeriodId", "completed")],
            [Resolution(original, "statementId", "payable"), Resolution(revision, "statementId", "payable")],
            [new { statementId = original, amount = 330m, basis = "x", attachmentId = proof }, new { statementId = revision, amount = 300m, basis = "x", attachmentId = proof }], false)));
    }

    [Fact] // A8: kỳ 12 mở nhưng chưa có dòng sản lượng → không chặn tính tự động kỳ 11.
    public async Task A8_empty_open_period_does_not_block_calculation()
    {
        Termination();
        Price(new(2026, 1, 1), new(2027, 12, 31));
        Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Draft);
        await ReachAccounting(Supplemental);
        Assert.Equal(330m, (await AccountingData()).GetProperty("unbilledTotal").GetDecimal());
    }

    [Fact] // A9: Khai thác đã chốt, sau đó kỳ 11 bị mở khóa → Kế toán bị chặn.
    public async Task A9_unlocking_after_operations_confirmation_blocks_accounting()
    {
        Termination();
        var november = Volume("2026-11", VolumeStatus.Locked, ("2026-11-20", 3m));
        Volume("2026-12", VolumeStatus.Locked, ("2026-12-03", 2m));
        await ReachAccounting(Settled());
        db.Set<VolumePeriod>().Single(p => p.VolumePeriodId == november.Period).Status = VolumeStatus.Confirmed;
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Basis(accountant, store.Request.Code, "accounting", default));
        Assert.Contains(error.Code, new[] { "CONTRACT_EXIT_VOLUME_NOT_SETTLED", "CONTRACT_EXIT_BASIS_CHANGED" });
    }

    [Fact] // A10: công nợ khác > 0 cần chiều công nợ và chứng từ; bằng 0 thì không.
    public async Task A10_other_debt_requires_side_and_proof_only_when_positive()
    {
        Termination();
        await ReachAccounting(new { preparationReviewed = true, preparationItems = Array.Empty<object>(), stopServiceOn = "2026-12-05", volumeDisposition = "none", settlementBasis = "Chưa triển khai" });
        Assert.Equal("CONTRACT_EXIT_DEBT_EVIDENCE_REQUIRED", await Rejected(accountant, "accounting", Accounting([], [], [], false, 500m)));
        await Confirm(accountant, "accounting", new
        {
            outstandingDebt = 500m, debtSide = "payable", debtAttachmentId = proof, additionalDebtBasis = "Tiền cọc",
            charges = new[] { new { kind = "termination-fee", side = "receivable", amount = 1000m, basis = "Điều 9.2", dueOn = "2026-12-20" } }
        });
        Assert.Equal(1000m, Saved("totalReceivable"));
        Assert.Equal(500m, Saved("totalPayable"));
    }

    // ---------- Hủy ngang ----------

    private void Cancellation(bool signed = true) =>
        Contract("cancellation", ContractStatus.Signed, new(2027, 1, 1), new(2027, 12, 31), new(2026, 12, 20), signed);

    [Fact] // H1: chi phí có chứng từ trong khoảng ngày ký (01/11) → hôm nay → Kế toán xác nhận phí hủy.
    public async Task H1_cancellation_costs_flow_to_accounting()
    {
        Cancellation();
        await Confirm(legal, "legal", new { clause = "Điều 10", responsibleParty = "customer", obligation = new[] { "cancellation-fee" }, calculationBasis = "Chi phí thực tế" });
        await Confirm(operations, "operations", new { preparationReviewed = true, preparationItems = Array.Empty<object>(), costs = new[] { new { description = "Điều động xe nâng", amount = 2000000m, date = "2026-11-15", attachmentId = proof } } });
        var task = store.Request.Tasks.Single(t => t.Stage == "accounting");
        task.AssigneeId = accountant.Id;
        task.Status = "in-progress";
        await Confirm(accountant, "accounting", new { charges = new[] { new { kind = "cancellation-fee", side = "receivable", amount = 2000000m, basis = "Theo chi phí Khai thác", dueOn = "2026-12-30" } } });
        Assert.Equal(2000000m, Saved("totalReceivable"));
    }

    [Theory] // H2: chi phí trước ngày ký / sau hôm nay / thiếu chứng từ đều bị từ chối.
    [InlineData("2026-10-30", true)]
    [InlineData("2026-12-10", true)]
    [InlineData("2026-11-15", false)]
    public async Task H2_invalid_cancellation_costs_are_rejected(string date, bool withProof)
    {
        Cancellation();
        Assert.Equal("CONTRACT_EXIT_INVALID_COST", await Rejected(operations, "operations",
            new { preparationReviewed = true, preparationItems = Array.Empty<object>(), costs = new[] { new { description = "Chi phí", amount = 100m, date, attachmentId = withProof ? proof : Guid.Empty } } }));
    }

    [Fact] // H3: hợp đồng không có phiên ký hoàn tất → Khai thác chưa thể xác nhận.
    public async Task H3_cancellation_without_signing_record_cannot_confirm()
    {
        Cancellation(signed: false);
        Assert.Equal("CONTRACT_EXIT_BASIS_UNAVAILABLE", await Rejected(operations, "operations", new { preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true }));
    }

    [Fact] // H4: hồ sơ hủy ngang không được dùng "Phí chấm dứt trước hạn".
    public async Task H4_cancellation_rejects_termination_fee()
    {
        Cancellation();
        await Confirm(legal, "legal", LegalResult);
        await Confirm(operations, "operations", new { preparationReviewed = true, preparationItems = Array.Empty<object>(), noCosts = true });
        var task = store.Request.Tasks.Single(t => t.Stage == "accounting");
        task.AssigneeId = accountant.Id;
        task.Status = "in-progress";
        Assert.Equal("CONTRACT_EXIT_INVALID_CHARGE", await Rejected(accountant, "accounting",
            new { charges = new[] { new { kind = "termination-fee", side = "receivable", amount = 0m, basis = "x" } } }));
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 3, 0, 0, TimeSpan.Zero);
    }

    private sealed class Store(QtkdDbContext db, Guid contractId, ContractExitCase request) : IContractExitRepository
    {
        public ContractExitCase Request { get; } = request;
        public Task<T> Transaction<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<string> NextCode(string prefix, CancellationToken ct) => Task.FromResult(prefix + "000001");
        public Task<ContractExitParent> Parent(string code, bool locked, CancellationToken ct) => Parent(contractId, locked, ct);
        public async Task<ContractExitParent> Parent(Guid id, bool locked, CancellationToken ct)
        {
            var contract = await db.Contracts.AsNoTracking().SingleAsync(c => c.ContractId == id, ct);
            var signed = await db.Set<SigningSession>().AnyAsync(s => s.ContractId == id && s.Status == SigningStatus.Succeeded, ct);
            return new(id, contract.ContractCode, contract.Title, "Khách hàng A", Request.OwnerId, contract.Status.ToString().ToLowerInvariant(),
                1, contract.StartDate, contract.EndDate, signed ? new DateOnly(2026, 11, 1) : null, null);
        }
        public Task<ContractExitCase> Find(string code, bool locked, CancellationToken ct) => Task.FromResult(Request);
        public Task<ContractExitCase?> Open(Guid id, CancellationToken ct) => Task.FromResult<ContractExitCase?>(Request);
        public Task<IReadOnlyList<ContractExitCase>> List(Actor actor, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContractExitCase>>([Request]);
        public Task<IReadOnlyList<ContractExitCandidate>> Candidates(Actor actor, string stage, CancellationToken ct) => Task.FromResult<IReadOnlyList<ContractExitCandidate>>([]);
        public Task NotifyStage(ContractExitCase request, string stage, CancellationToken ct) => Task.CompletedTask;
        private readonly ContractExitRepository real = new(db, new AppendixEffectivity(db, new Clock()), new Clock());
        public Task<ContractExitDocument?> Document(Guid? id, CancellationToken ct) => real.Document(id, ct);
        public Task SubmitDocument(ContractExitCase request, Actor actor, string title, string content, decimal value, CancellationToken ct) =>
            real.SubmitDocument(request, actor, title, content, value, ct);
        public void Notify(ContractExitCase request, Guid recipient, string content) { }
        public void Audit(ContractExitCase request, Actor actor, string action) { }
        public void Add(ContractExitCase request) => throw new NotSupportedException();
        public Task Save(CancellationToken ct) => db.SaveChangesAsync(ct);
    }
}
