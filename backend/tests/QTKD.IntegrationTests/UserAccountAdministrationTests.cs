using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class UserAccountAdministrationTests : IDisposable
{
    private readonly ApiFactory factory = new();
    public void Dispose() => factory.Dispose();

    private async Task<HttpClient> SignIn(string suffix = "admin")
    {
        var client = await factory.Client();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + "." + suffix, password = factory.Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    // The fixture database is created and seeded by the first client.
    private async Task Seed() => (await factory.Client()).Dispose();

    private async Task<T> Db<T>(Func<QtkdDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        var result = await query(db); await db.SaveChangesAsync(); return result;
    }

    private Task<Guid> Department(string code) => Db(db => db.Departments.Where(x => x.Code == code).Select(x => x.DepartmentId).SingleAsync());

    private static async Task<string?> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    private object NewUser(string suffix, string? email = null, string role = "NV_KD", Guid? department = null, string? password = null) => new
    {
        username = factory.Prefix + "." + suffix, email = email ?? factory.Prefix + "." + suffix + "@example.invalid",
        fullName = "User " + suffix, departmentId = department ?? factory.SalesDepartment, role, password = password ?? factory.Password,
    };

    [Fact]
    public async Task Create_is_audited_replays_the_same_key_and_rejects_reuse_with_other_data()
    {
        using var admin = await SignIn();
        async Task<HttpResponseMessage> Post(object body, string key)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/users") { Content = JsonContent.Create(body) };
            request.Headers.Add("Idempotency-Key", key);
            return await admin.SendAsync(request);
        }

        var first = await Post(NewUser("retry"), "create-retry");
        var second = await Post(NewUser("retry"), "create-retry");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var id = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(id, (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());

        var conflict = await Post(NewUser("other"), "create-retry");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("IDEMPOTENCY_CONFLICT", await Code(conflict));

        var username = factory.Prefix + ".retry";
        Assert.Equal(1, await Db(db => db.UserAccounts.CountAsync(x => x.Username == username)));
        var audit = await Db(db => db.AuditLogs.SingleAsync(x => x.EntityId == id && x.Action == "USER_CREATED"));
        Assert.Equal(factory.AdminId, audit.ActorId);
        Assert.Equal("Active", audit.StatusAfter);
        Assert.DoesNotContain(factory.Password, audit.ValueAfter);
    }

    [Fact]
    public async Task Create_validates_username_password_role_and_unique_email_including_suspended_accounts()
    {
        using var admin = await SignIn();
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/v1/users/{factory.StaffId}/suspend", new { reason = "Nghỉ việc" })).StatusCode);

        var duplicate = await admin.PostAsJsonAsync("/api/v1/users", NewUser("fresh", (factory.Prefix + ".staff@example.invalid").ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_EMAIL", await Code(duplicate));

        var duplicateName = await admin.PostAsJsonAsync("/api/v1/users", NewUser("staff", "fresh." + factory.Prefix + "@example.invalid"));
        Assert.Equal(HttpStatusCode.Conflict, duplicateName.StatusCode);
        Assert.Equal("DUPLICATE_USERNAME", await Code(duplicateName));

        var wrongRole = await admin.PostAsJsonAsync("/api/v1/users", NewUser("wrongrole", role: "NV_KTOAN"));
        Assert.Equal(HttpStatusCode.BadRequest, wrongRole.StatusCode);
        Assert.Equal("INVALID_ROLE_DEPARTMENT", await Code(wrongRole));

        var weak = await admin.PostAsJsonAsync("/api/v1/users", NewUser("weak", password: "alllowercase1!"));
        Assert.Equal("WEAK_PASSWORD", await Code(weak));

        var badName = await admin.PostAsJsonAsync("/api/v1/users", NewUser("Bad Name"));
        Assert.Equal(HttpStatusCode.BadRequest, badName.StatusCode);
        Assert.Equal("VALIDATION", await Code(badName));
    }

    [Fact]
    public async Task Suspend_revokes_sessions_is_audited_and_guards_reason_self_and_repeat()
    {
        using var admin = await SignIn();
        using var staff = await SignIn("staff");
        var path = $"/api/v1/users/{factory.StaffId}/suspend";

        var noReason = await admin.PostAsJsonAsync(path, new { reason = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal("REASON_REQUIRED", await Code(noReason));

        var self = await admin.PostAsJsonAsync($"/api/v1/users/{factory.AdminId}/suspend", new { reason = "Thử" });
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
        Assert.Equal("SELF_SUSPEND", await Code(self));

        var suspended = await admin.PostAsJsonAsync(path, new { reason = "Nghỉ việc" });
        Assert.Equal(HttpStatusCode.OK, suspended.StatusCode);
        Assert.Equal("Disabled", (await suspended.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/v1/auth/session")).StatusCode);
        var audit = await Db(db => db.AuditLogs.SingleAsync(x => x.EntityId == factory.StaffId && x.Action == "USER_SUSPENDED"));
        Assert.Equal(("Active", "Disabled", "Nghỉ việc", factory.AdminId), (audit.StatusBefore, audit.StatusAfter, audit.Note, audit.ActorId));

        var again = await admin.PostAsJsonAsync(path, new { reason = "Nghỉ việc" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("ALREADY_SUSPENDED", await Code(again));
    }

    [Fact]
    public async Task Temporarily_locked_account_can_be_suspended()
    {
        await Seed();
        await Db(async db =>
        {
            var user = await db.UserAccounts.SingleAsync(x => x.UserId == factory.TemporaryId);
            user.Status = UserStatus.TemporarilyLocked; user.LockedUntil = DateTime.UtcNow.AddMinutes(10); return 0;
        });
        using var admin = await SignIn();
        var response = await admin.PostAsJsonAsync($"/api/v1/users/{factory.TemporaryId}/suspend", new { reason = "Đăng nhập bất thường" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Disabled", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Only_one_director_can_exist_until_the_current_one_is_suspended()
    {
        using var admin = await SignIn();
        var board = await Department("BGD");
        async Task<Guid> Created(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }
        var first = await Created(await admin.PostAsJsonAsync("/api/v1/users", NewUser("director", role: "GD", department: board)));
        Assert.True(await Db(db => db.UserAccounts.Where(x => x.UserId == first).Select(x => x.CanSign).SingleAsync()));

        var second = await admin.PostAsJsonAsync("/api/v1/users", NewUser("director2", role: "GD", department: board));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("DIRECTOR_EXISTS", await Code(second));
        var promote = await admin.PutAsJsonAsync($"/api/v1/users/{factory.StaffId}", new { fullName = "Staff", departmentId = board, role = "GD", status = "Active" });
        Assert.Equal(HttpStatusCode.Conflict, promote.StatusCode);
        Assert.Equal("DIRECTOR_EXISTS", await Code(promote));

        (await admin.PostAsJsonAsync($"/api/v1/users/{first}/suspend", new { reason = "Thay Giám đốc" })).EnsureSuccessStatusCode();
        await Created(await admin.PostAsJsonAsync("/api/v1/users", NewUser("director2", role: "GD", department: board)));
        var reactivate = await admin.PostAsJsonAsync($"/api/v1/users/{first}/reactivate", new { reason = "Quay lại", departmentId = board, role = "GD" });
        Assert.Equal("DIRECTOR_EXISTS", await Code(reactivate));
    }

    [Fact]
    public async Task Last_active_system_admin_cannot_be_suspended()
    {
        await Seed();
        await Db(db => { db.Grants.Add(new RolePermission { Role = UserRole.Accountant, PermissionCode = "users.manage" }); return Task.FromResult(0); });
        using var accountant = await SignIn("accountant");
        var response = await accountant.PostAsJsonAsync($"/api/v1/users/{factory.AdminId}/suspend", new { reason = "Thử" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("LAST_ADMIN", await Code(response));
    }

    [Fact]
    public async Task Reactivate_only_suspended_accounts_with_a_role_of_the_department_and_keeps_the_password()
    {
        using var admin = await SignIn();
        var path = $"/api/v1/users/{factory.StaffId}/reactivate";
        var accounting = await Department("KTOAN");

        var active = await admin.PostAsJsonAsync(path, new { reason = "Quay lại", departmentId = accounting, role = "NV_KTOAN" });
        Assert.Equal(HttpStatusCode.Conflict, active.StatusCode);
        Assert.Equal("NOT_SUSPENDED", await Code(active));

        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/api/v1/users/{factory.StaffId}/suspend", new { reason = "Nghỉ việc" })).StatusCode);

        var noReason = await admin.PostAsJsonAsync(path, new { reason = "", departmentId = accounting, role = "NV_KTOAN" });
        Assert.Equal("REASON_REQUIRED", await Code(noReason));
        var wrongRole = await admin.PostAsJsonAsync(path, new { reason = "Quay lại", departmentId = accounting, role = "NV_KD" });
        Assert.Equal("INVALID_ROLE_DEPARTMENT", await Code(wrongRole));

        var response = await admin.PostAsJsonAsync(path, new { reason = "Quay lại làm Kế toán", departmentId = accounting, role = "NV_KTOAN" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal("NV_KTOAN", body.GetProperty("roles")[0].GetString());
        Assert.Equal("KTOAN", body.GetProperty("department").GetString());
        using var staff = await SignIn("staff");

        var again = await admin.PostAsJsonAsync(path, new { reason = "Quay lại", departmentId = accounting, role = "NV_KTOAN" });
        Assert.Equal("NOT_SUSPENDED", await Code(again));

        var history = await admin.GetFromJsonAsync<JsonElement>($"/api/v1/users/{factory.StaffId}/status-history");
        Assert.Equal(["USER_REACTIVATED", "USER_SUSPENDED"], history.EnumerateArray().Select(x => x.GetProperty("action").GetString()).ToArray());
        Assert.Equal("Quay lại làm Kế toán", history[0].GetProperty("reason").GetString());
        Assert.Equal("Admin Test", history[0].GetProperty("actorName").GetString());

        var audit = await Db(db => db.AuditLogs.SingleAsync(x => x.EntityId == factory.StaffId && x.Action == "USER_REACTIVATED"));
        Assert.Contains("\"role\":\"NV_KD\"", audit.ValueBefore);
        Assert.Contains("\"role\":\"NV_KTOAN\"", audit.ValueAfter);
    }
}
