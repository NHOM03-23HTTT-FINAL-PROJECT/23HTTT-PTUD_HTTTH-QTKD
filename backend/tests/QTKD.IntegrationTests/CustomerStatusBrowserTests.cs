using System.Diagnostics;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class LocalCustomerBrowserFactAttribute : FactAttribute
{
    public LocalCustomerBrowserFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("QTKD_CUSTOMER_TEST_DISPOSABLE") != "true"
            || Environment.GetEnvironmentVariable("QTKD_CUSTOMER_UI_ENABLED") != "true")
            Skip = "Requires explicitly disposable PostgreSQL and the local customer UI browser harness.";
    }
}

public sealed partial class CustomerReactivationPostgresTests
{
    [LocalCustomerBrowserFact]
    public async Task Status_browser_flow_commits_both_directions_with_shared_notifications_and_role_permissions()
    {
        await using var f = await Fixture.Create(browser: true);
        f.Source.Complete = f.Source.Allowed = f.Source.SuspensionComplete = true;
        f.Source.Notifications = ["Kinh doanh", "Kế toán"];
        var code = await f.Customer(suspended: false);
        // Program captures allowed origins during bootstrap, before factory config callbacks.
        var oldOrigin = Environment.GetEnvironmentVariable("Cors__Origins__2");
        try
        {
            Environment.SetEnvironmentVariable("Cors__Origins__2", "http://localhost:5175");
            f.StartBrowserServer();
        }
        finally { Environment.SetEnvironmentVariable("Cors__Origins__2", oldOrigin); }
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (repo is not null && !File.Exists(Path.Combine(repo.FullName, "frontend", "package.json"))) repo = repo.Parent;
        Assert.NotNull(repo);
        var artifacts = Environment.GetEnvironmentVariable("QTKD_UI_ARTIFACTS")
            ?? throw new InvalidOperationException("Explicit UI artifacts directory required.");
        Directory.CreateDirectory(artifacts);
        var viteInfo = new ProcessStartInfo("node") { WorkingDirectory = Path.Combine(repo.FullName, "frontend"),
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "node_modules/vite/bin/vite.js", "--host", "localhost", "--port", "5175", "--strictPort" }) viteInfo.ArgumentList.Add(argument);
        viteInfo.Environment["VITE_AUTH_MODE"] = "api";
        viteInfo.Environment["VITE_CONTRACTS_USE_BACKEND"] = "true";
        viteInfo.Environment["QTKD_API_PROXY"] = "http://127.0.0.1:7158";
        using var vite = Process.Start(viteInfo) ?? throw new InvalidOperationException("Cannot start test UI.");
        var viteOutput = vite.StandardOutput.ReadToEndAsync(); var viteError = vite.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient(); var ready = false;
            for (var i = 0; i < 60 && !vite.HasExited; i++)
            {
                try { ready = (await client.GetAsync("http://localhost:5175/")).IsSuccessStatusCode; }
                catch (HttpRequestException) { }
                if (ready) break;
                await Task.Delay(250);
            }
            Assert.True(ready, "Test Vite server must be ready.");
            var browserInfo = new ProcessStartInfo("node") { WorkingDirectory = repo.FullName,
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            browserInfo.ArgumentList.Add("backend/tests/customer-status-success-ui.mjs");
            browserInfo.Environment["QTKD_UI_BASE"] = "http://localhost:5175";
            browserInfo.Environment["QTKD_UI_MANAGER"] = f.Names["manager"];
            browserInfo.Environment["QTKD_UI_STAFF"] = f.Names["staff"];
            browserInfo.Environment["QTKD_UI_CUSTOMER"] = code;
            using var browser = Process.Start(browserInfo) ?? throw new InvalidOperationException("Cannot start UI test.");
            var output = browser.StandardOutput.ReadToEndAsync(); var error = browser.StandardError.ReadToEndAsync();
            try { await browser.WaitForExitAsync().WaitAsync(TimeSpan.FromMinutes(2)); }
            finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
            var details = await output + await error;
            await File.WriteAllTextAsync(Path.Combine(artifacts, "controlled-ui.log"), details);
            Assert.True(browser.ExitCode == 0, details);
        }
        finally
        {
            if (!vite.HasExited) vite.Kill(entireProcessTree: true);
            await vite.WaitForExitAsync();
            await File.WriteAllTextAsync(Path.Combine(artifacts, "controlled-vite.log"), await viteOutput + await viteError);
        }
    }
}
