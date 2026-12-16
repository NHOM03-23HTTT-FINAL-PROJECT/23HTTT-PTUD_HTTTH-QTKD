using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Outputs;

// Area output handover with fake repository, storage and audit: field errors, locked period, duplicate number, stale revision, viewers.
public sealed class AreaHandoverTests
{
    private static readonly Guid Department = Guid.NewGuid();
    private static readonly Guid AreaId = Guid.NewGuid();
    private readonly Actor manager = new(Guid.NewGuid(), "OperationsManager", Department, "Trưởng phòng", Department);
    private readonly FakeRepository repository = new();
    private readonly FakeStorage storage = new();

    private OutputService Service() => new(repository, storage, new FakeAudit(), new Clock());

    private AreaOutputHandover Request(string reference = "PCN-1", int? revision = null, string? reason = null, bool confirmed = true,
        decimal? quantity = 612) =>
        new(repository.Contract.ContractId, repository.ServiceId, quantity, "cont", new DateTimeOffset(2026, 11, 20, 3, 0, 0, TimeSpan.Zero),
            reference, "KV-B1", "Bãi B1", confirmed, revision, reason);

    private static OutputUpload File() => new(new MemoryStream([1, 2, 3]), "bien-ban.pdf", 3);

    [Fact]
    public async Task Hand_over_saves_revision_one_with_area_snapshot()
    {
        var source = await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);

