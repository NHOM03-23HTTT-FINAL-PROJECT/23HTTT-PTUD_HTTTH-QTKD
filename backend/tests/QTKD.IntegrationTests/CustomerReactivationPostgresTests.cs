using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using QTKD.Application.Features.Customers;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Customers;
using QTKD.Infrastructure.Persistence;
using Customer = QTKD.Domain.Entities.Customer;
using CustomerStatus = QTKD.Domain.Enums.ActiveStatus;
using AreaStatus = QTKD.Domain.Enums.ActiveStatus;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class LocalCustomerPostgresFactAttribute : FactAttribute
{
    public LocalCustomerPostgresFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("QTKD_CUSTOMER_TEST_DISPOSABLE") != "true")
            Skip = "Requires the explicitly disposable loopback customer database migrated by QTKD.DbTool.";
    }
}

public sealed partial class CustomerReactivationPostgresTests
{
    private sealed class ControlledSource : ICustomerStatusSource
    {
        public bool Complete { get; set; }
        public bool Allowed { get; set; }
        public bool Missing { get; set; }
        public string? Basis { get; set; } = "Xác nhận Kế toán thử nghiệm";
        public string CheckStatus { get; set; } = "met";
        public TaskCompletionSource<bool>? Started { get; set; }
        public TaskCompletionSource<bool>? Continue { get; set; }
        public bool SuspensionComplete { get; set; }
        public SuspensionImpact[] SuspensionItems { get; set; } = [];
        public string Revision { get; set; } = "review-1";
        public string[] Notifications { get; set; } = ["Kế toán"];
        public TaskCompletionSource<bool>? SuspensionStarted { get; set; }
        public TaskCompletionSource<bool>? SuspensionContinue { get; set; }
        public async Task<SuspensionSourceResult> Suspension(Guid customerId, Guid actorId, bool forConfirmation, CancellationToken ct)
        {
            if (forConfirmation)
            {
                SuspensionStarted?.TrySetResult(true);
                if (SuspensionContinue is { } continuation) await continuation.Task.WaitAsync(ct);
            }
            return new(SuspensionComplete, SuspensionItems, SuspensionComplete ? [] : ["job"],
                SuspensionComplete ? [] : ["operations_jobs"], Revision, Notifications);
        }

        public async Task<ReactivationSourceResult> Reactivation(Guid customerId,
            Guid actorId, string? reasonGroup, StatusException? exception, CancellationToken ct)
        {
            Started?.TrySetResult(true);
            if (Continue is { } continuation) await continuation.Task.WaitAsync(ct);
            return new(Complete, Allowed, Missing ? ["debt"] : [],
                [new("debt", "Công nợ", CheckStatus, "Nguồn kiểm thử có kiểm soát")], Basis, Notifications);
        }
    }

