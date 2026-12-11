using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class PaymentsOpenApiTests
{
    [Fact]
    public async Task Publishes_payments_approval_and_issue_contract_separately_from_authentication()
    {
        using var factory = new ApiFactory { EnvironmentName = "Development" };
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost:7156") });
        var response = await client.GetAsync("/openapi/payments.json");
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Status {(int)response.StatusCode}: {raw}");
        var document = JsonDocument.Parse(raw).RootElement;
        var paths = document.GetProperty("paths");
        var prefix = "/api/v1/payments";

        // SYS-PAY-04 endpoints
        Assert.True(paths.TryGetProperty(prefix + "/{code}/submit-preview", out _));
        var submit = paths.GetProperty(prefix + "/{code}/submit").GetProperty("post");
        Assert.True(submit.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Contains(submit.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "X-QTKD-CSRF");
        Assert.Contains("PAYMENT_REJECTED_FINAL", submit.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());

        // SYS-PAY-05 endpoints
        Assert.True(paths.TryGetProperty(prefix + "/approvals/inbox", out _));
        var decide = paths.GetProperty(prefix + "/{code}/decisions").GetProperty("post");
        Assert.Contains(decide.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "X-QTKD-CSRF");
        Assert.Contains("STEP_OUT_OF_ORDER", decide.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
        Assert.Contains("COMMENT_REQUIRED", decide.GetProperty("responses").GetProperty("422").GetProperty("description").GetString());

        // SYS-PAY-09 endpoints
        Assert.True(paths.TryGetProperty(prefix + "/{code}/issue-preview", out _));
        var issue = paths.GetProperty(prefix + "/{code}/issue").GetProperty("post");
        Assert.Contains(issue.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "X-QTKD-CSRF");
        Assert.Contains("SIGNATURE_INVALID", issue.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
        Assert.Contains("SIGNING_EVIDENCE_MISSING", issue.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
        Assert.Contains("SIGNED_FILE_CHANGED", issue.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
        Assert.True(paths.TryGetProperty(prefix + "/{code}/issue-delivery/retry", out _));
        Assert.True(paths.TryGetProperty(prefix + "/{code}/signed-file", out _));

        // Ensure payments endpoints are isolated from v1 auth contract
        var auth = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.False(auth.GetProperty("paths").TryGetProperty(prefix + "/{code}/submit", out _));
    }
}