        Assert.Equal(1, source.Revision);
        var saved = Assert.Single(repository.Sources);
        Assert.Equal(("PCN-1", "2026-11", "KV-B1", "Bãi B1", 612m), (saved.Reference, saved.BillingPeriod, saved.AreaCode, saved.AreaName, saved.Quantity));
        Assert.Equal(manager.Id, saved.ConfirmedBy);
    }

    [Fact]
    public async Task Missing_fields_are_reported_per_field_and_nothing_is_staged()
    {
        var request = Request(reference: " ", confirmed: false, quantity: null) with { Unit = "", AreaCode = "" };

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, AreaId, null, request, null, CancellationToken.None));

        Assert.Equal(("OUTPUT_INVALID", 422), (error.Code, error.Status));
        var fields = FieldErrors(error);
        Assert.Equal(["areaCode", "confirmed", "file", "quantity", "reference", "unit"], fields.Keys.Order());
        Assert.Equal(0, storage.Staged);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Locked_period_rejects_new_handover_and_returns_period_id(bool hasSpecialUnlock)
    {
        repository.OpenPeriod = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), BillingPeriod = "2026-11", Status = VolumeStatus.Locked,
            ActiveUnlockId = hasSpecialUnlock ? Guid.NewGuid() : null,
        };

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None));

        Assert.Equal(("OUTPUT_LOCKED", 409), (error.Code, error.Status));
        Assert.Equal("Kỳ 11/2026 đã khóa.", FieldErrors(error)["performedAt"]);
        Assert.Equal(repository.OpenPeriod.VolumePeriodId, Details(error).GetProperty("periodId").GetGuid());
        Assert.Empty(repository.Sources);
    }

    [Fact]
    public async Task Document_number_is_unique_per_contract_and_period_across_areas()
    {
        await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);
        var nextMonth = Request(reference: "pcn-1") with { PerformedAt = new DateTimeOffset(2026, 12, 5, 3, 0, 0, TimeSpan.Zero) };

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, Guid.NewGuid(), null, Request(reference: "pcn-1"), File(), CancellationToken.None));

        Assert.Equal(("OUTPUT_SOURCE_REFERENCE_EXISTS", 409), (error.Code, error.Status));
        Assert.Equal("Số chứng từ đã được bàn giao cho hợp đồng trong kỳ 11/2026.", FieldErrors(error)["reference"]);
        Assert.Single(repository.Sources);
        await Service().HandOverAreaSource(manager, AreaId, null, nextMonth, File(), CancellationToken.None);
        Assert.Equal(2, repository.Sources.Count);
    }

    [Fact]
    public async Task New_handover_returns_a_submitted_period_to_draft()
    {
        repository.OpenPeriod = new VolumePeriod
        {
            VolumePeriodId = Guid.NewGuid(), BillingPeriod = "2026-11", Status = VolumeStatus.Confirmed, Revision = 3, SubmittedRevision = 3,
        };

        await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);

        Assert.Equal((VolumeStatus.Draft, 4, (int?)null), (repository.OpenPeriod.Status, repository.OpenPeriod.Revision, repository.OpenPeriod.SubmittedRevision));
    }

    [Fact]
    public async Task Date_outside_contract_term_points_at_the_date_field()
    {
        repository.InTerm = false;

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None));

        Assert.Equal(("OUTPUT_OUTSIDE_TERM", 422), (error.Code, error.Status));
        Assert.Equal("Ngày thực hiện ngoài thời hạn hợp đồng.", FieldErrors(error)["performedAt"]);
        Assert.Equal(0, storage.Staged);
    }

    [Fact]
    public async Task Reconfirming_requires_a_reason_and_the_latest_revision()
    {
        var first = await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);

        var missing = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, AreaId, first.Id, Request(revision: 1), File(), CancellationToken.None));
        Assert.Contains("reason", FieldErrors(missing).Keys);

        var second = await Service().HandOverAreaSource(manager, AreaId, first.Id, Request(revision: 1, reason: "Biên bản bổ sung", quantity: 598),
            File(), CancellationToken.None);
        Assert.Equal(2, second.Revision);

        var stale = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(manager, AreaId, first.Id, Request(revision: 1, reason: "Lại"), File(), CancellationToken.None));
        Assert.Equal(("OUTPUT_STALE", 409), (stale.Code, stale.Status));
        Assert.Equal(2, repository.Sources.Count);
    }

    [Theory]
    [InlineData("Accountant")]
    [InlineData("AccountingManager")]
    [InlineData("BoardMember")]
    [InlineData("OperationsStaff")]
    public async Task Viewers_list_handovers_but_cannot_hand_over(string role)
    {
        var viewer = new Actor(Guid.NewGuid(), role, Department, "Người xem");
        await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);

        Assert.Single(await Service().AreaSources(viewer, AreaId, CancellationToken.None));
        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            Service().HandOverAreaSource(viewer, AreaId, null, Request("PCN-2"), File(), CancellationToken.None));
        Assert.Equal(403, error.Status);
    }

    [Fact]
    public async Task Other_roles_cannot_view_handovers()
    {
        var sales = new Actor(Guid.NewGuid(), "SalesStaff", Department, "Kinh doanh");

        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().AreaSources(sales, AreaId, CancellationToken.None));

        Assert.Equal(403, error.Status);
    }

    private static AreaOutputSource Source(Guid id, int revision, Guid contract, Guid service, decimal quantity) =>
        new() { SourceId = id, Revision = revision, ContractId = contract, ServiceId = service, Quantity = quantity };

    [Fact]
    public void Progress_counts_only_the_latest_revision_of_each_document()
    {
        Guid contract = Guid.NewGuid(), service = Guid.NewGuid(), first = Guid.NewGuid(), second = Guid.NewGuid();

        var progress = OutputService.HandoverProgress([new(contract, service, 100)],
            [Source(first, 1, contract, service, 30), Source(first, 2, contract, service, 25), Source(second, 1, contract, service, 40)]);

        Assert.Equal(new AreaHandoverProgress(contract, service, 100, 65), Assert.Single(progress));
    }

    [Fact]
    public void Progress_keeps_missing_estimates_and_lines_not_handed_over_yet()
    {
        Guid contract = Guid.NewGuid(), stated = Guid.NewGuid(), unstated = Guid.NewGuid(), appended = Guid.NewGuid();

        var progress = OutputService.HandoverProgress([new(contract, stated, 50), new(contract, unstated, null)],
            [Source(Guid.NewGuid(), 1, contract, appended, 7)]).ToDictionary(p => p.ServiceId);

        Assert.Equal((50m, 0m), (progress[stated].Expected, progress[stated].HandedOver));
        Assert.Equal(((decimal?)null, 0m), (progress[unstated].Expected, progress[unstated].HandedOver));
        Assert.Equal(((decimal?)null, 7m), (progress[appended].Expected, progress[appended].HandedOver));
    }

    [Fact]
    public async Task Handover_list_and_options_carry_expected_and_handed_over_quantities_of_offered_contracts()
    {
        repository.Estimates.Add(new(repository.Contract.ContractId, repository.ServiceId, 1000));
        repository.Estimates.Add(new(Guid.NewGuid(), repository.ServiceId, 5));
        var first = await Service().HandOverAreaSource(manager, AreaId, null, Request(), File(), CancellationToken.None);
        await Service().HandOverAreaSource(manager, AreaId, first.Id, Request(revision: 1, reason: "Biên bản bổ sung", quantity: 600),
            File(), CancellationToken.None);

        var row = Assert.Single(await Service().AreaSources(manager, AreaId, CancellationToken.None));
        var options = await Service().AreaHandoverOptions(manager, AreaId, CancellationToken.None);

        Assert.Equal((1000m, 600m), (row.ExpectedQuantity, row.HandedOverQuantity));
        Assert.Equal(new AreaHandoverProgress(repository.Contract.ContractId, repository.ServiceId, 1000, 600), Assert.Single(options.Progress!));
    }

    private static JsonElement Details(BusinessException error) => JsonSerializer.SerializeToElement(error.Details);

    private static Dictionary<string, string> FieldErrors(BusinessException error) =>
        Details(error).GetProperty("fieldErrors").Deserialize<Dictionary<string, string>>()!;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 8, 3, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeAudit : IAuditLogRepository
    {
        public Task AppendAsync(AuditEntry entry, CancellationToken ct) => Task.CompletedTask;
        public Task<(IReadOnlyList<AuditLogRecord> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<AuditLogRecord?> FindAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<AuditFilterOptions> OptionsAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeStorage : IContractFileStorage
    {
        public int Staged { get; private set; }
        public int Discarded { get; private set; }

        public Task<StagedContractFile> StageAsync(Stream content, string filename, long length, CancellationToken ct)
        {
            Staged++;
            return Task.FromResult(new StagedContractFile { Name = filename, Size = length, StorageKey = $"key{Staged}" });
        }

        public void Discard(StagedContractFile file) => Discarded++;
        public Stream Open(FileMetadata file) => new MemoryStream();
    }

    private sealed class FakeRepository : IOutputRepository
    {
        public Contract Contract { get; } = new() { ContractId = Guid.NewGuid(), ContractCode = "HD-1", Status = ContractStatus.Active };
        public Guid ServiceId { get; } = Guid.NewGuid();
        public List<AreaOutputSource> Sources { get; } = [];
        public List<AreaHandoverEstimate> Estimates { get; } = [];
        public VolumePeriod? OpenPeriod { get; set; }
        public bool InTerm { get; set; } = true;

        public Task<T> Write<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task Save(CancellationToken ct) => Task.CompletedTask;
        public void AddAreaSource(AreaOutputSource source) => Sources.Add(source);
        public Task<Contract> AreaHandoverContract(Actor actor, Guid areaId, Guid contractId, DateTime now, CancellationToken ct) => Task.FromResult(Contract);
        public Task<VolumePeriod?> LockExistingPeriod(Guid contractId, string period, CancellationToken ct) => Task.FromResult(OpenPeriod);
        public Task<DateTime?> SigningCompletedAt(Contract contract, CancellationToken ct) => Task.FromResult<DateTime?>(new DateTime(2026, 1, 1));
        public Task<VolumeLine?> ReceivedAreaSource(Guid sourceId, CancellationToken ct) => Task.FromResult<VolumeLine?>(null);

        public Task<OutputValidation> Validate(Actor actor, Contract contract, OutputDraft line, DateOnly date, DateTime now, CancellationToken ct) =>
            Task.FromResult(new OutputValidation(new Service { ServiceId = ServiceId, Unit = "cont" }, null, true, InTerm, true, true));

        public Task<AreaOutputSource?> AreaSourceWithReference(Guid contractId, string period, string reference, CancellationToken ct) =>
            Task.FromResult(Sources.FirstOrDefault(s => s.Revision == 1 && s.ContractId == contractId && s.BillingPeriod == period && s.Reference == reference));

        public Task<AreaOutputSource> LockAreaSource(Actor actor, Guid id, Guid? areaId, DateTime now, CancellationToken ct) =>
            Task.FromResult(Sources.Where(s => s.SourceId == id).MaxBy(s => s.Revision) ?? throw new BusinessException("NOT_FOUND", 404));

        public Task<IReadOnlyList<AreaSourceItem>> AreaSources(Actor actor, Guid? areaId, DateTime now, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AreaSourceItem>>(Sources.GroupBy(s => s.SourceId).Select(g => g.MaxBy(s => s.Revision)!)
                .Select(s => new AreaSourceItem(s.SourceId, s.Revision, s.Reference, s.ContractId, Contract.ContractCode, "Khách hàng",
                    s.BillingPeriod, s.AreaId, s.AreaCode, s.AreaName, s.ServiceId, "Nâng hạ", s.Quantity, s.Unit, s.PerformedAt,
                    "Trưởng phòng", s.ConfirmedAt, s.EvidenceName, null, null, null, false)).ToList());

        public Task<(IReadOnlyList<AreaHandoverEstimate> Estimates, IReadOnlyList<AreaOutputSource> Sources)> AreaHandoverBasis(Guid areaId, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyList<AreaHandoverEstimate>, IReadOnlyList<AreaOutputSource>)>((Estimates, Sources));

        public Task<OutputOptions> Options(Actor actor, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputFilterOptions> FilterOptions(Actor actor, OutputFilter filter, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputInputOptions> InputOptions(Actor actor, OutputInputQuery query, Guid? lineId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<(IReadOnlyList<OutputListItem> Items, int Total)> List(Actor actor, OutputFilter filters, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputListItem> Get(Actor actor, Guid lineId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<FileMetadata> File(Actor actor, Guid lineId, Guid fileId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<FileMetadata> VersionEvidence(Guid lineId, Guid fileId, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<OutputPeriodItem>> Periods(Actor actor, DateTime now, bool includePreparation, CancellationToken ct, Guid? contractId = null) => throw new NotSupportedException();
        public Task<OutputPeriodPage> PeriodsPage(Actor actor, OutputPeriodFilter filter, int pageSize, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputPeriodDetail> Period(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<Contract> InputContract(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> SourceExists(string kind, string key, CancellationToken ct) => throw new NotSupportedException();
        public Task<AreaHandoverOptions> AreaHandoverOptions(Actor actor, Guid areaId, DateTime now, CancellationToken ct) =>
            Task.FromResult(new AreaHandoverOptions([new(Contract.ContractId, Contract.ContractCode, Guid.NewGuid(), "Khách hàng")], []));
        public Task<AreaOutputSource> AreaSourceEvidence(Actor actor, Guid id, int revision, Guid? areaId, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsLocked(Guid contractId, string period, CancellationToken ct) => throw new NotSupportedException();
        public Task<VolumePeriod> LockForEntry(Guid contractId, string period, CancellationToken ct) => throw new NotSupportedException();
        public Task<VolumePeriod> LockPeriod(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<VolumeLine> Edit(Actor actor, Guid id, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public void AddLine(OutputChange change) => throw new NotSupportedException();
        public void AddAdjustment(Attachment file, VolumeLineVersion version) => throw new NotSupportedException();
        public void AddSnapshot(VolumePeriodVersion snapshot) => throw new NotSupportedException();
        public Task Notify(VolumePeriod period, Actor actor, string action, Guid? submitter, string text, bool missingPrice, DateTime now, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<Guid?> ActiveUnlock(Guid period, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> UnlockIncludes(Guid unlock, Guid line, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<OutputUnlockSummary>> UnlockRequests(Actor actor, Guid? period, Guid? id, DateTime now, CancellationToken ct,
            string? code = null, string? status = null, bool includeQueue = false) => throw new NotSupportedException();
        public Task<OutputUnlock> Unlock(Guid id, bool tracking, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputLockedVersion[]> LockedVersions(Guid period, CancellationToken ct, Actor? unlockViewer = null, DateTime? asOf = null) =>
            throw new NotSupportedException();
        public Task<string> LockedSnapshot(Guid period, Guid version, CancellationToken ct) => throw new NotSupportedException();
        public Task<Dictionary<Guid, string>> PublicLineCodes(Guid[] ids, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputPaymentReference[]> PaymentReferences(Guid period, Guid[]? lines, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputPaymentReference[]> HistoryPaymentReferences(Actor actor, Guid period, Guid version, Guid? line, Guid? statement,
            CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasPermission(Actor actor, string permission, CancellationToken ct) => throw new NotSupportedException();
        public Task<(Guid Id, Guid[] Lines)?> OverlappingUnlock(Guid period, Guid[] lines, CancellationToken ct) => throw new NotSupportedException();
        public Task<OutputUnlock[]> CurrentUnlocks(Guid period, Guid except, CancellationToken ct) => throw new NotSupportedException();
        public Task NotifyUnlock(OutputUnlock request, string action, string message, DateTime now, CancellationToken ct) =>
            throw new NotSupportedException();
        public void AddUnlock(OutputUnlock request) => throw new NotSupportedException();
        public Task<string> HistoryAccess(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) => throw new NotSupportedException();
        public Task<Guid[]> VisibleHistoryLines(Actor actor, Guid period, Guid? line, DateTime now, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<OutputVersionChange[]> VersionChanges(IReadOnlyDictionary<Guid, int> versions, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<OutputReconciliationHold?> OpenHold(Guid line, CancellationToken ct) => throw new NotSupportedException();
        public void AddHold(OutputReconciliationHold hold) => throw new NotSupportedException();
    }
}
