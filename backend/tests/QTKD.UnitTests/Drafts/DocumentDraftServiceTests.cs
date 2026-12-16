using System.Reflection;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.UnitTests.Drafts;

public sealed class DocumentDraftServiceTests
{
    private static readonly Actor Owner = new(Guid.NewGuid(), "SalesStaff", Guid.NewGuid(), "Owner");
    private static readonly Guid Session = Guid.NewGuid();

    [Fact]
    public async Task SavedDraftIsReturnedWithItsValuesAndNextVersion()
    {
        var (service, _) = Service();
        var first = await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"A"}"""), default);
        var second = await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"B"}""", first.Version), default);

        var draft = await service.Get(Owner, Session, DraftKeys.ContractNew, default);

        Assert.Equal(1, first.Version);
        Assert.Equal(2, second.Version);
        Assert.Equal("B", draft!.Values.GetProperty("title").GetString());
        Assert.False(draft.Stale);
        Assert.Null(draft.BaseVersion);
    }

    [Fact]
    public async Task SavingOverADraftChangedElsewhereIsAConflictUnlessForced()
    {
        var (service, _) = Service();
        await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"A"}"""), default);
        await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"B"}""", 1), default);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"C"}""", 1), default));
        var forced = await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"C"}""", 1, force: true), default);

        Assert.Equal("DRAFT_CHANGED", error.Code);
        Assert.Equal(409, error.Status);
        Assert.Equal(3, forced.Version);
        Assert.Equal("C", (await service.Get(Owner, Session, DraftKeys.ContractNew, default))!.Values.GetProperty("title").GetString());
    }

    [Fact]
    public async Task EditDraftIsStaleOnceTheContractChanged()
    {
        var version = 3;
        var (service, _) = Service(() => version);
        var key = DraftKeys.EditContract("HD-1");
        await service.Save(Owner, Session, key, Request("""{"title":"A"}""", baseVersion: 3), default);

        Assert.False((await service.Get(Owner, Session, key, default))!.Stale);
        version = 4;
        var draft = await service.Get(Owner, Session, key, default);

        Assert.True(draft!.Stale);
        Assert.Equal(3, draft.BaseVersion);
    }

    [Theory]
    [InlineData("contract-new")]
    [InlineData("contract-edit:HD-1")]
    [InlineData("appendix-new:HD-1")]
    public async Task DeletedDraftCannotBeResurrectedByAnotherTabWithoutExplicitChoice(string key)
    {
        var (service, _) = Service();
        var saved = await service.Save(Owner, Session, key, Request("""{"title":"Tab A"}"""), default);
        await service.Discard(Owner, key, default);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.Save(Owner, Session, key, Request("""{"title":"Tab B"}""", saved.Version), default));
        Assert.Equal("DRAFT_CHANGED", error.Code);
        Assert.Equal(409, error.Status);
        Assert.Null(await service.Get(Owner, Session, key, default));
        Assert.Equal(JsonValueKind.Null, JsonSerializer.SerializeToElement(error.Details).GetProperty("latest").ValueKind);

        await service.Save(Owner, Session, key, Request("""{"title":"Tab B"}""", saved.Version, force: true), default);
        Assert.Equal("Tab B", (await service.Get(Owner, Session, key, default))!.Values.GetProperty("title").GetString());
    }

    [Fact]
    public async Task DraftsBelongToTheirAuthor()
    {
        var (service, _) = Service();
        await service.Save(Owner, Session, DraftKeys.ContractNew, Request("""{"title":"A"}"""), default);

        var other = new Actor(Guid.NewGuid(), "SalesStaff", Owner.DepartmentId, "Other");

        Assert.Null(await service.Get(other, Session, DraftKeys.ContractNew, default));
    }

    [Fact]
    public async Task DiscardRemovesTheDraft()
    {
        var (service, _) = Service();
        await service.Save(Owner, Session, DraftKeys.NewAppendix("HD-1"), Request("""{"title":"A"}"""), default);

        await service.Discard(Owner, DraftKeys.NewAppendix("HD-1"), default);

        Assert.Null(await service.Get(Owner, Session, DraftKeys.NewAppendix("HD-1"), default));
    }

    [Theory]
    [InlineData("contract-new", "contract-new", "", "")]
    [InlineData("area-edit:KV-01", "area-edit", "KV-01", "")]
    [InlineData("price-list-edit:BG-000001", "price-list-edit", "BG-000001", "")]
    [InlineData("output-new", "output-new", "", "")]
    [InlineData("output-edit:0f8fad5b-d9cb-469f-a165-70867728950e", "output-edit", "0f8fad5b-d9cb-469f-a165-70867728950e", "")]
    [InlineData("price-revision:BG-000001", "price-revision", "BG-000001", "")]
    [InlineData("customer-edit:KH-000001.edit-person:0f8fad5b-d9cb-469f-a165-70867728950e", "customer-edit", "KH-000001", "edit-person:0f8fad5b-d9cb-469f-a165-70867728950e")]
    public void FormKeysNameTheKindTheRecordAndTheEditForm(string formKey, string kind, string code, string form)
    {
        Assert.Equal(new DraftKey(kind, code, form), DraftKeys.Parse(formKey));
    }

    [Fact]
    public async Task KindsWithoutAScopeAreRejected()
    {
        var (service, _) = Service();

        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Get(Owner, Session, DraftKeys.AreaNew, default));

        Assert.Equal("VALIDATION", error.Code);
    }

    [Theory]
    [InlineData("contract")]
    [InlineData("contract-edit:")]
    [InlineData("contract-edit:HD 1")]
    [InlineData("customer-edit:KH-1")]
    [InlineData("customer-edit:KH-1/delete")]
    [InlineData("area-edit:KV/1")]
    public async Task UnknownFormKeysAreRejected(string key)
    {
        var (service, _) = Service();

        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Save(Owner, Session, key, Request("{}"), default));

        Assert.Equal("VALIDATION", error.Code);
    }

    [Fact]
    public async Task OnlySalesStaffKeepDrafts()
    {
        var (service, _) = Service();
        var manager = new Actor(Guid.NewGuid(), "SalesManager", Owner.DepartmentId, "Manager");

        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Get(manager, Session, DraftKeys.ContractNew, default));

        Assert.Equal("FORBIDDEN", error.Code);
    }

    [Fact]
    public async Task DraftsOfMissingDocumentsAreNotFound()
    {
        var (service, _) = Service(() => null);

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            service.Save(Owner, Session, DraftKeys.EditContract("HD-404"), Request("{}"), default));

        Assert.Equal("NOT_FOUND", error.Code);
    }

    [Fact]
    public async Task OversizedOrNonObjectValuesAreRejected()
    {
        var (service, store) = Service();
        var big = JsonSerializer.Serialize(new { content = new string('x', DocumentDraftService.MaxBytes) });

        var tooBig = await Assert.ThrowsAsync<BusinessException>(() => service.Save(Owner, Session, DraftKeys.ContractNew, Request(big), default));
        var notObject = await Assert.ThrowsAsync<BusinessException>(() => service.Save(Owner, Session, DraftKeys.ContractNew, Request("[1]"), default));

        Assert.Equal("VALIDATION", tooBig.Code);
        Assert.Equal("VALIDATION", notObject.Code);
        Assert.Empty(store.Rows);
    }

    private static SaveDocumentDraft Request(string values, int? version = null, int? baseVersion = null, bool force = false) =>
        new(version, force, baseVersion, JsonDocument.Parse(values).RootElement.Clone());

    private static (DocumentDraftService, MemoryDrafts) Service(Func<int?>? contractVersion = null)
    {
        contractVersion ??= () => 1;
        var store = new MemoryDrafts();
        var contracts = Proxy<IContractRepository>((method, _) => method.Name is "FindLifecycleAsync" or "FindAsync"
            ? Task.FromResult(contractVersion() is { } version ? Record(version) : null)
            : throw new InvalidOperationException(method.Name));
        var appendices = Proxy<IAppendixRepository>((method, _) => method.Name == "ParentAsync"
            ? Task.FromResult<ContractRecord?>(Record(1))
            : throw new InvalidOperationException(method.Name));
        return (new DocumentDraftService(store, [new ContractDraftScope(contracts, appendices)], TimeProvider.System), store);
    }

    private static ContractRecord? Record(int version) =>
        new(Guid.NewGuid(), "HD-1", "Contract", "Logistics", "blank", null, new(2026, 1, 1), new(2027, 12, 31), 0, "", "", "Draft",
            Owner.Id, "Owner", Owner.DepartmentId, "KH-1", "Customer", "{}", version, DateTime.UtcNow, DateTime.UtcNow, [], [], [], [], null, null, []);

    private sealed class MemoryDrafts : IDocumentDraftRepository
    {
        public Dictionary<(Guid, string), StoredDocumentDraft> Rows { get; } = [];

        public Task<StoredDocumentDraft?> GetAsync(Guid userId, string formKey, CancellationToken ct) =>
            Task.FromResult(Rows.GetValueOrDefault((userId, formKey)));

        public Task<bool> SaveAsync(Guid userId, StoredDocumentDraft draft, int? expectedVersion, CancellationToken ct)
        {
            if (Rows.GetValueOrDefault((userId, draft.FormKey))?.Version != expectedVersion) return Task.FromResult(false);
            Rows[(userId, draft.FormKey)] = draft;
            return Task.FromResult(true);
        }

        public Task DeleteAsync(Guid userId, string formKey, CancellationToken ct)
        {
            Rows.Remove((userId, formKey));
            return Task.CompletedTask;
        }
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
