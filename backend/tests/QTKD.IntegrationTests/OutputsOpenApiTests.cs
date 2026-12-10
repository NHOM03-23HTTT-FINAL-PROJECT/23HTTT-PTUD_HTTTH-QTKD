using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class OutputsOpenApiTests
{
    [Fact]
    public async Task Publishes_outputs_contract_separately_from_authentication()
    {
        using var factory = new ApiFactory { EnvironmentName = "Development" };
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost:7156") });
        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/outputs.json");
        var paths = document.GetProperty("paths");
        var prefix = "/api/v1/outputs";
        var submit = paths.GetProperty(prefix + "/periods/{id}/unlock-requests").GetProperty("post");
        Assert.True(submit.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.Contains(submit.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "X-QTKD-CSRF");
        var schema = submit.GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        Assert.Equal("payload", schema.GetProperty("required")[0].GetString());
        Assert.True(schema.GetProperty("properties").TryGetProperty("file-0", out _));
        var decision = paths.GetProperty(prefix + "/unlock-requests/{id}/decision").GetProperty("post");
        Assert.Contains("OUTPUT_UNLOCK_ALREADY_DECIDED", decision.GetProperty("responses").GetProperty("409").GetProperty("description").GetString());
        Assert.True(paths.TryGetProperty(prefix + "/unlock-requests/{id}/relock", out _));
        Assert.True(paths.TryGetProperty(prefix + "/periods/{id}/history/{version}/payments/{statement}", out _));
        var auth = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.False(auth.GetProperty("paths").TryGetProperty(prefix + "/unlock-requests", out _));
    }
}
