using Microsoft.Data.Sqlite;
using Npgsql;
using QTKD.Infrastructure.Persistence;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class RowLockInterceptorTests
{
    [Theory]
    [InlineData("-- qtkd:lock FOR UPDATE\r\n\r\nSELECT c.contract_id\r\nFROM qtkd.contract AS c\r\nLIMIT @p", "\nFOR UPDATE")]
    [InlineData("-- qtkd:lock FOR SHARE\nSELECT 1", "\nFOR SHARE")]
    public void Tagged_postgresql_queries_get_their_locking_clause(string sql, string suffix)
    {
        using var command = new NpgsqlCommand(sql);
        RowLockInterceptor.Instance.ReaderExecuting(command, null!, default);
        Assert.EndsWith(suffix, command.CommandText);
    }

    [Fact]
    public void Untagged_and_non_postgresql_queries_are_unchanged()
    {
        using var plain = new NpgsqlCommand("SELECT 1");
        RowLockInterceptor.Instance.ReaderExecuting(plain, null!, default);
        Assert.Equal("SELECT 1", plain.CommandText);
        using var sqlite = new SqliteCommand("-- qtkd:lock FOR UPDATE\nSELECT 1");
        RowLockInterceptor.Instance.ReaderExecuting(sqlite, null!, default);
        Assert.Equal("-- qtkd:lock FOR UPDATE\nSELECT 1", sqlite.CommandText);
    }
}
