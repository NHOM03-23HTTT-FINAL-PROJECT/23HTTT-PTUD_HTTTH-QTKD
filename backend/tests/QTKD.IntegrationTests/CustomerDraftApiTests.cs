using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Customers;
using QTKD.Application.Features.Drafts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using Xunit;

namespace QTKD.IntegrationTests;

/// <summary>Customer edit drafts go through the real route, where an encoded "/" would never reach the key parser.</summary>
public class CustomerDraftApiTests
{
    [Theory]
    [InlineData("edit")]
    [InlineData("tax")]
    [InlineData("add-person")]
    [InlineData("edit-person:0f8fad5b-d9cb-469f-a165-70867728950e")]
    public async Task Customer_edit_drafts_are_saved_and_read_back_through_the_api(string form)
    {
        using var factory = new ApiFactory();
        using var seedClient = await factory.Client();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QtkdDbContext>();
            if (!await db.Grants.AnyAsync(g => g.Role == UserRole.SalesStaff && g.PermissionCode == "customers.update"))
                db.Grants.Add(new RolePermission { Role = UserRole.SalesStaff, PermissionCode = "customers.update" });
            await db.SaveChangesAsync();
        }
        var login = await seedClient.PostAsJsonAsync("/api/v1/auth/login", new { identifier = factory.Prefix + ".staff", password = factory.Password });
        login.EnsureSuccessStatusCode();
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>();
        // Storage and the customer lookup are not under test: the draft table uses PostgreSQL-only SQL.
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var real = services.Single(d => d.ServiceType == typeof(IDraftScope) && d.ImplementationType == typeof(CustomerDraftScope));
            services.Remove(real);
            services.AddScoped<IDraftScope, FixedCustomerScope>();
            services.AddSingleton<IDocumentDraftRepository, MemoryDrafts>();
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost:7156") });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:7156");
        client.DefaultRequestHeaders.Add("X-QTKD-CSRF", "1");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        var path = "/api/v1/drafts/" + Uri.EscapeDataString(DraftKeys.EditCustomer("KH-000001", form));

        var saved = await client.PutAsJsonAsync(path, new { version = (int?)null, force = false, baseVersion = 3, values = new { name = "Bản nháp" } });
        var read = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var draft = (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("draft");
        Assert.Equal("Bản nháp", draft.GetProperty("values").GetProperty("name").GetString());
    }

    private sealed class MemoryDrafts : IDocumentDraftRepository
    {
        private readonly Dictionary<(Guid, string), StoredDocumentDraft> rows = [];
        public Task<StoredDocumentDraft?> GetAsync(Guid userId, string formKey, CancellationToken ct) =>
            Task.FromResult(rows.GetValueOrDefault((userId, formKey)));
        public Task<bool> SaveAsync(Guid userId, StoredDocumentDraft draft, int? expectedVersion, CancellationToken ct)
        {
            rows[(userId, draft.FormKey)] = draft;
            return Task.FromResult(true);
        }
        public Task DeleteAsync(Guid userId, string formKey, CancellationToken ct) => Task.FromResult(rows.Remove((userId, formKey)));
    }

    private sealed class FixedCustomerScope : IDraftScope
    {
        public IReadOnlyCollection<string> Kinds { get; } = [DraftKeys.CustomerNew, DraftKeys.CustomerEdit];
        public string Policy(string kind) => kind == DraftKeys.CustomerNew ? "customers.create" : "customers.update";
        public Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct) => Task.FromResult<int?>(3);
    }
}