    private sealed class CustomerFactory(string connection, ControlledSource source, bool productionSource = false, bool browser = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Identity"] = connection,
                ["Jwt:SigningKey"] = "isolated-customer-test-signing-key-at-least-32-bytes",
                ["Notifications:Delivery:Enabled"] = browser ? "true" : "false",
                ["Notifications:Delivery:PollSeconds"] = "1",
                ["Cors:Origins:0"] = browser ? "http://localhost:5175" : "http://localhost:5173",
                ["Jwt:Issuer"] = "qtkd-api", ["Jwt:Audience"] = "qtkd-web"
            }));
            builder.ConfigureTestServices(services =>
            {
                if (productionSource) return;
                services.RemoveAll<ICustomerStatusSource>();
                services.AddSingleton<ICustomerStatusSource>(source);
            });
        }
    }

    private sealed class Fixture(NpgsqlConnection db, CustomerFactory factory, Dictionary<string, Guid> users,
        Dictionary<string, string> names, ControlledSource source) : IAsyncDisposable
    {
        public NpgsqlConnection Db => db;
        public async Task<int> PublishNotifications()
        {
            await using var scope = factory.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<INotificationDeliveryRepository>()
                .PublishPendingAsync(1000, null, default);
        }
        private Guid? previousManager;
        private bool restoreManager;
        public async Task AssignSalesManager()
        {
            await using var read = new NpgsqlCommand("SELECT manager_id FROM qtkd.department WHERE code='KD'", db);
            var value = await read.ExecuteScalarAsync(); previousManager = value is Guid id ? id : null;
            await Execute("UPDATE qtkd.department SET manager_id=@id WHERE code='KD'", ("id", users["manager"]));
            restoreManager = true;
        }
        public ControlledSource Source => source;
        public Dictionary<string, Guid> Users => users;
        public Dictionary<string, string> Names => names;
        public static async Task<Fixture> Create(bool productionSource = false, bool browser = false)
        {
            var port = int.Parse(Environment.GetEnvironmentVariable("QTKD_CUSTOMER_TEST_PORT") ?? "0");
            if (port is < 1024 or > 65535) throw new InvalidOperationException("Explicit loopback test port required.");
            var connection = $"Host=127.0.0.1;Port={port};Database=qtkdtest;Username=postgres;Password=qtkd-test-only;SSL Mode=Disable";
            var db = new NpgsqlConnection(connection); await db.OpenAsync();
            var prefix = "reactivate." + Guid.NewGuid().ToString("N")[..10];
            var users = new Dictionary<string, Guid>(); var names = new Dictionary<string, string>();
            foreach (var (name, role, department) in new[] { ("manager", "SalesManager", "KD"), ("staff", "SalesStaff", "KD"),
                ("other", "SalesStaff", "KD"), ("outside", "OperationsStaff", "KT"), ("accountant", "Accountant", "KTOAN") })
            {
                names[name] = prefix + "." + name;
                await using var cmd = new NpgsqlCommand("""
                    INSERT INTO qtkd.user_account(username,company_email,password_hash,full_name,department_id,role,status,must_change_password)
                    SELECT @name,@email,@hash,@name,department_id,@role::qtkd.user_role,'Active',false
                    FROM qtkd.department WHERE code=@department RETURNING user_account_id
                    """, db);
                cmd.Parameters.AddWithValue("name", names[name]); cmd.Parameters.AddWithValue("email", names[name] + "@example.invalid");
                cmd.Parameters.AddWithValue("hash", BCrypt.Net.BCrypt.HashPassword("Customer.Test@2026", 10));
                cmd.Parameters.AddWithValue("role", role); cmd.Parameters.AddWithValue("department", department);
                users[name] = (Guid)(await cmd.ExecuteScalarAsync())!;
            }
            var source = new ControlledSource();
            var factory = new CustomerFactory(connection, source, productionSource, browser);
            if (browser) factory.UseKestrel(7158);
            return new(db, factory, users, names, source);
        }
        public void StartBrowserServer() => _ = factory.Services;

        public async Task<HttpClient> Client(string name)
        {
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
            client.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
            var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = names[name], password = "Customer.Test@2026" });
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
            return client;
        }

        // Legacy suspension history is a fixture, separate from testing the status API.
        public async Task<string> Customer(string owner = "staff", bool suspended = true, bool decision = true)
        {
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO qtkd.customer(customer_name,tax_code,address,legal_representative,phone,account_manager_id,status)
                VALUES ('Khách kiểm thử',@tax,'Địa chỉ thử','Người thử','0900000000',@owner,@status::qtkd.active_status)
                RETURNING customer_code
                """, db);
            cmd.Parameters.AddWithValue("tax", "6" + Random.Shared.Next(1_000_000_000).ToString("D9"));
            cmd.Parameters.AddWithValue("owner", users[owner]); cmd.Parameters.AddWithValue("status", suspended ? "Suspended" : "Active");
            var code = (string)(await cmd.ExecuteScalarAsync())!;
            if (suspended && decision)
                await Execute("""
                    UPDATE qtkd.customer SET status_decision_id=gen_random_uuid(), status_decision_type='Suspend', status_reason='Công nợ cũ',
                      status_confirmed_by=@actor, status_decided_at=now(), status_review_metadata='{"reasonGroup":"CONG_NO","plan":[]}'::jsonb
                    WHERE customer_code=@code
                    """, ("actor", users["manager"]), ("code", code));
            return code;
        }
        public async Task Execute(string sql, params (string Name, object Value)[] args)
        {
            await using var cmd = new NpgsqlCommand(sql, db);
            foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
            await cmd.ExecuteNonQueryAsync();
        }
        public async Task<long> Count(string sql, Guid id)
        {
            await using var cmd = new NpgsqlCommand(sql, db); cmd.Parameters.AddWithValue("id", id);
            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }
        public async ValueTask DisposeAsync()
        {
            factory.Dispose();
            if (restoreManager)
            {
                await using var restore = new NpgsqlCommand("UPDATE qtkd.department SET manager_id=@id WHERE code='KD'", db);
                restore.Parameters.Add("id", NpgsqlTypes.NpgsqlDbType.Uuid).Value = (object?)previousManager ?? DBNull.Value;
                await restore.ExecuteNonQueryAsync();
            }
            await db.DisposeAsync();
        }
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string path, object body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }
    private static async Task<string?> Error(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
    private static object Reactivate(int version = 1, string reason = "Tiếp tục hợp tác") =>
        new { baseVersion = version, reason, evidence = Array.Empty<object>() };

    [LocalCustomerPostgresFact]
    public async Task Customer_and_area_statuses_round_trip_through_the_same_postgres_enum()
    {
        await using var fixture = await Fixture.Create();
        var code = await fixture.Customer(suspended: false);
        var connection = new NpgsqlConnectionStringBuilder(fixture.Db.ConnectionString)
        {
            Password = "qtkd-test-only"
        };
        await using var db = new QtkdDbContext(QtkdPersistence.Options(connection.ConnectionString));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var areaId = await db.Areas.Where(area => area.Level == 3).Select(area => area.AreaId).FirstAsync();

        foreach (var suspended in new[] { true, false })
        {
            var customerStatus = suspended ? CustomerStatus.Suspended : CustomerStatus.Active;
            var areaStatus = suspended ? AreaStatus.Suspended : AreaStatus.Active;
            var customer = await db.Set<Customer>().SingleAsync(item => item.CustomerCode == code);
            var area = await db.Areas.SingleAsync(item => item.AreaId == areaId);
            customer.Status = customerStatus;
            area.Status = areaStatus;
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            Assert.Equal(customerStatus, (await db.Set<Customer>().SingleAsync(item =>
                item.CustomerCode == code && item.Status == customerStatus)).Status);
            Assert.Equal(areaStatus, (await db.Areas.SingleAsync(item =>
                item.AreaId == areaId && item.Status == areaStatus)).Status);
            db.ChangeTracker.Clear();
        }

        await transaction.RollbackAsync();
    }

    [LocalCustomerPostgresFact]
    public async Task Duplicate_tax_returns_reference_only_inside_scope_and_does_not_write_history()
    {
        await using var f = await Fixture.Create();
        using var staff = await f.Client("staff");
        foreach (var (owner, suspended) in new[] { ("staff", false), ("other", false), ("staff", true), ("outside", false) })
        {
            var code = await f.Customer(owner, suspended);
            string tax; Guid id;
            await using (var lookup = new NpgsqlCommand("SELECT tax_code,customer_id FROM qtkd.customer WHERE customer_code=@code", f.Db))
            {
                lookup.Parameters.AddWithValue("code", code);
                await using var reader = await lookup.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                tax = reader.GetString(0); id = reader.GetGuid(1);
            }
            var response = await Post(staff, "/api/v1/customers", new { draft = new
            {
                name = "Hồ sơ không được tạo trùng", taxCode = tax, address = "Địa chỉ thử",
                representative = "Người thử", phone = "0900000000", serviceGroups = Array.Empty<string>()
            } }, Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("DUPLICATE_TAX_CODE", body.GetProperty("code").GetString());
            var existing = body.GetProperty("existing");
            // Staff only see the customers they manage, so a peer's record is not described either.
            if (owner is "outside" or "other")
                Assert.Equal(JsonValueKind.Null, existing.ValueKind);
            else
            {
                Assert.Equal(code, existing.GetProperty("code").GetString());
                Assert.Equal(tax, existing.GetProperty("taxCode").GetString());
                Assert.Equal("Khách kiểm thử", existing.GetProperty("name").GetString());
                Assert.Equal(suspended ? "suspended" : "active", existing.GetProperty("status").GetString());
            }
            Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.customer WHERE customer_id=@id", id));
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.idempotency_request WHERE operation LIKE 'customer:%' AND response->>'customerId'=@id::text", id));
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id", id));
        }
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_requires_current_permission_reason_version_csrf_and_complete_review()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager"); using var staff = await f.Client("staff");
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(path + "/suspension-review")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(staff, path + "/suspend", Suspend("any"), Guid.NewGuid().ToString())).StatusCode);
        manager.DefaultRequestHeaders.Remove("X-QTKD-CSRF");
        Assert.Equal("CSRF_REJECTED", await Error(await Post(manager, path + "/suspend", Suspend("any"), Guid.NewGuid().ToString())));
        manager.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", await Error(await Post(manager, path + "/suspend", Suspend("any"))));
        Assert.Equal("VALIDATION", await Error(await Post(manager, path + "/suspend", Suspend("any", reason: " "), Guid.NewGuid().ToString())));
        Assert.Equal("VALIDATION", await Error(await Post(manager, path + "/suspend", Suspend("any") with { ReasonGroup = "FAKE" }, Guid.NewGuid().ToString())));
        Assert.Equal("EVIDENCE_UNAVAILABLE", await Error(await Post(manager, path + "/suspend",
            Suspend("any") with { Evidence = [new("untrusted.pdf", 100)] }, Guid.NewGuid().ToString())));
        Assert.Equal("IMMUTABLE_FIELD", await Error(await Post(manager, path + "/suspend", new { actorId = f.Users["manager"] }, Guid.NewGuid().ToString())));
        Assert.Equal("VALIDATION", await Error(await Post(manager, path + "/suspend", Suspend("any") with { Plan = [null!] }, Guid.NewGuid().ToString())));
        Assert.Equal("CONFLICT", await Error(await Post(manager, path + "/suspend", Suspend("any", version: 9), Guid.NewGuid().ToString())));
        var review = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Contains(review.GetProperty("failedKinds").EnumerateArray(), x => x.GetString() == "job");
        Assert.Equal("REVIEW_INCOMPLETE", await Error(await Post(manager, path + "/suspend",
            Suspend(review.GetProperty("reviewToken").GetString()!), Guid.NewGuid().ToString())));
        var view = await manager.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal("active", view.GetProperty("status").GetString()); Assert.Equal(1, view.GetProperty("version").GetInt32());
        Assert.Empty(view.GetProperty("statusDecisions").EnumerateArray());
    }

    private static SuspendCustomerRequest Suspend(string token, int version = 1, string reason = "Tạm ngưng hợp tác", StatusPlanItem[]? plan = null, string? note = null) =>
        new(version, "KHAC", reason, [], plan ?? [], note, token);
    private static async Task<string> ReviewToken(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<JsonElement>(path + "/suspension-review")).GetProperty("reviewToken").GetString()!;

    [LocalCustomerPostgresFact]
    public async Task Debt_suspension_asks_accounting_and_reactivation_waits_for_its_reply()
    {
        await using var f = await Fixture.Create(productionSource: true);
        using var manager = await f.Client("manager"); using var accountant = await f.Client("accountant"); using var outside = await f.Client("outside");
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var suspend = Suspend(await ReviewToken(manager, path)) with { ReasonGroup = "CONG_NO", Reason = "Công nợ quá hạn." };
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", suspend, Guid.NewGuid().ToString())).StatusCode);

        var inbox = await accountant.GetFromJsonAsync<JsonElement>("/api/v1/customer-coordination/inbox");
        var request = Assert.Single(inbox.EnumerateArray(), i => i.GetProperty("customerCode").GetString() == code);
        Assert.Equal("KTOAN", request.GetProperty("department").GetString());
        Assert.DoesNotContain("..", request.GetProperty("content").GetString());
        var id = request.GetProperty("id").GetString();
        Assert.DoesNotContain((await outside.GetFromJsonAsync<JsonElement>("/api/v1/customer-coordination/inbox")).EnumerateArray(),
            i => i.GetProperty("customerCode").GetString() == code);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(outside, $"/api/v1/customer-coordination/{id}/reply", new { reply = "Không phải phòng tôi" })).StatusCode);

        var waiting = await manager.GetFromJsonAsync<JsonElement>(path + "/reactivation-context");
        Assert.False(waiting.GetProperty("canReactivate").GetBoolean());
        Assert.Equal("unmet", waiting.GetProperty("checks")[0].GetProperty("status").GetString());
        var version = (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("version").GetInt32();
        Assert.Equal("CONDITIONS_NOT_MET", await Error(await Post(manager, path + "/reactivate", Reactivate(version), Guid.NewGuid().ToString())));

        Assert.Equal(HttpStatusCode.OK, (await Post(accountant, $"/api/v1/customer-coordination/{id}/reply", new { reply = "Đã thu đủ công nợ" })).StatusCode);
        Assert.Equal("ALREADY_REPLIED", await Error(await Post(accountant, $"/api/v1/customer-coordination/{id}/reply", new { reply = "Lần hai" })));
        var status = await manager.GetFromJsonAsync<JsonElement>(path + "/coordination");
        Assert.Equal("Đã thu đủ công nợ", Assert.Single(status.EnumerateArray()).GetProperty("reply").GetString());

        var ready = await manager.GetFromJsonAsync<JsonElement>(path + "/reactivation-context");
        Assert.True(ready.GetProperty("canReactivate").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(version), Guid.NewGuid().ToString())).StatusCode);
        var reactivated = await manager.GetFromJsonAsync<JsonElement>(path);
        Assert.Contains("Đã thu đủ công nợ", reactivated.GetProperty("statusDecisions").EnumerateArray().Last().GetProperty("basis").GetString());
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_is_atomic_idempotent_concurrent_and_enqueues_only_configured_notifications()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.SuspensionComplete = true;
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var request = Suspend(await ReviewToken(manager, path));
        await f.Execute("ALTER TABLE qtkd.notification ADD CONSTRAINT customer_test_reject CHECK (record_type <> 'Customer') NOT VALID");
        try
        {
            Assert.Equal(HttpStatusCode.Conflict, (await Post(manager, path + "/suspend", request with { Reason = "simulate suspend failure" }, Guid.NewGuid().ToString())).StatusCode);
            var unchanged = await manager.GetFromJsonAsync<JsonElement>(path);
            Assert.Equal("active", unchanged.GetProperty("status").GetString()); Assert.Equal(1, unchanged.GetProperty("version").GetInt32());
            Assert.Empty(unchanged.GetProperty("statusDecisions").EnumerateArray());
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE actor_id=@id AND action='CUSTOMER_SUSPENDED'", f.Users["manager"]));
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.idempotency_request WHERE actor_id=@id AND operation='customer:suspend'", f.Users["manager"]));
        }
        finally { await f.Execute("ALTER TABLE qtkd.notification DROP CONSTRAINT customer_test_reject"); }
        var keys = new[] { Guid.NewGuid().ToString(), Guid.NewGuid().ToString() };
        var responses = await Task.WhenAll(keys.Select(key => Post(manager, path + "/suspend", request, key)));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(r => r.StatusCode).Order().ToArray());
        var winner = Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.OK);
        var result = await responses[winner].Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("suspended", result.GetProperty("customer").GetProperty("status").GetString());
        Assert.Equal(2, result.GetProperty("customer").GetProperty("version").GetInt32());
        Assert.True((await (await Post(manager, path + "/suspend", request, keys[winner])).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replayed").GetBoolean());
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", await Error(await Post(manager, path + "/suspend", request with { Reason = "Other" }, keys[winner])));
        Assert.Equal("ALREADY_IN_STATUS", await Error(await Post(manager, path + "/suspend", request, Guid.NewGuid().ToString())));
        Assert.Single(result.GetProperty("customer").GetProperty("statusDecisions").EnumerateArray());
        Assert.Equal(1, await f.Count("SELECT count(DISTINCT n.source_event_key) FROM qtkd.notification n JOIN qtkd.customer d ON n.source_event_key='customer:decision:'||d.status_decision_id::text WHERE d.status_confirmed_by=@id", f.Users["manager"]));
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE actor_id=@id AND action='CUSTOMER_SUSPENDED'", f.Users["manager"]));
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.idempotency_request WHERE actor_id=@id AND operation='customer:suspend'", f.Users["manager"]));
        // No extra routing still records the decision for the active Sales audience.
        f.Source.Notifications = [];
        var noNoticePath = "/api/v1/customers/" + await f.Customer(suspended: false);
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, noNoticePath + "/suspend", Suspend(await ReviewToken(manager, noNoticePath)), Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(2, await f.Count("SELECT count(DISTINCT n.source_event_key) FROM qtkd.notification n JOIN qtkd.customer d ON n.source_event_key='customer:decision:'||d.status_decision_id::text WHERE d.status_confirmed_by=@id", f.Users["manager"]));
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_rechecks_impact_snapshot_and_requires_each_plan_and_coordination_basis()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.SuspensionComplete = true;
        f.Source.SuspensionItems = [new("contract:fixture", "contract", "Còn hiệu lực", "HD-TEST", "Hợp đồng thử", "Không hủy",
            "Active", "info", "Pháp chế", ["Giữ nguyên"], "Hợp đồng giữ Active")];
        var path = "/api/v1/customers/" + await f.Customer(suspended: false);
        var token = await ReviewToken(manager, path);
        f.Source.Revision = "changed-after-review";
        Assert.Equal("REVIEW_CHANGED", await Error(await Post(manager, path + "/suspend", Suspend(token), Guid.NewGuid().ToString())));
        token = await ReviewToken(manager, path);
        foreach (var plan in new[] { Array.Empty<StatusPlanItem>(), new[] { new StatusPlanItem("fake", "Giữ nguyên") },
            new[] { new StatusPlanItem("contract:fixture", "Tự hủy") }, new[] { new StatusPlanItem("contract:fixture", "Giữ nguyên"), new StatusPlanItem("contract:fixture", "Giữ nguyên") } })
            Assert.Equal("PLAN_INCOMPLETE", await Error(await Post(manager, path + "/suspend", Suspend(token, plan: plan, note: "Căn cứ thử"), Guid.NewGuid().ToString())));
        var request = Suspend(token, plan: [new("contract:fixture", "Giữ nguyên")]);
        Assert.Equal("PLAN_INCOMPLETE", await Error(await Post(manager, path + "/suspend", request, Guid.NewGuid().ToString())));
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", request with { CoordinationNote = "Pháp chế thống nhất theo văn bản thử" }, Guid.NewGuid().ToString())).StatusCode);
        var context = await manager.GetFromJsonAsync<JsonElement>(path + "/reactivation-context");
        var saved = Assert.Single(context.GetProperty("suspension").GetProperty("plan").EnumerateArray());
        Assert.Equal("contract", saved.GetProperty("kind").GetString()); Assert.Equal("Giữ nguyên", saved.GetProperty("option").GetString());
    }

    [LocalCustomerPostgresFact]
    public async Task Status_actions_require_sales_manager_role_and_scope_and_delegation_routes_are_removed()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager"); using var staff = await f.Client("staff");
        f.Source.Complete = f.Source.Allowed = f.Source.SuspensionComplete = true;
        foreach (var suspended in new[] { false, true })
        {
            var path = "/api/v1/customers/" + await f.Customer(suspended: suspended);
            var permission = await staff.GetFromJsonAsync<JsonElement>(path + "/status-permissions");
            Assert.False(permission.GetProperty("canSuspend").GetBoolean()); Assert.False(permission.GetProperty("canReactivate").GetBoolean());
            var allowed = await manager.GetFromJsonAsync<JsonElement>(path + "/status-permissions");
            Assert.True(allowed.GetProperty("canSuspend").GetBoolean()); Assert.True(allowed.GetProperty("canReactivate").GetBoolean());
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(path + "/suspension-review")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(path + "/reactivation-context")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(staff, path + "/suspend", Suspend("unused"), Guid.NewGuid().ToString())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(staff, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())).StatusCode);
        }
        var hidden = "/api/v1/customers/" + await f.Customer("outside");
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(hidden + "/status-permissions")).StatusCode);
        foreach (var client in new[] { staff, manager })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/customers/delegations/candidates")).StatusCode);
            var removed = await client.PostAsJsonAsync("/api/v1/customers/delegations", new { granteeId = f.Users["staff"], action = "suspend" });
            Assert.Contains(removed.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        }
    }

    [LocalCustomerPostgresFact]
    public async Task Production_suspension_source_reads_real_contracts_and_rounds_without_leaking_restricted_records()
    {
        await using var f = await Fixture.Create(productionSource: true); using var manager = await f.Client("manager"); using var staff = await f.Client("staff");
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        await f.Execute("""
            INSERT INTO qtkd.contract(customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
            SELECT c.customer_id,'Visible review fixture','Logistics','2026-01-01','2027-01-01',1000,'30 ngày','Review','Approved',u.user_account_id,u.department_id
            FROM qtkd.customer c JOIN qtkd.user_account u ON u.user_account_id=@owner WHERE c.customer_code=@code
            """, ("code", code), ("owner", f.Users["staff"]));
        await f.Execute("""
            INSERT INTO qtkd.contract(customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id)
            SELECT c.customer_id,'Hidden peer contract','Logistics','2026-01-01','2027-01-01',1000,'30 ngày','Review','Approved',u.user_account_id,u.department_id
            FROM qtkd.customer c JOIN qtkd.user_account u ON u.user_account_id=@owner WHERE c.customer_code=@code
            """, ("code", code), ("owner", f.Users["other"]));
        await f.Execute("""
            INSERT INTO qtkd.approval_round(record_type,contract_id,record_version,round_no,submitted_by,result,record_snapshot)
            SELECT 'Contract',k.contract_id,k.version,1,k.owner_id,'Running','{}'::jsonb FROM qtkd.contract k
            JOIN qtkd.customer c USING(customer_id) WHERE c.customer_code=@code AND k.owner_id=@owner
            """, ("code", code), ("owner", f.Users["staff"]));
        var unassignedManager = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Empty(unassignedManager.GetProperty("items").EnumerateArray());
        Assert.Contains(unassignedManager.GetProperty("missingSources").EnumerateArray(), x => x.GetString() == "restricted_contracts");
        await f.AssignSalesManager();
        var review = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Equal(3, review.GetProperty("items").GetArrayLength());
        Assert.Empty(review.GetProperty("missingSources").EnumerateArray());
        Assert.Contains(review.GetProperty("notificationDepartments").EnumerateArray(), d => d.GetString() == "Kinh doanh");
        var oldToken = review.GetProperty("reviewToken").GetString();
        await f.Execute("UPDATE qtkd.contract SET status='Active' WHERE owner_id=@id AND title='Visible review fixture'", ("id", f.Users["staff"]));
        Assert.NotEqual(oldToken, await ReviewToken(manager, path));
        Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync(path + "/suspension-review")).StatusCode);

    }

    private static async Task<string> ContractFixture(Fixture f, string customer, string owner, string title, string status, string? parent = null)
    {
        await using var cmd = new NpgsqlCommand("""
            INSERT INTO qtkd.contract(customer_id,title,contract_type,start_date,end_date,contract_value,payment_terms,content,status,owner_id,owning_department_id,
              document_type,parent_contract_id,contract_code)
            SELECT c.customer_id,@title,'Logistics','2026-01-01','2027-01-01',1000,'30 ngày','Review',@status::qtkd.contract_status,u.user_account_id,u.department_id,
              CASE WHEN @parent::text IS NULL THEN 'Contract' ELSE 'Appendix' END::qtkd.contract_document_type,
              (SELECT p.contract_id FROM qtkd.contract p WHERE p.contract_code=@parent::text),
              CASE WHEN @parent::text IS NULL THEN 'HD-T' ELSE 'PL-T' END || substr(md5(random()::text),1,8)
            FROM qtkd.customer c JOIN qtkd.user_account u ON u.user_account_id=@owner WHERE c.customer_code=@customer
            RETURNING contract_code
            """, f.Db);
        cmd.Parameters.AddWithValue("customer", customer); cmd.Parameters.AddWithValue("owner", f.Users[owner]);
        cmd.Parameters.AddWithValue("title", title); cmd.Parameters.AddWithValue("status", status);
        cmd.Parameters.Add("parent", NpgsqlTypes.NpgsqlDbType.Text).Value = (object?)parent ?? DBNull.Value;
        return (string)(await cmd.ExecuteScalarAsync())!;
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_review_lists_department_appendices_and_their_running_rounds_and_allows_confirmation()
    {
        await using var f = await Fixture.Create(productionSource: true); using var manager = await f.Client("manager");
        await f.AssignSalesManager();
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var parent = await ContractFixture(f, code, "staff", "Hợp đồng gốc", "Active");
        var active = await ContractFixture(f, code, "staff", "Phụ lục chỉnh giá", "Active", parent);
        var reviewing = await ContractFixture(f, code, "other", "Phụ lục đang duyệt", "UnderReview", parent);
        await f.Execute("""
            INSERT INTO qtkd.approval_round(record_type,contract_id,record_version,round_no,submitted_by,result,record_snapshot)
            SELECT 'Contract',contract_id,version,1,owner_id,'Running','{}'::jsonb FROM qtkd.contract WHERE contract_code=@code
            """, ("code", reviewing));

        var review = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Empty(review.GetProperty("missingSources").EnumerateArray());
        Assert.Empty(review.GetProperty("failedKinds").EnumerateArray());
        var items = review.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, items.Length);
        var appendix = Assert.Single(items, i => i.GetProperty("code").GetString() == active);
        Assert.Equal("contract", appendix.GetProperty("kind").GetString());
        Assert.Equal("Phụ lục còn hiệu lực hoặc đã duyệt", appendix.GetProperty("kindNote").GetString());
        Assert.StartsWith($"{active} (phụ lục của {parent})", appendix.GetProperty("title").GetString());
        var round = Assert.Single(items, i => i.GetProperty("kind").GetString() == "approval");
        Assert.Equal(reviewing, round.GetProperty("code").GetString());
        Assert.StartsWith($"{reviewing} (phụ lục của {parent}) · Lượt duyệt 1", round.GetProperty("title").GetString());
        var parentItem = Assert.Single(items, i => i.GetProperty("code").GetString() == parent);
        Assert.StartsWith(parent + " · ", parentItem.GetProperty("title").GetString());

        var plan = items.Select(i => new StatusPlanItem(i.GetProperty("id").GetString()!,
            i.GetProperty("options")[0].GetString()!)).ToArray();
        var request = Suspend(review.GetProperty("reviewToken").GetString()!, plan: plan, note: "Pháp chế theo dõi phụ lục");
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", request, Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal("suspended", (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString());
        Assert.Equal(2, await f.Count("""
            SELECT count(*) FROM qtkd.contract k JOIN qtkd.customer c USING(customer_id)
            WHERE c.account_manager_id=@id AND k.document_type='Appendix' AND k.status IN ('Active','UnderReview')
            """, f.Users["staff"]));
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_review_lists_signed_contracts_and_appendices_awaiting_their_start_date()
    {
        await using var f = await Fixture.Create(productionSource: true); using var manager = await f.Client("manager");
        await f.AssignSalesManager();
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var contract = await ContractFixture(f, code, "staff", "Hợp đồng đã ký chờ hiệu lực", "Signed");
        var appendix = await ContractFixture(f, code, "staff", "Phụ lục đã ký", "Signed", contract);
        await ContractFixture(f, code, "staff", "Hợp đồng nháp", "Draft");

        var review = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Empty(review.GetProperty("missingSources").EnumerateArray());
        var items = review.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(new[] { appendix, contract }.Order(), items.Select(i => i.GetProperty("code").GetString()!).Order());
        Assert.All(items, i => Assert.Equal("Signed", i.GetProperty("statusLabel").GetString()));

        var plan = items.Select(i => new StatusPlanItem(i.GetProperty("id").GetString()!, i.GetProperty("options")[0].GetString()!)).ToArray();
        var request = Suspend(review.GetProperty("reviewToken").GetString()!, plan: plan, note: "Pháp chế theo dõi hợp đồng đã ký");
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", request, Guid.NewGuid().ToString())).StatusCode);
        Assert.Equal(2, await f.Count("""
            SELECT count(*) FROM qtkd.contract k JOIN qtkd.customer c USING(customer_id)
            WHERE c.account_manager_id=@id AND k.status='Signed'
            """, f.Users["staff"]));
    }

    [LocalCustomerPostgresFact]
    public async Task Suspension_review_blocks_an_appendix_of_another_department()
    {
        await using var f = await Fixture.Create(productionSource: true); using var manager = await f.Client("manager");
        await f.AssignSalesManager();
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var parent = await ContractFixture(f, code, "staff", "Hợp đồng gốc", "Active");
        await ContractFixture(f, code, "outside", "Phụ lục phòng khác", "Approved", parent);

        var review = await manager.GetFromJsonAsync<JsonElement>(path + "/suspension-review");
        Assert.Contains(review.GetProperty("missingSources").EnumerateArray(), x => x.GetString() == "restricted_contracts");
        var item = Assert.Single(review.GetProperty("items").EnumerateArray());
        Assert.Equal(parent, item.GetProperty("code").GetString());
        var request = Suspend(review.GetProperty("reviewToken").GetString()!,
            plan: [new(item.GetProperty("id").GetString()!, item.GetProperty("options")[0].GetString()!)], note: "Căn cứ thử");
        Assert.Equal("REVIEW_INCOMPLETE", await Error(await Post(manager, path + "/suspend", request, Guid.NewGuid().ToString())));
        Assert.Equal("active", (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString());
    }

    [LocalCustomerPostgresFact]
    public async Task Reactivation_checks_sources_version_idempotency_concurrency_and_atomic_history()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager"); using var staff = await f.Client("staff");
        var code = await f.Customer(); var path = "/api/v1/customers/" + code;
        using var forbidden = await Post(staff, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString());
        Assert.True(forbidden.StatusCode == HttpStatusCode.Forbidden,
            $"Expected Forbidden, got {forbidden.StatusCode}: {await forbidden.Content.ReadAsStringAsync()}");
        manager.DefaultRequestHeaders.Remove("X-QTKD-CSRF");
        Assert.Equal("CSRF_REJECTED", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        manager.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", await Error(await Post(manager, path + "/reactivate", Reactivate())));
        Assert.Equal("VALIDATION", await Error(await Post(manager, path + "/reactivate", Reactivate(reason: " "), Guid.NewGuid().ToString())));
        Assert.Equal("EVIDENCE_UNAVAILABLE", await Error(await Post(manager, path + "/reactivate",
            new { baseVersion = 1, reason = "File not stored", evidence = new[] { new { name = "fake.pdf", size = 100 } } }, Guid.NewGuid().ToString())));
        Assert.Equal("CONFLICT", await Error(await Post(manager, path + "/reactivate", Reactivate(99), Guid.NewGuid().ToString())));
        var unknown = await manager.GetFromJsonAsync<JsonElement>(path + "/reactivation-context");
        Assert.False(unknown.GetProperty("canReactivate").GetBoolean());
        Assert.Equal("REVIEW_INCOMPLETE", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        f.Source.Complete = true;
        Assert.Equal("CONDITIONS_NOT_MET", await Error(await Post(manager, path + "/reactivate",
            new { baseVersion = 1, reason = "Không được tự xác nhận ngoại lệ", evidence = Array.Empty<object>(), exception = new { decisionNo = "FAKE", content = "fake" } }, Guid.NewGuid().ToString())));
        f.Source.Allowed = true; f.Source.Missing = true;
        Assert.Equal("REVIEW_INCOMPLETE", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        f.Source.Missing = false; f.Source.Basis = null;
        Assert.Equal("VALIDATION", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        f.Source.Basis = "Xác nhận từ nguồn thử"; f.Source.CheckStatus = "unmet";
        Assert.Equal("CONDITIONS_NOT_MET", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        f.Source.CheckStatus = "met";
        var noDecision = await f.Customer(decision: false);
        Assert.Equal("REVIEW_INCOMPLETE", await Error(await Post(manager, "/api/v1/customers/" + noDecision + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));

        // Force a storage failure after state/decision/audit writes; everything must roll back.
        await f.Execute("ALTER TABLE qtkd.notification ADD CONSTRAINT customer_test_reject CHECK (record_type <> 'Customer') NOT VALID");
        try
        {
            Assert.Equal(HttpStatusCode.Conflict, (await Post(manager, path + "/reactivate", Reactivate(reason: "simulate outbox failure"), Guid.NewGuid().ToString())).StatusCode);
            var unchanged = await manager.GetFromJsonAsync<JsonElement>(path);
            Assert.Equal("suspended", unchanged.GetProperty("status").GetString()); Assert.Equal(1, unchanged.GetProperty("version").GetInt32());
            Assert.Single(unchanged.GetProperty("statusDecisions").EnumerateArray());
        }
        finally { await f.Execute("ALTER TABLE qtkd.notification DROP CONSTRAINT customer_test_reject"); }

        var keys = new[] { Guid.NewGuid().ToString(), Guid.NewGuid().ToString() };
        var responses = await Task.WhenAll(keys.Select(key => Post(manager, path + "/reactivate", Reactivate(), key)));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(r => r.StatusCode).Order().ToArray());
        var winner = Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.OK);
        var success = await responses[winner].Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("active", success.GetProperty("customer").GetProperty("status").GetString());
        Assert.Equal(2, success.GetProperty("customer").GetProperty("version").GetInt32());
        Assert.True((await (await Post(manager, path + "/reactivate", Reactivate(), keys[winner])).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("replayed").GetBoolean());
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", await Error(await Post(manager, path + "/reactivate", Reactivate(reason: "Other body"), keys[winner])));
        Assert.Equal("ALREADY_IN_STATUS", await Error(await Post(manager, path + "/reactivate", Reactivate(2), Guid.NewGuid().ToString())));
        await using var find = new NpgsqlCommand("SELECT customer_id FROM qtkd.customer WHERE customer_code=@code", f.Db);
        find.Parameters.AddWithValue("code", code); var id = (Guid)(await find.ExecuteScalarAsync())!;
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.customer WHERE customer_id=@id AND status_decision_type='Reactivate'", id)); // only the latest decision is kept on the customer
        Assert.True(await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND source_event_key IS NOT NULL", id) > 0);
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id AND action='CUSTOMER_REACTIVATED'", id));
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.idempotency_request WHERE response->>'customerId'=@id::text AND operation='customer:reactivate'", id));
    }

    [LocalCustomerPostgresFact]
    public async Task Customer_audit_and_notifications_use_shared_fields_and_queue_without_duplicate_delivery()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager"); using var staff = await f.Client("staff");
        f.Source.SuspensionComplete = f.Source.Complete = f.Source.Allowed = true; f.Source.Notifications = ["Kinh doanh", "KD"];
        var code = await f.Customer(suspended: false); var path = "/api/v1/customers/" + code;
        var key = Guid.NewGuid().ToString(); var request = Suspend(await ReviewToken(manager, path));
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", request, key)).StatusCode);
        await using var find = new NpgsqlCommand("SELECT customer_id FROM qtkd.customer WHERE customer_code=@code", f.Db);
        find.Parameters.AddWithValue("code", code); var id = (Guid)(await find.ExecuteScalarAsync())!;
        Assert.Equal(1, await f.Count("""
            SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id AND action='CUSTOMER_SUSPENDED'
              AND status_before='Active' AND status_after='Suspended'
              AND value_before->>'version'='1' AND value_after->>'version'='2'
              AND value_before->>'name'=value_after->>'name'
            """, id));
        await Task.WhenAll(f.PublishNotifications(), f.PublishNotifications());
        var total = await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND record_type='Customer' AND send_status='Sent'", id);
        Assert.True(total >= 2);
        Assert.Equal(0, await f.Count("SELECT count(*) FROM (SELECT recipient_id FROM qtkd.notification WHERE record_id=@id GROUP BY recipient_id HAVING count(*)>1) x", id));
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/suspend", request, key)).StatusCode);
        await f.PublishNotifications();
        Assert.Equal(total, await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id", id));
        var inbox = await staff.GetFromJsonAsync<JsonElement>("/api/v1/notifications?page=1&pageSize=100");
        Assert.Contains(inbox.GetProperty("items").EnumerateArray(), n => n.GetProperty("recordId").GetGuid() == id
            && n.GetProperty("recordType").GetString() == "Customer" && n.GetProperty("recordTitle").GetString() == code);
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(2), Guid.NewGuid().ToString())).StatusCode);
        await f.PublishNotifications();
        Assert.Equal(total * 2, await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND send_status='Sent'", id));
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id AND action='CUSTOMER_REACTIVATED' AND status_before='Suspended' AND status_after='Active'", id));
    }

    [LocalCustomerPostgresFact]
    public async Task Customer_notification_publication_failure_keeps_committed_state_and_retries_same_messages()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.Complete = f.Source.Allowed = true; f.Source.Notifications = ["KD"];
        var code = await f.Customer(); var path = "/api/v1/customers/" + code;
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())).StatusCode);
        await using var find = new NpgsqlCommand("SELECT customer_id FROM qtkd.customer WHERE customer_code=@code", f.Db);
        find.Parameters.AddWithValue("code", code); var id = (Guid)(await find.ExecuteScalarAsync())!;
        await f.Execute($"ALTER TABLE qtkd.notification ADD CONSTRAINT customer_test_publish CHECK (record_id <> '{id}'::uuid OR send_status <> 'Sent'::qtkd.send_status)");
        try { await Assert.ThrowsAsync<PostgresException>(() => f.PublishNotifications()); }
        finally { await f.Execute("ALTER TABLE qtkd.notification DROP CONSTRAINT customer_test_publish"); }
        var pending = await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND send_status='Pending'", id);
        Assert.True(pending > 0);
        Assert.Equal("active", (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString());
        Assert.Equal(1, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE entity_id=@id AND action='CUSTOMER_REACTIVATED'", id));
        await f.PublishNotifications(); await f.PublishNotifications();
        Assert.Equal(pending, await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id AND send_status='Sent'", id));
        Assert.Equal(pending, await f.Count("SELECT count(*) FROM qtkd.notification WHERE record_id=@id", id));
    }

    [LocalCustomerPostgresFact]
    public async Task Invalid_notification_routing_rolls_back_before_commit_and_active_recipients_are_deduplicated()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.Complete = f.Source.Allowed = true; f.Source.Notifications = ["NOT_A_DEPARTMENT"];
        var path = "/api/v1/customers/" + await f.Customer();
        Assert.Equal("NOTIFICATION_CONFIGURATION_INVALID", await Error(await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())));
        Assert.Equal("suspended", (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString());
        await f.Execute("UPDATE qtkd.user_account SET status='Disabled' WHERE user_account_id=@id", ("id", f.Users["other"]));
        f.Source.Notifications = ["KD", "Kinh doanh", "KD"];
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(), Guid.NewGuid().ToString())).StatusCode);
        await f.PublishNotifications();
        Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.notification WHERE recipient_id=@id", f.Users["other"]));
        Assert.Equal(0, await f.Count("SELECT count(*) FROM (SELECT source_event_key,recipient_id FROM qtkd.notification WHERE source_event_key IS NOT NULL GROUP BY source_event_key,recipient_id HAVING count(*)>1) x", f.Users["other"]));
    }

    [LocalCustomerPostgresFact]
    public async Task Missing_recipient_is_a_precommit_storage_error_and_does_not_lose_or_partially_commit_a_decision()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.Complete = f.Source.Allowed = true; f.Source.Notifications = ["PC"];
        var path = "/api/v1/customers/" + await f.Customer(); var key = Guid.NewGuid().ToString();
        var recipients = new List<Guid>();
        await using (var command = new NpgsqlCommand("UPDATE qtkd.user_account SET status='Disabled' WHERE status='Active' AND department_id IN (SELECT department_id FROM qtkd.department WHERE code='PC') RETURNING user_account_id", f.Db))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) recipients.Add(reader.GetGuid(0));
        try
        {
            Assert.Equal("NOTIFICATION_RECIPIENTS_UNAVAILABLE", await Error(await Post(manager, path + "/reactivate", Reactivate(), key)));
            var current = await manager.GetFromJsonAsync<JsonElement>(path);
            Assert.Equal("suspended", current.GetProperty("status").GetString()); Assert.Equal(1, current.GetProperty("version").GetInt32());
            Assert.Single(current.GetProperty("statusDecisions").EnumerateArray());
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.idempotency_request WHERE actor_id=@id AND operation='customer:reactivate'", f.Users["manager"]));
            Assert.Equal(0, await f.Count("SELECT count(*) FROM qtkd.audit_log WHERE actor_id=@id AND action='CUSTOMER_REACTIVATED'", f.Users["manager"]));
        }
        finally { await f.Execute("UPDATE qtkd.user_account SET status='Active' WHERE user_account_id=ANY(@users)", ("users", recipients.ToArray())); }
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(), key)).StatusCode);
    }

    [LocalCustomerPostgresFact]
    public async Task Role_permission_is_rechecked_after_slow_verification_and_before_replaying_a_success()
    {
        await using var f = await Fixture.Create(); using var manager = await f.Client("manager");
        f.Source.Complete = f.Source.Allowed = true;
        var path = "/api/v1/customers/" + await f.Customer(); var key = Guid.NewGuid().ToString();
        f.Source.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Source.Continue = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Post(manager, path + "/reactivate", Reactivate(), key);
        await f.Source.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            await f.Execute("DELETE FROM qtkd.role_permission WHERE role='SalesManager' AND permission_code='customers.change-status'");
            f.Source.Continue.SetResult(true);
            Assert.Equal(HttpStatusCode.Forbidden, (await pending).StatusCode);
            Assert.Equal("suspended", (await manager.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString());
        }
        finally
        {
            f.Source.Continue.TrySetResult(true);
            await f.Execute("INSERT INTO qtkd.role_permission(role,permission_code) VALUES('SalesManager','customers.change-status') ON CONFLICT DO NOTHING");
        }
        Assert.Equal(HttpStatusCode.OK, (await Post(manager, path + "/reactivate", Reactivate(), key)).StatusCode);
        try
        {
            await f.Execute("DELETE FROM qtkd.role_permission WHERE role='SalesManager' AND permission_code='customers.change-status'");
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(manager, path + "/reactivate", Reactivate(), key)).StatusCode);
        }
        finally { await f.Execute("INSERT INTO qtkd.role_permission(role,permission_code) VALUES('SalesManager','customers.change-status') ON CONFLICT DO NOTHING"); }
    }
}
