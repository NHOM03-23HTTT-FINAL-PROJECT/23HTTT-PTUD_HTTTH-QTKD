using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Features.Areas;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using Xunit;

namespace QTKD.IntegrationTests;

public class AreaCsrfApiTests
{
    [Fact]
    public async Task Area_writes_reject_missing_csrf_or_untrusted_origin_before_reaching_the_service()
    {
        using var factory = new ApiFactory();
        using var seedClient = await factory.Client();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            foreach (var permission in new[] { "areas.create", "areas.update", "areas.manage" })
            {
                if (!await db.Grants.AnyAsync(g => g.Role == UserRole.SalesStaff && g.PermissionCode == permission))
                    db.Grants.Add(new RolePermission { Role = UserRole.SalesStaff, PermissionCode = permission });
            }
            await db.SaveChangesAsync();
        }
        var login = await seedClient.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".staff", password = factory.Password });
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>();
        // A null repository: any request that got past CSRF would fail with 500 instead of 403.
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped(_ => new AreasService(null!, TimeProvider.System))));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost:7156") });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:7156");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());

        var endpoints = new[]
        {
            (HttpMethod.Post, "/api/v1/areas"),
            (HttpMethod.Put, "/api/v1/areas/KV-1"),
            (HttpMethod.Put, "/api/v1/areas/KV-1/parent"),
            (HttpMethod.Patch, "/api/v1/areas/KV-1/status"),
            (HttpMethod.Post, "/api/v1/areas/KV-1/assignments"),
            (HttpMethod.Post, "/api/v1/areas/KV-1/assignments/nv.kt/end"),
            (HttpMethod.Put, "/api/v1/areas/KV-1/services"),
        };
        foreach (var invalidOrigin in new[] { false, true })
        {
            client.DefaultRequestHeaders.Remove("X-QTKD-CSRF");
            if (invalidOrigin)
            {
                client.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
                client.DefaultRequestHeaders.Remove("Origin");
                client.DefaultRequestHeaders.Add("Origin", "https://untrusted.example.invalid");
            }
            foreach (var (method, path) in endpoints)
            {
                using var request = new HttpRequestMessage(method, path);
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                using var response = await client.SendAsync(request);
                Assert.True(403 == (int)response.StatusCode, $"{method} {path} → {(int)response.StatusCode}");
                Assert.Equal("CSRF_REJECTED", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
            }
        }
    }
}
