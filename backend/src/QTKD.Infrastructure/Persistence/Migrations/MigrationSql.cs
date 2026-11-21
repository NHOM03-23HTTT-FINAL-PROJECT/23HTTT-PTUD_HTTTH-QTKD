using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QTKD.Infrastructure.Persistence.Migrations;

/// <summary>
/// Runs the hand-written SQL files in Migrations/Sql (embedded resources). Their own BEGIN;/COMMIT; lines are
/// dropped because EF Core wraps each migration in a transaction.
/// </summary>
public static partial class MigrationSql
{
    public static void Run(MigrationBuilder migrationBuilder, string name, bool suppressTransaction = false) =>
        migrationBuilder.Sql(Read(name), suppressTransaction);

    /// <summary>SQL of one file in Migrations/Sql without its BEGIN;/COMMIT; lines.</summary>
    public static string Read(string name)
    {
        var resource = $"QTKD.Migrations.{name}.sql";
        using var stream = typeof(MigrationSql).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded migration SQL {resource}.");
        using var reader = new StreamReader(stream);
        return TransactionLine().Replace(reader.ReadToEnd(), "");
    }

    /// <summary>Names of the embedded SQL files, sorted.</summary>
    public static IReadOnlyList<string> Names() => typeof(MigrationSql).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("QTKD.Migrations.", StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.Ordinal))
        .Select(n => n["QTKD.Migrations.".Length..^".sql".Length]).Order(StringComparer.Ordinal).ToList();

    [GeneratedRegex(@"(?m)^[ \t]*(BEGIN|COMMIT);[ \t]*\r?$\n?")]
    private static partial Regex TransactionLine();
}
