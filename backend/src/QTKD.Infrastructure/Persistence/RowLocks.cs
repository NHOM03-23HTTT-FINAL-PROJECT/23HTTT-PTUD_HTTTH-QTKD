using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace QTKD.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL row locks for LINQ queries. EF Core has no FOR UPDATE/FOR SHARE operator, so the query is tagged and
/// <see cref="RowLockInterceptor"/> appends the locking clause to the generated SELECT. Locks cover only the tables in
/// the outer FROM; put filter-only tables in Any()/EXISTS so they are not locked. Other providers (SQLite tests) run
/// the query without a lock.
/// </summary>
public static class RowLocks
{
    internal const string UpdateTag = "qtkd:lock FOR UPDATE";
    internal const string ShareTag = "qtkd:lock FOR SHARE";

    /// <summary>Advisory lock key shared by Identity administration, logout and business writes that check grants.</summary>
    public const long AdministrationKey = 22023;

    public static IQueryable<T> ForUpdate<T>(this IQueryable<T> query) => query.TagWith(UpdateTag);
    public static IQueryable<T> ForShare<T>(this IQueryable<T> query) => query.TagWith(ShareTag);

    /// <summary>Transaction-scoped advisory lock (pg_advisory_xact_lock / _shared). No-op outside PostgreSQL.</summary>
    public static Task AdvisoryLockAsync(this DatabaseFacade database, long key, bool shared, CancellationToken ct) =>
        !database.IsNpgsql() ? Task.CompletedTask
        : shared ? database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock_shared({key})", ct)
        : database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({key})", ct);

    /// <summary>Transaction-scoped advisory lock keyed by text (hashtextextended). No-op outside PostgreSQL.</summary>
    public static Task AdvisoryLockAsync(this DatabaseFacade database, string key, CancellationToken ct) =>
        !database.IsNpgsql() ? Task.CompletedTask
        : database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
}

/// <summary>Appends FOR UPDATE / FOR SHARE to queries tagged by <see cref="RowLocks"/>.</summary>
public sealed class RowLockInterceptor : DbCommandInterceptor
{
    public static RowLockInterceptor Instance { get; } = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Apply(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Apply(command);
        return ValueTask.FromResult(result);
    }

    private static void Apply(DbCommand command)
    {
        if (command is not NpgsqlCommand) return;
        var text = command.CommandText;
        if (text.StartsWith("-- " + RowLocks.UpdateTag, StringComparison.Ordinal))
            command.CommandText = text.TrimEnd().TrimEnd(';') + "\nFOR UPDATE";
        else if (text.StartsWith("-- " + RowLocks.ShareTag, StringComparison.Ordinal))
            command.CommandText = text.TrimEnd().TrimEnd(';') + "\nFOR SHARE";
    }
}
