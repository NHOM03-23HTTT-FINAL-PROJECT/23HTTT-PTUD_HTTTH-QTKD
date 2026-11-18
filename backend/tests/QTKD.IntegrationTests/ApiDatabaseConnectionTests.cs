using Npgsql;
using QTKD.Infrastructure.Persistence.Tooling;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ApiDatabaseConnectionTests
{
    private const string Connection = "Host=aws-0-ap-southeast-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.test;Password=synthetic-test-only;Search Path=qtkd;SSL Mode=VerifyFull;Root Certificate=test-ca.crt;Maximum Pool Size=3";

    [Fact]
    public void Api_schema_check_uses_the_same_target_credentials_and_tls_without_retaining_pool_sessions()
    {
        var actual = DatabaseUrl.RequireApiConnection(Connection);
        var expected = new NpgsqlConnectionStringBuilder(Connection);
        Assert.Equal(expected.Host, actual.Host);
        Assert.Equal(expected.Database, actual.Database);
        Assert.Equal(expected.Username, actual.Username);
        Assert.Equal(expected.Password, actual.Password);
        Assert.Equal(expected.RootCertificate, actual.RootCertificate);
        Assert.Equal(SslMode.VerifyFull, actual.SslMode);
        Assert.False(actual.Pooling);
    }

    [Theory]
    [InlineData("Port=5432", "Port=6543")]
    [InlineData("SSL Mode=VerifyFull", "SSL Mode=Disable")]
    [InlineData("Search Path=qtkd", "Search Path=public")]
    [InlineData("aws-0-ap-southeast-1.pooler.supabase.com", "localhost")]
    [InlineData("Password=synthetic-test-only", "Password=")]
    public void Api_schema_tool_refuses_unsafe_targets_and_never_prints_connection_credentials(string from, string to)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseUrl.RequireApiConnection(Connection.Replace(from, to)));
        Assert.DoesNotContain("synthetic-test-only", error.Message);
        Assert.DoesNotContain("Host=", error.Message);
    }

    [Fact]
    public void Malformed_connection_is_reported_without_the_raw_input()
    {
        var error = Assert.Throws<InvalidOperationException>(() => DatabaseUrl.RequireApiConnection("secret-invalid-input"));
        Assert.DoesNotContain("secret-invalid-input", error.Message);
    }
}
