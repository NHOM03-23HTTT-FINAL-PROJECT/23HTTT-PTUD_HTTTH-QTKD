using QTKD.Domain.Contracts;
using System.Reflection;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Domain.Customers;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Customers;

public sealed class CustomerServiceTests
{
    public class RepositoryDouble : DispatchProxy
    {
        public CustomerActor Actor = new(Guid.NewGuid(), Guid.NewGuid(), UserRole.SalesStaff, "Người thử");
        public CustomerRecord Row = new(Guid.NewGuid(), "Khách", "0123456789", "Địa chỉ", "Đại diện", "", "", "0900000000", "",
            "", [], "Suspended", Guid.NewGuid(), "Đồng nghiệp", 4, null, null, null, "KH-000001", null);
        public readonly TestTransaction Transaction = new();
        public readonly List<string> Calls = [];
        public CustomerAuditRecord[] HistoryRows = [];
        public string? DecisionBasis;
        public CustomerDraftValues? DraftValues;
        public IReadOnlyDictionary<string, string>? Messages;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            var name = method!.Name; Calls.Add(name);
            if (name == nameof(ICustomerRepository.AddDecision)) { DecisionBasis = (string?)args![4]; return Task.FromResult(Guid.NewGuid()); }
            if (name == nameof(ICustomerRepository.SaveDraft)) { DraftValues = (CustomerDraftValues)args![3]!; return Task.FromResult(("KH-000009", 1)); }
            if (name == nameof(ICustomerRepository.AddStatusNotifications))
            { Messages = (IReadOnlyDictionary<string, string>)args![1]!; return Task.CompletedTask; }
            return name switch
            {
                nameof(ICustomerRepository.SetStatus) or nameof(ICustomerRepository.Audit) or nameof(ICustomerRepository.SaveReceipt) => Task.CompletedTask,
                nameof(ICustomerRepository.Begin) => Task.FromResult<ICustomerTransaction>(Transaction),
                nameof(ICustomerRepository.AuthorizeMutation) or nameof(ICustomerRepository.Actor) => Task.FromResult<CustomerActor?>(Actor),
                nameof(ICustomerRepository.SessionValid) or nameof(ICustomerRepository.HasPermission) => Task.FromResult(true),
                nameof(ICustomerRepository.LockRequest) => Task.CompletedTask,
                nameof(ICustomerRepository.Find) => Task.FromResult<CustomerRecord?>(Row),
                nameof(ICustomerRepository.Receipt) => Task.FromResult<CustomerReceipt?>(null),
                nameof(ICustomerRepository.History) => Task.FromResult(HistoryRows),
                nameof(ICustomerRepository.Decisions) => Task.FromResult(new[] { new CustomerDecision("Suspend", "Lý do cũ", null, null, "Trưởng phòng", DateTime.UtcNow, null) }),
                _ => throw new InvalidOperationException("Unexpected persistence call: " + name)
            };
        }
    }
    public sealed class TestTransaction : ICustomerTransaction
    {
        public bool Committed, Disposed;
        public Task Commit(CancellationToken ct) { Committed = true; return Task.CompletedTask; }
        public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
    }
    private sealed class MissingSource : ICustomerStatusSource
    {
        public Task<SuspensionSourceResult> Suspension(Guid customerId, Guid actorId, bool forConfirmation, CancellationToken ct) =>
            Task.FromResult(new SuspensionSourceResult(false, [], ["job"], ["operations_jobs"], "missing", []));
        public Task<ReactivationSourceResult> Reactivation(Guid customerId, Guid actorId, string? reasonGroup, StatusException? exception, CancellationToken ct) =>
            Task.FromResult(new ReactivationSourceResult(false, false, ["authoritative_confirmation"], [], null));
    }
    private sealed class ReadySource : ICustomerStatusSource
    {
        public Task<SuspensionSourceResult> Suspension(Guid customerId, Guid actorId, bool forConfirmation, CancellationToken ct) =>
            Task.FromResult(new SuspensionSourceResult(true, [], [], [], "ready", ["Kinh doanh"]));
        public Task<ReactivationSourceResult> Reactivation(Guid customerId, Guid actorId, string? reasonGroup, StatusException? exception, CancellationToken ct) =>
            Task.FromResult(new ReactivationSourceResult(true, true, [], [new("debt", "Công nợ", "unknown", "Cần căn cứ của Kế toán")], null, ["Kế toán"]));
    }
    private static (CustomerService Service, RepositoryDouble Repo) Fixture(ICustomerStatusSource? source = null)
    {
        var repository = DispatchProxy.Create<ICustomerRepository, RepositoryDouble>();
        return (new(repository, source ?? new MissingSource()), (RepositoryDouble)repository);
    }
    private static UpdateCustomerRequest Edit(int version) => new(version,
        new CustomerDraft("Tên mới", null, "Địa chỉ", "Đại diện", "", "", "0900000000", "", "", []), "Cập nhật");

    [Theory]
    [InlineData(UserRole.SalesStaff, false)]
    [InlineData(UserRole.SalesManager, true)]
    [InlineData(UserRole.OperationsStaff, false)]
    [InlineData(UserRole.SystemAdmin, false)]
    public async Task Status_permissions_require_sales_manager_even_when_the_role_permission_check_returns_true(UserRole role, bool allowed)
    {
        var (service, repo) = Fixture(); repo.Actor = repo.Actor with { Role = role };
        var permissions = await service.GetStatusPermissions(repo.Actor.Id, repo.Row.Code, default);
        Assert.Equal(allowed, permissions.CanSuspend); Assert.Equal(allowed, permissions.CanReactivate);
    }

    [Fact]
    public async Task Staff_cannot_edit_a_peers_record_and_transaction_is_not_committed()
    {
        var (service, repo) = Fixture();
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Update(repo.Actor.Id, Guid.NewGuid(), repo.Row.Code, "peer-edit", Edit(4), default));
        Assert.Equal((403, "FORBIDDEN"), (error.Status, error.Code));
        Assert.DoesNotContain(nameof(ICustomerRepository.Update), repo.Calls);
        Assert.False(repo.Transaction.Committed); Assert.True(repo.Transaction.Disposed);
    }
    [Fact]
    public async Task Stale_edit_returns_latest_version_without_saving_or_committing()
    {
        var (service, repo) = Fixture(); repo.Row = repo.Row with { OwnerId = repo.Actor.Id };
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Update(repo.Actor.Id, Guid.NewGuid(), repo.Row.Code, "stale-edit", Edit(3), default));
        Assert.Equal((409, "CONFLICT"), (error.Status, error.Code));
        var detail = JsonSerializer.SerializeToElement(error.Details, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(4, detail.GetProperty("latest").GetProperty("version").GetInt32());
        Assert.DoesNotContain(nameof(ICustomerRepository.Update), repo.Calls);
        Assert.False(repo.Transaction.Committed);
    }
    [Fact]
    public async Task Customer_draft_keeps_what_was_typed_and_stores_malformed_values_empty()
    {
        var (service, repo) = Fixture();
        var saved = await service.AutosaveDraft(repo.Actor.Id, Guid.NewGuid(), new(null, null,
            new CustomerDraft(" Công ty A ", "12ab", null, new string('x', 201), "Chị B", "", "09-12", "a@b.vn", "KHONG_CO", ["LUU_KHO", "LUU_KHO", "SAI"])), default);
        Assert.Equal(("KH-000009", 1), (saved.Code, saved.Version));
        var v = repo.DraftValues!;
        Assert.Equal(("Công ty A", null, null, null), (v.Name, v.TaxCode, v.Address, v.Representative));
        Assert.Equal(("Chị B", "", "a@b.vn", null), (v.ContactName, v.Phone, v.Email, v.Group));
        Assert.Equal(["LUU_KHO"], v.Services);
        Assert.True(repo.Transaction.Committed);
    }

    [Fact]
    public async Task An_empty_create_form_does_not_start_a_draft()
    {
        var (service, repo) = Fixture();
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.AutosaveDraft(repo.Actor.Id, Guid.NewGuid(),
            new(null, null, new CustomerDraft(" ", "", "", "", "", "", "", "", "", [])), default));
        Assert.Equal("VALIDATION", error.Code);
        Assert.DoesNotContain(nameof(ICustomerRepository.SaveDraft), repo.Calls);
    }

    [Fact]
    public async Task Reactivation_requires_the_managers_basis_and_tells_each_department_what_was_decided()
    {
        var (service, repo) = Fixture(new ReadySource()); repo.Actor = repo.Actor with { Role = UserRole.SalesManager };
        var missing = await Assert.ThrowsAsync<BusinessException>(() => service.Reactivate(repo.Actor.Id, Guid.NewGuid(), repo.Row.Code,
            "no-basis", new(4, "Tiếp tục hợp tác", [], null), default));
        Assert.Equal((400, "VALIDATION"), (missing.Status, missing.Code));
        Assert.DoesNotContain(nameof(ICustomerRepository.SetStatus), repo.Calls);

        const string basis = "Kế toán xác nhận đã thu đủ công nợ";
        await service.Reactivate(repo.Actor.Id, Guid.NewGuid(), repo.Row.Code, "with-basis",
            new(4, "Tiếp tục hợp tác", [], null, basis), default);
        Assert.Equal(basis, repo.DecisionBasis);
        Assert.Equal(new HashSet<string> { "Kinh doanh", "Kế toán" }, repo.Messages!.Keys.ToHashSet());
        Assert.All(repo.Messages.Values, m => Assert.Contains(repo.Row.Code, m));
        Assert.All(repo.Messages.Values, m => Assert.Contains(basis, m));
        Assert.True(repo.Transaction.Committed);
    }

    [Fact]
    public async Task Missing_authoritative_source_never_writes_state_decision_or_history()
    {
        var (service, repo) = Fixture(); repo.Actor = repo.Actor with { Role = UserRole.SalesManager };
        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Reactivate(repo.Actor.Id, Guid.NewGuid(), repo.Row.Code,
            "missing-source", new(4, "Tiếp tục hợp tác", [], null), default));
        Assert.Equal((503, "REVIEW_INCOMPLETE"), (error.Status, error.Code));
        var details = JsonSerializer.SerializeToElement(error.Details);
        Assert.Equal("authoritative_confirmation", details.GetProperty("sources")[0].GetString());
        Assert.DoesNotContain(nameof(ICustomerRepository.SetStatus), repo.Calls);
        Assert.DoesNotContain(nameof(ICustomerRepository.AddDecision), repo.Calls);
        Assert.DoesNotContain(nameof(ICustomerRepository.Audit), repo.Calls);
        Assert.False(repo.Transaction.Committed);
    }

    [Fact]
    public async Task History_reads_append_only_legacy_payloads_without_rewriting_them()
    {
        var (service, repo) = Fixture();
        repo.HistoryRows = [new("CUSTOMER_UPDATED", "Tên hiện tại", DateTime.UtcNow, null,
            """{"action":"Cập nhật thông tin","by":"Tên đã lưu","at":"2026-11-06T00:00:00Z","version":4,"fromVersion":3,"reason":"Sửa địa chỉ"}""", "Sửa địa chỉ")];
        var history = Assert.Single((await service.Get(repo.Actor.Id, repo.Row.Code, default)).History);
        Assert.Equal("Tên đã lưu", history.By);
        Assert.Equal((3, 4, "Sửa địa chỉ"), (history.FromVersion, history.Version, history.Reason));
    }

    [Fact]
    public async Task History_projects_shared_audit_snapshots_back_to_customer_field_changes()
    {
        var (service, repo) = Fixture();
        repo.HistoryRows = [new("CUSTOMER_UPDATED", "Nhân viên", DateTime.UtcNow,
            """{"name":"Tên cũ","phone":"0900000000","version":3}""",
            """{"name":"Tên mới","phone":"0900000000","version":4}""", "Đổi tên")];
        var history = Assert.Single((await service.Get(repo.Actor.Id, repo.Row.Code, default)).History);
        var change = Assert.Single(history.Changes!);
        Assert.Equal("name", change.Field);
        Assert.Equal("Tên cũ", Assert.IsType<JsonElement>(change.Before).GetString());
        Assert.Equal("Tên mới", Assert.IsType<JsonElement>(change.After).GetString());
        Assert.Equal((3, 4, "Đổi tên"), (history.FromVersion, history.Version, history.Reason));
    }

    [Theory]
    [InlineData("CONTACT_ADDED", "{}", """{"person":{"name":"Hà"}}""", "personName", "", "Hà")]
    [InlineData("CONTACT_EDITED", """{"person":{"name":"Hà"}}""", """{"person":{"name":"Thu Hà"}}""", "personName", "Hà", "Thu Hà")]
    [InlineData("CONTACT_REMOVED", """{"person":{"name":"Thu Hà"}}""", "{}", "personName", "Thu Hà", "")]
    [InlineData("CONTACT_PRIMARY", """{"primary":"Lan"}""", """{"primary":"Thu Hà"}""", "contactName", "Lan", "Thu Hà")]
    public async Task History_distinguishes_a_persons_name_from_assignment_of_the_primary_contact(
        string action, string before, string after, string field, string oldName, string newName)
    {
        var (service, repo) = Fixture();
        var previous = System.Text.Json.Nodes.JsonNode.Parse(before)!.AsObject();
        var next = System.Text.Json.Nodes.JsonNode.Parse(after)!.AsObject();
        previous["version"] = 3;
        next["version"] = 4;
        repo.HistoryRows = [new(action, "Nhân viên", DateTime.UtcNow, previous.ToJsonString(), next.ToJsonString(), null)];

        var history = Assert.Single((await service.Get(repo.Actor.Id, repo.Row.Code, default)).History);
        var change = Assert.Single(history.Changes!);
        Assert.Equal((field, oldName, newName), (change.Field, Assert.IsType<string>(change.Before), Assert.IsType<string>(change.After)));
    }
}
