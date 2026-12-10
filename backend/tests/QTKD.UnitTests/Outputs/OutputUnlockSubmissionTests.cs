using System.Reflection;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Outputs;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using Xunit;

namespace QTKD.UnitTests.Outputs;

public sealed class OutputUnlockSubmissionTests
{
    private readonly Guid period = Guid.NewGuid();
    private readonly Guid line = Guid.NewGuid();
    private readonly Guid department = Guid.NewGuid();
    private readonly OutputLockedVersion version = new(Guid.NewGuid(), 2, DateTime.UnixEpoch, "Quản lý");
    private readonly List<string> writes = [];
    private OutputUnlock? saved;
    private string periodStatus = "Locked";
    private bool overlapping;

    private Actor Manager => new(Guid.NewGuid(), "OperationsManager", department, "Quản lý", department);
    private OutputUnlockForm Form => new(version.Id, [line], "Sai sản lượng", "Đối chiếu", "Biên bản", "Một dòng", "Chưa có bảng", null);

    [Fact]
    public async Task Submit_requires_the_manager_of_the_department()
    {
        var otherManager = new Actor(Guid.NewGuid(), "OperationsManager", department, "Ngoài phạm vi", Guid.NewGuid());
        await Reject(otherManager, Form, "FORBIDDEN", 403);
    }

    [Fact]
    public async Task Submit_checks_that_the_period_is_still_locked()
    {
        periodStatus = "Draft";
        await Reject(Manager, Form, "OUTPUT_UNLOCK_PERIOD", 409);
    }

    [Fact]
    public async Task Submit_requires_fields_and_a_selected_line()
    {
        await Reject(Manager, Form with { Reason = " ", LineIds = [] }, "OUTPUT_UNLOCK_FIELDS", 422);
    }

    [Fact]
    public async Task Submit_checks_the_base_version_under_the_write_lock()
    {
        await Reject(Manager, Form with { BaseVersionId = Guid.NewGuid() }, "OUTPUT_UNLOCK_STALE", 409);
    }

    [Fact]
    public async Task Submit_rejects_an_in_flight_request_for_the_same_line()
    {
        overlapping = true;
        await Reject(Manager, Form, "OUTPUT_UNLOCK_OVERLAP", 409);
    }

    [Fact]
    public async Task Submit_saves_pending_request_notifies_the_board_and_returns_its_code()
    {
        var manager = Manager;
        var service = Service();
        var impact = await service.UnlockImpact(manager, period, new(version.Id, [line]), default);

        var result = await service.SubmitUnlock(manager, period, Form with { ImpactToken = impact.Token }, [], default);

        Assert.NotNull(saved);
        Assert.Equal(manager.Id, saved.SubmittedBy);
        Assert.Equal("Pending", saved.Status);
        Assert.Equal(version.Id, saved.BaseVersionId);
        Assert.Equal(line, Assert.Single(saved.Lines).LineId);
        Assert.Equal(saved.Id, result.Request.Id);
        Assert.Equal("MK-2026-000001", result.Request.Code);
        Assert.Equal(["add", "notify:submit", "save", "audit"], writes);
    }

    private async Task Reject(Actor actor, OutputUnlockForm form, string code, int status)
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service().SubmitUnlock(actor, period, form, [], default));
        Assert.Equal((code, status), (error.Code, error.Status));
        Assert.Empty(writes);
    }

    private OutputService Service() => new(
        Proxy<IOutputRepository>(Handle),
        null!,
        Proxy<IAuditLogRepository>((method, _) => method == nameof(IAuditLogRepository.AppendAsync)
            ? Write("audit") : throw new NotSupportedException(method)),
        TimeProvider.System);

    private object? Handle(string method, object?[] args) => method switch
    {
        nameof(IOutputRepository.Write) => ((Func<Task<Guid>>)args[0]!)(),
        nameof(IOutputRepository.LockPeriod) => Task.FromResult(new VolumePeriod { VolumePeriodId = period, Status = VolumeStatus.Locked }),
        nameof(IOutputRepository.Period) => Task.FromResult(new OutputPeriodDetail(
            new(period, "HD-1", "Khách hàng", "2026-12", 2, null, null, null, periodStatus, null, null, null, 2), [], [], [], [])),
        nameof(IOutputRepository.LockedVersions) => Task.FromResult(new[] { version }),
        nameof(IOutputRepository.LockedSnapshot) => Task.FromResult(JsonSerializer.Serialize(new { lines = new[] { new { id = line } } })),
        nameof(IOutputRepository.PublicLineCodes) => Task.FromResult(new Dictionary<Guid, string> { [line] = "SL-2026-000001" }),
        nameof(IOutputRepository.OverlappingUnlock) => Task.FromResult<(Guid Id, Guid[] Lines)?>(overlapping ? (Guid.NewGuid(), [line]) : null),
        nameof(IOutputRepository.PaymentReferences) => Task.FromResult(Array.Empty<OutputPaymentReference>()),
        nameof(IOutputRepository.AddUnlock) => Add((OutputUnlock)args[0]!),
        nameof(IOutputRepository.NotifyUnlock) => Write("notify:" + args[1]),
        nameof(IOutputRepository.Save) => Write("save"),
        nameof(IOutputRepository.UnlockRequests) => Task.FromResult<IReadOnlyList<OutputUnlockSummary>>(
            [new(saved!.Id, period, "MK-2026-000001", "HD-1", "2026-12", saved.Status, version.Id, null, "Quản lý",
                saved.SubmittedAt, null, null, null, null, null)]),
        nameof(IOutputRepository.Unlock) => Task.FromResult(saved!),
        _ => throw new NotSupportedException(method),
    };

    private object? Add(OutputUnlock request)
    {
        saved = request;
        writes.Add("add");
        return null;
    }

    private Task Write(string action)
    {
        writes.Add(action);
        return Task.CompletedTask;
    }

    private static T Proxy<T>(Func<string, object?[], object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, RepositoryDouble>();
        ((RepositoryDouble)(object)proxy).Handle = handler;
        return proxy;
    }

    public class RepositoryDouble : DispatchProxy
    {
        public Func<string, object?[], object?> Handle { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handle(targetMethod!.Name, args ?? []);
    }
}
