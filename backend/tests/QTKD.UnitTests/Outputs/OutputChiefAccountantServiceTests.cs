using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Outputs;
using QTKD.Application.Features.Payments;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Outputs;

public sealed class OutputChiefAccountantServiceTests
{
    private static readonly Guid AccountingDept = Guid.NewGuid();
    private static readonly Actor ChiefAccountant = new(Guid.NewGuid(), nameof(UserRole.AccountingManager), AccountingDept, "Kế toán trưởng", AccountingDept);
    private static readonly Actor Accountant = new(Guid.NewGuid(), nameof(UserRole.Accountant), AccountingDept, "Nhân viên Kế toán", null);
    private static readonly Actor OperationsManager = new(Guid.NewGuid(), nameof(UserRole.OperationsManager), Guid.NewGuid(), "Trưởng phòng KT", null);

    [Fact]
    public async Task VersionDetail_RejectsWorkingDataForChiefAccountant_AndRespectsPaymentsPermission()
    {
        var repo = new FakeHistoryRepository();
        var service = CreateOutputService(repo);

        // Working data (version == null) is forbidden for both Accountant and AccountingManager
        var workingChief = await Assert.ThrowsAsync<BusinessException>(() =>
            service.VersionDetail(ChiefAccountant, repo.PeriodId, null, null, CancellationToken.None));
        Assert.Equal(403, workingChief.Status);

        var workingAccountant = await Assert.ThrowsAsync<BusinessException>(() =>
            service.VersionDetail(Accountant, repo.PeriodId, null, null, CancellationToken.None));
        Assert.Equal(403, workingAccountant.Status);

        // With payments.view: Chief Accountant reads locked snapshot + scoped payments, but no unlock requests
        repo.HasPaymentsView = true;
        var detail = await service.VersionDetail(ChiefAccountant, repo.PeriodId, repo.VersionId, null, CancellationToken.None);
        Assert.False(detail.PaymentsRestricted);
        Assert.Single(detail.Payments);
        Assert.Equal(repo.PaymentId, detail.Payments[0].Id);
        Assert.Empty(detail.Requests);
        Assert.Null(detail.Changes.Single().UnlockId); // UnlockId scrubbed when viewer cannot view unlock history

        var paymentRef = await service.HistoryPayment(ChiefAccountant, repo.PeriodId, repo.VersionId, null, repo.PaymentId, CancellationToken.None);
        Assert.Equal(repo.PaymentId, paymentRef.Payment.Id);
        Assert.Equal(2, paymentRef.CurrentRevision);

        // Without payments.view: Chief Accountant gets PaymentsRestricted=true and 403 on HistoryPayment
        repo.HasPaymentsView = false;
        var restricted = await service.VersionDetail(ChiefAccountant, repo.PeriodId, repo.VersionId, null, CancellationToken.None);
        Assert.True(restricted.PaymentsRestricted);
        Assert.Empty(restricted.Payments);

        var payDenied = await Assert.ThrowsAsync<BusinessException>(() =>
            service.HistoryPayment(ChiefAccountant, repo.PeriodId, repo.VersionId, null, repo.PaymentId, CancellationToken.None));
        Assert.Equal(403, payDenied.Status);

        // Non-accounting role gets 403 on HistoryPayment even if HasPaymentsView were true
        repo.HasPaymentsView = true;
        var opsDenied = await Assert.ThrowsAsync<BusinessException>(() =>
            service.HistoryPayment(OperationsManager, repo.PeriodId, repo.VersionId, null, repo.PaymentId, CancellationToken.None));
        Assert.Equal(403, opsDenied.Status);
    }

