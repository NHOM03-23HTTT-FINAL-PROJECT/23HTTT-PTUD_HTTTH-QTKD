using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Outputs;

public sealed class OutputPeriodServiceTests
{
    private static readonly Actor Staff = new(Guid.NewGuid(), nameof(UserRole.OperationsStaff), Guid.NewGuid(), "Nhân viên KT", null);
    private static readonly Actor Manager = new(Guid.NewGuid(), nameof(UserRole.OperationsManager), Staff.DepartmentId, "Trưởng phòng KT", Staff.DepartmentId);

    [Fact]
    public async Task PeriodsPage_UsesFixedPageSize20_AndRejectsInvalidFilters()
    {
        var repo = new FakePeriodRepository();
        var service = CreateService(repo);

        var page = await service.PeriodsPage(Staff, new OutputPeriodFilter(Paged: true, IncludePreparation: true, Status: "Locked", Condition: "ready", Page: 1), CancellationToken.None);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(20, repo.LastPageSize);
        Assert.Null(repo.LastFilter?.Condition);

        await Assert.ThrowsAsync<BusinessException>(() => service.PeriodsPage(Manager, new OutputPeriodFilter(Paged: true, IncludePreparation: true), CancellationToken.None));
        await Assert.ThrowsAsync<BusinessException>(() => service.PeriodsPage(Staff, new OutputPeriodFilter(Paged: true, From: "2027-03", To: "2027-01"), CancellationToken.None));
        await Assert.ThrowsAsync<BusinessException>(() => service.PeriodsPage(Staff, new OutputPeriodFilter(Paged: true, Page: 0), CancellationToken.None));
        await Assert.ThrowsAsync<BusinessException>(() => service.PeriodsPage(Staff, new OutputPeriodFilter(Paged: true, Status: "Invalid"), CancellationToken.None));
        await Assert.ThrowsAsync<BusinessException>(() => service.PeriodsPage(Staff, new OutputPeriodFilter(Paged: true, Reasons: ["UNKNOWN"]), CancellationToken.None));
    }

    [Fact]
    public async Task ReviewSubmit_EnforcesEmptyLinesBlockersStatusAndRole()
    {
        var repo = new FakePeriodRepository();
        var service = CreateService(repo);

        await Assert.ThrowsAsync<BusinessException>(() => service.Review(Manager, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None));

        repo.Detail = repo.Detail with { Lines = [] };
        await Assert.ThrowsAsync<BusinessException>(() => service.Review(Staff, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None));

        repo.Detail = CreateDetail(VolumeStatus.Draft, blockers: ["line-1"]);
        await Assert.ThrowsAsync<BusinessException>(() => service.Review(Staff, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None));

        repo.PeriodEntity.Status = VolumeStatus.Confirmed;
        repo.Detail = CreateDetail(VolumeStatus.Confirmed);
        await Assert.ThrowsAsync<BusinessException>(() => service.Review(Staff, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None));

        repo.PeriodEntity.Status = VolumeStatus.Locked;
        await Assert.ThrowsAsync<BusinessException>(() => service.Review(Staff, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None));
    }

    [Fact]
    public async Task ReviewSubmit_SucceedsWithEffectivePriceWarning_AndNotifiesOnce()
    {
        var repo = new FakePeriodRepository();
        repo.Detail = CreateDetail(VolumeStatus.Draft, warnings: ["Bốc xếp"]);
        var service = CreateService(repo);

        var result = await service.Review(Staff, repo.PeriodId, new OutputReview(1, null), "submit", CancellationToken.None);

        Assert.Equal(VolumeStatus.Confirmed, repo.PeriodEntity.Status);
        Assert.Equal(Staff.Id, repo.PeriodEntity.SubmittedBy);
        Assert.Equal(1, repo.PeriodEntity.SubmittedRevision);
        Assert.Null(repo.PeriodEntity.ReturnReason);
        Assert.Equal(1, repo.NotifyCount);
        Assert.Equal("submit", repo.LastNotifyAction);
        Assert.Single(result.Warnings);
    }

    private static OutputService CreateService(FakePeriodRepository repo) =>
        new(repo, new FakeStorage(), new FakeAudit(), TimeProvider.System);

