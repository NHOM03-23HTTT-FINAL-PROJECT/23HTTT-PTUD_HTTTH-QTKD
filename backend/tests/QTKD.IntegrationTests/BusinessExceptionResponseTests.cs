using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using QTKD.Domain.Contracts;
using Xunit;

namespace QTKD.IntegrationTests;

// Test-only controller exercises the application's real exception middleware without a database.
[ApiController]
[AllowAnonymous]
[Route("test/business-errors")]
public sealed class BusinessErrorProbeController : ControllerBase
{
    [HttpGet("{kind}")]
    public IActionResult Get(string kind) => throw kind switch
    {
        "duplicate" => new BusinessException("DUPLICATE_TAX_CODE", 409, new { existing = new { code = "KH-000123" } }),
        "conflict" => new BusinessException("CONFLICT", 409, new { latest = new { version = 4 } }),
        "source" => new BusinessException("REVIEW_INCOMPLETE", 503, new { sources = new[] { "operations_jobs" } }),
        // The shapes Npgsql's execution strategy throws when a query or a save loses its connection.
        "transient-read" => new InvalidOperationException("transient", new NpgsqlException("lost", new TimeoutException())),
        "transient-save" => new InvalidOperationException("transient", new DbUpdateException("save", new NpgsqlException("lost", new IOException()))),
        "transient-timeout" => new InvalidOperationException("transient", new TimeoutException()),
        "rule" => new InvalidOperationException("rule"),
        _ => new BusinessException("VALIDATION", 400),
    };
}

public sealed class BusinessExceptionResponseTests
{
    [Theory]
    [InlineData("duplicate", 409, "DUPLICATE_TAX_CODE", "existing")]
    [InlineData("conflict", 409, "CONFLICT", "latest")]
    [InlineData("source", 503, "REVIEW_INCOMPLETE", "sources")]
    [InlineData("validation", 400, "VALIDATION", null)]
    [InlineData("transient-read", 503, "DATABASE_UNAVAILABLE", "traceId")]
    [InlineData("transient-save", 503, "DATABASE_UNAVAILABLE", "traceId")]
    [InlineData("transient-timeout", 503, "DATABASE_UNAVAILABLE", "traceId")]
    [InlineData("rule", 400, "BUSINESS_RULE_VIOLATION", "message")]
    public async Task Shared_middleware_preserves_status_code_and_top_level_details(string kind, int status, string code, string? field)
    {
        using var factory = new ApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(BusinessErrorProbeController).Assembly)));
        using var client = app.CreateClient();
        using var response = await client.GetAsync("/test/business-errors/" + kind);
        Assert.Equal(status, (int)response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("detail", out _));
        if (field is not null) Assert.True(body.TryGetProperty(field, out _));
        if (kind == "duplicate") Assert.Equal("KH-000123", body.GetProperty("existing").GetProperty("code").GetString());
        if (kind == "conflict") Assert.Equal(4, body.GetProperty("latest").GetProperty("version").GetInt32());
        if (kind == "source") Assert.Equal("operations_jobs", body.GetProperty("sources")[0].GetString());
    }
}