    [Fact]
    public async Task ChiefAccountant_CannotRecordAdjustSubmitLockUnlockOrHoldVolumes()
    {
        var repo = new FakeHistoryRepository();
        var service = CreateOutputService(repo);
        var lineId = repo.LineId;
        var periodId = repo.PeriodId;
        var unlockId = Guid.NewGuid();
        var draft = new OutputEntry(Guid.NewGuid(), "2027-03", [new OutputDraft(Guid.NewGuid(), null, 10m, "TEU", DateTimeOffset.UtcNow, "SRC-1")]);
        var adjustment = new OutputAdjustment(Guid.NewGuid(), null, 12m, "TEU", DateTimeOffset.UtcNow, 1, "Thử sửa");

        await AssertForbidden(() => service.InputOptions(ChiefAccountant, new OutputInputQuery(null, null), null, CancellationToken.None));
        await AssertForbidden(() => service.Check(ChiefAccountant, draft, [null], CancellationToken.None));
        await AssertForbidden(() => service.Create(ChiefAccountant, draft, [null], CancellationToken.None));
        await AssertForbidden(() => service.Adjust(ChiefAccountant, lineId, adjustment, null, CancellationToken.None));
        await AssertForbidden(() => service.DraftVersion(ChiefAccountant, null, CancellationToken.None));
        await AssertForbidden(() => service.Periods(ChiefAccountant, includePreparation: true, CancellationToken.None));
        await AssertForbidden(() => service.PeriodsPage(ChiefAccountant, new OutputPeriodFilter(Paged: true, IncludePreparation: true), CancellationToken.None));
        await AssertForbidden(() => service.Review(ChiefAccountant, periodId, new OutputReview(1, null), "submit", CancellationToken.None));
        await AssertForbidden(() => service.Review(ChiefAccountant, periodId, new OutputReview(1, "Lý do"), "return", CancellationToken.None));
        await AssertForbidden(() => service.Review(ChiefAccountant, periodId, new OutputReview(1, null), "lock", CancellationToken.None));
        await AssertForbidden(() => service.UnlockDraftVersion(ChiefAccountant, periodId, CancellationToken.None));
        await AssertForbidden(() => service.UnlockPreview(ChiefAccountant, periodId, CancellationToken.None));
        await AssertForbidden(() => service.UnlockImpact(ChiefAccountant, periodId, new OutputUnlockSelection(repo.VersionId, [lineId]), CancellationToken.None));
        await AssertForbidden(() => service.SubmitUnlock(ChiefAccountant, periodId, new OutputUnlockForm(repo.VersionId, [lineId], "d", "r", "b", "s", "i", "t"), [], CancellationToken.None));
        await AssertForbidden(() => service.DecideUnlock(ChiefAccountant, unlockId, new OutputUnlockDecision(true, "ok"), CancellationToken.None));
        await AssertForbidden(() => service.OpenUnlock(ChiefAccountant, unlockId, CancellationToken.None));
        await AssertForbidden(() => service.RelockPreview(ChiefAccountant, unlockId, CancellationToken.None));
        await AssertForbidden(() => service.Relock(ChiefAccountant, unlockId, 1, CancellationToken.None));
        await AssertForbidden(() => service.CurrentHold(ChiefAccountant, lineId, CancellationToken.None));
        await AssertForbidden(() => service.StartHold(ChiefAccountant, lineId, new OutputHoldForm("Lý do", "Ca", null), CancellationToken.None));
        await AssertForbidden(() => service.FinishHold(ChiefAccountant, lineId, new OutputHoldConclusion("Kết luận", "Căn cứ", false), CancellationToken.None));

        Assert.Equal(0, repo.WriteCount);
    }

    [Fact]
    public async Task PaymentService_VolumeConfirmation_RejectsChiefAccountantDirectlyAtServiceLayer()
    {
        var repo = new FakePaymentVolumeRepository();
        var service = new PaymentService(repo, TimeProvider.System);

        await AssertForbidden(() => service.VolumeQueue(ChiefAccountant, new PaymentVolumeQuery(), CancellationToken.None));
        await AssertForbidden(() => service.VolumeReview(ChiefAccountant, "BTT-2027-001", CancellationToken.None));
        await AssertForbidden(() => service.ConfirmVolume(ChiefAccountant, "BTT-2027-001", new PaymentVolumeConfirm(1), CancellationToken.None));
        await AssertForbidden(() => service.ReportVolume(ChiefAccountant, "BTT-2027-001", new PaymentVolumeReport(1, "Sai lệch", [Guid.NewGuid()]), CancellationToken.None));
        await AssertForbidden(() => service.ReportVolume(ChiefAccountant, "BTT-2027-001", new PaymentVolumeReport(1, "", []), CancellationToken.None));

        Assert.Equal(0, repo.WriteCalls);
        Assert.Equal(0, repo.ReconciliationReads);
    }

