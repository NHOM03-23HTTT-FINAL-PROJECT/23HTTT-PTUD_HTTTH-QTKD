using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Contracts;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class ContractExitCodeTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=False");
    private readonly QtkdDbContext db;
    private readonly ContractExitRepository repository;

    public ContractExitCodeTests()
    {
        connection.Open();
        db = new(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        repository = new(db, new AppendixEffectivity(db, TimeProvider.System), TimeProvider.System);
    }

    private void Add(string code, string kind) =>
        db.Add(new ContractExitCase { Id = Guid.NewGuid(), Code = code, ContractId = Guid.NewGuid(), OwnerId = Guid.NewGuid(), Kind = kind });

    [Fact]
    public async Task Codes_are_numbered_per_kind_and_year_and_ignore_legacy_codes()
    {
        Assert.Equal("HN-2026-000001", await repository.NextCode("HN-2026-", default));
        Add("HN-2026-000001", "cancellation");
        Add("HN-2026-000009", "cancellation");
        Add("CD-2026-000004", "termination");
        Add("HN-2025-000050", "cancellation");
        Add($"HS-{Guid.NewGuid():N}", "cancellation");
        await db.SaveChangesAsync();

        Assert.Equal("HN-2026-000010", await repository.NextCode("HN-2026-", default));
        Assert.Equal("CD-2026-000005", await repository.NextCode("CD-2026-", default));
        Assert.Equal("CD-2027-000001", await repository.NextCode("CD-2027-", default));
    }

    public void Dispose() { db.Dispose(); connection.Dispose(); }
}