    private static OutputPeriodDetail CreateDetail(VolumeStatus status, string[]? blockers = null, string[]? warnings = null)
    {
        var id = Guid.NewGuid();
        var item = new OutputPeriodItem(id, "HD-001", "Khách hàng A", "2027-02", 1, null, null, null, status.ToString(), "Cần sửa", null, null, null);
        var line = new OutputListItem(Guid.NewGuid(), "SL-1", id, "HD-001", "Khách hàng A", "2027-02", status.ToString(),
            Guid.NewGuid(), "Bốc xếp", null, null, null, 10m, "TEU", DateTime.UtcNow, "Document", "K1", "Confirmed", "NV", DateTime.UtcNow, 1, null, null);
        return new OutputPeriodDetail(item, [line], warnings ?? [], blockers ?? [], []);
    }

    private sealed class FakePeriodRepository : IOutputRepository
    {
        public Guid PeriodId { get; } = Guid.NewGuid();
        public VolumePeriod PeriodEntity { get; }
        public OutputPeriodDetail Detail { get; set; }
        public OutputPeriodFilter? LastFilter { get; private set; }
        public int LastPageSize { get; private set; }
        public int NotifyCount { get; private set; }
        public string? LastNotifyAction { get; private set; }

        public FakePeriodRepository()
        {
            PeriodEntity = new VolumePeriod
            {
                VolumePeriodId = PeriodId,
                ContractId = Guid.NewGuid(),
                BillingPeriod = "2027-02",
                Revision = 1,
                Status = VolumeStatus.Draft,
                ReturnReason = "Lý do cũ",
            };
            Detail = CreateDetail(VolumeStatus.Draft);
        }

        public Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct)
        {
            LastFilter = filter;
            LastPageSize = pageSize;
            return Task.FromResult(new OutputPeriodPage([], 0, 0, filter.Page, pageSize, [], []));
        }

        public Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct) => Task.FromResult(Detail);
        public Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct) => Task.FromResult(PeriodEntity);
        public async Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct) => await operation();
        public Task Notify(VolumePeriod period, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct)
        {
            NotifyCount++;
            LastNotifyAction = action;
            return Task.CompletedTask;
        }
        public Task Save(CancellationToken ct) => Task.CompletedTask;

        public Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null) => throw new NotImplementedException();
        public Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> SourceExists(string kind, string key, CancellationToken ct) => throw new NotImplementedException();
        public Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<(IReadOnlyList<AreaHandoverEstimate> Estimates, IReadOnlyList<AreaOutputSource> Sources)> AreaHandoverBasis(Guid areaId, CancellationToken ct) =>
            throw new NotImplementedException();
        public Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public void AddAreaSource(AreaOutputSource source) => throw new NotImplementedException();
        public Task<AreaOutputSource?> AreaSourceWithReference(Guid contractId, string period, string reference, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> IsLocked(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumePeriod> LockForEntry(Guid contractId, string period, CancellationToken ct) => throw new NotImplementedException();
        public Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public void AddLine(OutputChange change) => throw new NotImplementedException();
        public void AddAdjustment(Attachment file, VolumeLineVersion version) => throw new NotImplementedException();
        public void AddSnapshot(VolumePeriodVersion snapshot) => throw new NotImplementedException();
        public Task<Guid?> ActiveUnlock(Guid period, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, Guid? id, DateTime now, CancellationToken ct, string? code = null, string? status = null, bool includeQueue = false) => throw new NotImplementedException();
        public Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputLockedVersion[]> LockedVersions(Guid period, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null) => throw new NotImplementedException();
        public Task<string> LockedSnapshot(Guid period, Guid version, CancellationToken ct) => throw new NotImplementedException();
        public Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputPaymentReference[]> PaymentReferences(Guid period, Guid[]? lines, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid period, Guid version, Guid? line, Guid? statement, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct) => throw new NotImplementedException();
        public Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid period, Guid[] lines, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputUnlock[]> CurrentUnlocks(Guid period, Guid except, CancellationToken ct) => throw new NotImplementedException();
        public Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public void AddUnlock(OutputUnlock request) => throw new NotImplementedException();
        public Task<string> HistoryAccess(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<Guid[]> VisibleHistoryLines(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct) => throw new NotImplementedException();
        public Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct) => throw new NotImplementedException();
        public void AddHold(OutputReconciliationHold hold) => throw new NotImplementedException();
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