    private static async Task AssertForbidden(Func<Task> action)
    {
        var ex = await Assert.ThrowsAsync<BusinessException>(action);
        Assert.Equal("FORBIDDEN", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    private static OutputService CreateOutputService(FakeHistoryRepository repo) =>
        new(repo, new FakeStorage(), new FakeAudit(), TimeProvider.System);

    private sealed class FakeHistoryRepository : IOutputRepository
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public Guid PeriodId { get; } = Guid.NewGuid();
        public Guid VersionId { get; } = Guid.NewGuid();
        public Guid LineId { get; } = Guid.NewGuid();
        public Guid PaymentId { get; } = Guid.NewGuid();
        public Guid UnlockId { get; } = Guid.NewGuid();
        public bool HasPaymentsView { get; set; } = true;
        public int WriteCount { get; private set; }

        public Task<string> HistoryAccess(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) =>
            Task.FromResult("Locked");

        public Task<OutputLockedVersion[]> LockedVersions(Guid period, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null) =>
            Task.FromResult(new[]
            {
                new OutputLockedVersion(VersionId, 2, DateTime.UtcNow, "Trưởng phòng KT") { IsRelock = true },
            });

        public Task<Guid[]> VisibleHistoryLines(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) =>
            Task.FromResult(new[] { LineId });

        public Task<string> LockedSnapshot(Guid period, Guid version, CancellationToken ct)
        {
            var line = new OutputListItem(LineId, "SL-2027-000001", PeriodId, "HD-001", "Khách hàng A", "2027-03", "Locked",
                Guid.NewGuid(), "Bốc xếp", null, null, null, 25m, "TEU", DateTime.UtcNow, "Document", "K1", "Confirmed", "NV", DateTime.UtcNow, 2, null, null);
            return Task.FromResult(JsonSerializer.Serialize(new { lines = new[] { line } }, Json));
        }

        public Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct) =>
            Task.FromResult(new Dictionary<Guid, string> { [LineId] = "SL-2027-000001" });

        public Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct)
        {
            using var before = JsonDocument.Parse("""{"quantity":20}""");
            using var after = JsonDocument.Parse("""{"quantity":25}""");
            return Task.FromResult(new[]
            {
                new OutputVersionChange(LineId, 2, before.RootElement.Clone(), after.RootElement.Clone(),
                    "Điều chỉnh sau mở khóa", "NV KT", DateTime.UtcNow, Guid.NewGuid(), UnlockId),
            });
        }

