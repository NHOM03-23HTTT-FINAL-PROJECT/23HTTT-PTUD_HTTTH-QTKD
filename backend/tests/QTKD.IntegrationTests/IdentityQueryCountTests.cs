using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Identity;
using QTKD.Infrastructure.Persistence;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class IdentityQueryCountTests : IDisposable
{
    private readonly ApiFactory factory = new();
    public void Dispose() => factory.Dispose();

    [Fact]
    public async Task Authenticating_and_authorizing_a_request_reads_the_database_once()
    {
        using var client = await factory.Client();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".admin", password = factory.Password });
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        var session = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(c => c.Type == "sid").Value);

        var queries = await CountQueries(async identity =>
        {
            var view = await identity.Session(factory.AdminId, session, false, default);
            Assert.Contains("users.manage", view.User.Permissions);
            Assert.True(await identity.HasPermission(factory.AdminId, "users.manage", default));
            Assert.False(await identity.HasPermission(factory.AdminId, "contracts.create", default));
            await identity.Session(factory.AdminId, session, false, default);
        });

        Assert.Equal(1, queries);
    }

    [Fact]
    public async Task The_current_actor_reuses_what_authentication_loaded()
    {
        using var client = await factory.Client();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".staff", password = factory.Password });
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        var session = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(c => c.Type == "sid").Value);

        var queries = await CountQueries(async (identity, services) =>
        {
            services.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
            { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", factory.StaffId.ToString())], "test")) };
            await identity.Session(factory.StaffId, session, false, default);
            var actor = await services.GetRequiredService<ICurrentActor>().Get(default);
            Assert.Equal((factory.StaffId, "SalesStaff", factory.SalesDepartment, "Staff Test"),
                (actor.Id, actor.Role, actor.DepartmentId, actor.Name));
        });

        Assert.Equal(1, queries);
    }

    [Fact]
    public async Task Reporting_activity_does_not_reload_what_authentication_loaded()
    {
        using var client = await factory.Client();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".admin", password = factory.Password });
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        var session = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(c => c.Type == "sid").Value);

        var queries = await CountQueries(async identity =>
        {
            await identity.Session(factory.AdminId, session, false, default);
            var view = await identity.Session(factory.AdminId, session, true, default);
            Assert.Contains("users.manage", view.User.Permissions);
        });

        // Authentication, user lock, session, user, update.
        Assert.Equal(5, queries);
    }

    [Fact]
    public async Task Looking_up_the_signed_in_user_does_not_query_again()
    {
        using var client = await factory.Client();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".admin", password = factory.Password });
        var token = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
        var session = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.Single(c => c.Type == "sid").Value);

        var queries = await CountQueries(async identity =>
        {
            await identity.Session(factory.AdminId, session, false, default);
            var user = await identity.User(factory.AdminId, default);
            Assert.Contains("users.manage", user.Permissions);
        });

        Assert.Equal(1, queries);
    }

    [Fact]
    public async Task Listing_users_does_not_query_once_per_user()
    {
        using var client = await factory.Client();

        var queries = await CountQueries(async identity => Assert.True((await identity.Users(default)).Count >= 4));

        Assert.Equal(4, queries);
    }

    private Task<int> CountQueries(Func<IIdentityService, Task> action) => CountQueries((identity, _) => action(identity));

    private async Task<int> CountQueries(Func<IIdentityService, IServiceProvider, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var counter = new CommandCounter(db);
        using var subscription = DiagnosticListener.AllListeners.Subscribe(counter);
        await action(identity, scope.ServiceProvider);
        return counter.Count;
    }

    // Counts only the commands of one context, so parallel tests do not interfere.
    private sealed class CommandCounter(DbContext context) : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
    {
        private readonly List<IDisposable> listeners = [];
        public int Count;
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == DbLoggerCategory.Name) listeners.Add(listener.Subscribe(this));
        }
        public void OnNext(KeyValuePair<string, object?> entry)
        {
            if (entry.Key == RelationalEventId.CommandExecuted.Name && entry.Value is CommandExecutedEventData data && data.Context == context) Count++;
        }
        public void OnCompleted() => listeners.ForEach(x => x.Dispose());
        public void OnError(Exception error) { }
    }
}
