using System.Reflection;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Contracts;

public sealed class AppendixServiceTests
{
    private static readonly Actor Owner = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Owner");
    [Fact]
    public async Task Options_reserve_service_pairs_as_soon_as_a_draft_exists_but_release_closed_reservations()
    {
        var draft = Document();
        draft.Details.ServiceChanges = "[{\"serviceCode\":\"S1\",\"areaCode\":\"A1\",\"operation\":\"add\"}]";
        var related = new[] { draft, Document(status: "Approved"), Document(status: "Cancelled"), Document(status: "Rejected"), Document(status: "Expired") };
        var parent = draft.Document with { Id = draft.Parent.Id, Code = "HD-1", Status = "Signed" };
        var repo = Proxy<IAppendixRepository>((method, _) => method.Name switch
        {
            "ParentAsync" => Task.FromResult<ContractRecord?>(parent),
            "OptionsAsync" => Task.FromResult(new JsonObject()),
            "ListAsync" => Task.FromResult<IReadOnlyList<AppendixDocument>>(related),
            _ => throw new InvalidOperationException(method.Name)
        });
        var effectivity = Proxy<IAppendixEffectivity>((method, _) => method.Name switch
        {
            "RequireLiveParentAsync" => Task.CompletedTask,
            "EffectiveEndAsync" => Task.FromResult(new DateOnly(2027, 12, 31)),
            _ => throw new InvalidOperationException(method.Name)
        });
        var result = await new AppendixService(repo, null!, effectivity, null!, null!, TimeProvider.System).Options(Owner, "HD-1", default);
        var reservations = result["serviceReservations"]!.AsArray();
        Assert.Equal(2, reservations.Count);
        var reserved = Assert.Single(reservations, row => row!["status"]!.GetValue<string>() == "Draft");
        Assert.Equal("S1", reserved!["serviceChanges"]![0]!["serviceCode"]!.GetValue<string>());
        Assert.Equal("A1", reserved["serviceChanges"]![0]!["areaCode"]!.GetValue<string>());
    }
    [Fact]
    public async Task AnotherOwnerCannotUpdate()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(Document(owner: Guid.NewGuid())).Update(Owner, "PL-1", Request(), "key", default));
        Assert.Equal("NOT_OWNER", error.Code);
    }
    [Fact]
    public async Task ApprovedAppendixCannotUpdate()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(Document(status: "Approved")).Update(Owner, "PL-1", Request(), "key", default));
        Assert.Equal("STATUS", error.Code);
    }
    [Fact]
    public async Task StaleVersionCannotUpdate()
    {
        var request = Request(); request.Version = 2;
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(Document()).Update(Owner, "PL-1", request, "key", default));
        Assert.Equal("CONFLICT", error.Code);
    }
    [Fact]
    public async Task ExpiredParentCannotUpdate()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(Document(), true).Update(Owner, "PL-1", Request(), "key", default));
        Assert.Equal("PARENT_EXPIRED", error.Code);
    }
    [Fact]
    public async Task RevisionRequestedCannotBeCancelledAsDraft()
    {
        var error = await Assert.ThrowsAsync<BusinessException>(() => Service(Document(status: "RevisionRequested")).Cancel(Owner, "PL-1", new() { Version = 1, Reason = "No longer needed" }, "key", default));
        Assert.Equal("STATUS", error.Code);
    }
    private static UpdateAppendix Request() => new() { Version = 1, Draft = new() { Title = "Terms", AdjustmentTypes = ["terms"], EffectiveFrom = "2026-11-15", Reason = "Change", TermsBefore = "Before", TermsAfter = "After" } };
    private static AppendixDocument Document(Guid? owner = null, string status = "Draft")
    {
        var id = Guid.NewGuid(); var parent = Guid.NewGuid();
        var record = new ContractRecord(id, "PL-1", "Terms", "Logistics", "blank", null, new(2026, 11, 15), new(2027, 12, 31), 0, "", "", status,
            owner ?? Owner.Id, "Owner", Owner.DepartmentId, "KH-1", "Customer", "{}", 1, DateTime.UtcNow, DateTime.UtcNow, [], [], [], [], null, null, []);
        return new(record, new() { ContractId = id, CreatedBy = Owner.Id, EffectiveFrom = new(2026, 11, 15), AdjustmentTypes = "[\"terms\"]" },
            new(parent, "HD-1", "Parent", "Customer", "Logistics", "Signed", new(2026, 1, 1), new(2027, 12, 31), 1), "Owner");
    }
    private static AppendixService Service(AppendixDocument current, bool expired = false)
    {
        var repo = Proxy<IAppendixRepository>((method, args) => method.Name == "GetAsync" ? Task.FromResult<AppendixDocument?>(current) : throw new InvalidOperationException("Unexpected write: " + method.Name));
        var contracts = Proxy<IContractRepository>((method, args) => method.Name switch
        {
            "IdempotentAsync" => ((Func<Task<JsonObject>>)args![4]!)(),
            "HasPendingCancellationAsync" => Task.FromResult(false),
            _ => throw new InvalidOperationException("Unexpected contract operation: " + method.Name)
        });
        var effectivity = Proxy<IAppendixEffectivity>((method, args) => method.Name == "RequireLiveParentAsync"
            ? expired ? Task.FromException(new BusinessException("PARENT_EXPIRED")) : Task.CompletedTask
            : throw new InvalidOperationException("Unexpected effectivity operation: " + method.Name));
        return new(repo, contracts, effectivity, null!, null!, TimeProvider.System);
    }
    private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var instance = DispatchProxy.Create<T, TestProxy>();
        ((TestProxy)(object)instance).Handler = handler;
        return instance;
    }
    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?> Handler { get; set; } = null!;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handler(targetMethod!, args);
    }
}