        public Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct) =>
            Task.FromResult(permission == "payments.view" && HasPaymentsView);

        public Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid period, Guid version, Guid? line, Guid? statement, CancellationToken ct) =>
            Task.FromResult(new[]
            {
                new OutputPaymentReference(PaymentId, VersionId, 2, "Issued", [LineId]),
            });

        public async Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct)
        {
            WriteCount++;
            return await operation();
        }

        public Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<AreaHandoverEstimate> Estimates, IReadOnlyList<AreaOutputSource> Sources)> AreaHandoverBasis(Guid areaId, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null) => throw new NotImplementedException();
        public Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> SourceExists(string kind, string key, CancellationToken ct) => throw new NotImplementedException();
        public Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public void AddAreaSource(AreaOutputSource source) => throw new NotImplementedException();
        public Task<AreaOutputSource?> AreaSourceWithReference(Guid contractId, string period, string reference, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> IsLocked(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumePeriod> LockForEntry(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public void AddLine(OutputChange change) => throw new NotImplementedException();
        public void AddAdjustment(Attachment file, VolumeLineVersion version) => throw new NotImplementedException();
        public void AddSnapshot(VolumePeriodVersion snapshot) => throw new NotImplementedException();
        public Task Notify(VolumePeriod period, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task Save(CancellationToken ct) => throw new NotImplementedException();
        public Task<Guid?> ActiveUnlock(Guid period, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, Guid? id, DateTime now, CancellationToken ct, string? code = null, string? status = null, bool includeQueue = false) => throw new NotImplementedException();
        public Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputPaymentReference[]> PaymentReferences(Guid period, Guid[]? lines, CancellationToken ct) => throw new NotImplementedException();
        public Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid period, Guid[] lines, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputUnlock[]> CurrentUnlocks(Guid period, Guid except, CancellationToken ct) => throw new NotImplementedException();
        public Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public void AddUnlock(OutputUnlock request) => throw new NotImplementedException();
        public Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct) => throw new NotImplementedException();
        public void AddHold(OutputReconciliationHold hold) => throw new NotImplementedException();
    }

    private sealed class FakePaymentVolumeRepository : IPaymentRepository
    {
        public int WriteCalls { get; private set; }
        public int ReconciliationReads { get; private set; }

        public Task<T> WriteAsync<T>(Func<Task<T>> operation, CancellationToken ct)
        {
            WriteCalls++;
            return operation();
        }

        public Task<PaymentReconciliationRecord?> ReconciliationAsync(Guid statementId, bool forUpdate, CancellationToken ct)
        {
            ReconciliationReads++;
            return Task.FromResult<PaymentReconciliationRecord?>(null);
        }

        public Task<IReadOnlyList<PaymentContractOption>> ContractOptionsAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentSource?> SourceAsync(Guid contractId, string period, bool lockPeriod, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<(Guid ContractId, string Period), PaymentSource>> SourcesAsync(IReadOnlyCollection<(Guid ContractId, string Period)> keys, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<PaymentListRow> Items, int Total, PaymentTabCounts Counts)> ListAsync(Actor actor, PaymentListQuery query, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentStatementRecord?> FindAsync(string code, bool forUpdate, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> CanReadAsAccountant(string code, Guid accountantId, CancellationToken ct) => throw new NotImplementedException();
        public Task<string> NextCodeAsync(int year, CancellationToken ct) => throw new NotImplementedException();
        public Task<string?> ApprovedRevisionAsync(Guid statementId, CancellationToken ct) => throw new NotImplementedException();
        public Task NotifyOnceAsync(IReadOnlyCollection<PaymentNotice> notices, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public void Add(PaymentStatement statement, IReadOnlyList<PaymentStatementLine> lines) => throw new NotImplementedException();
        public void AddHistory(Guid statementId, Guid actorId, string action, PaymentStatus? before, PaymentStatus after, string? valueBefore = null, string? valueAfter = null, string? note = null) => throw new NotImplementedException();
        public Task ReplaceLinesAsync(Guid statementId, IReadOnlyList<PaymentStatementLine> lines, CancellationToken ct) => throw new NotImplementedException();
        public void AddReconciliation(Reconciliation reconciliation) => throw new NotImplementedException();
        public void RemoveReconciliation(Reconciliation reconciliation) => throw new NotImplementedException();
        public Task<IReadOnlyDictionary<Guid, PaymentOperationalLine>> OperationalAsync(IReadOnlyCollection<Guid> volumeLineIds, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Guid>> VolumeReviewersAsync(Guid statementId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<PaymentVolumeRow> Items, int Total, int Pending, int Done)> VolumeQueueAsync(PaymentVolumeQuery query, Guid? assignee, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> AssignedToStatementAsync(Guid userId, Guid statementId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<PaymentCustomerContact>> ContactsAsync(Guid customerId, CancellationToken ct) => throw new NotImplementedException();
        public void Notify(Guid recipient, Guid statementId, string text, DateTime now) => throw new NotImplementedException();
        public Task SaveAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentBoardApprover?> ActiveBoardApproverAsync(UserRole targetRole, Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> HasEligibleAccountingReviewerAsync(Guid excludeCreatorId, Guid excludeSubmitterId, CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public Task<StagedContractFile> StageAsync(Stream content, string fileName, long size, CancellationToken ct) => throw new NotImplementedException();
        public Stream Open(FileMetadata file) => throw new NotImplementedException();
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
