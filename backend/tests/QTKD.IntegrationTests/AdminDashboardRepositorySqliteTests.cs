using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QTKD.Domain.Entities;
using QTKD.Domain.Identity;
using QTKD.Infrastructure.Persistence;
using QTKD.Infrastructure.Repositories;
using Xunit;

namespace QTKD.IntegrationTests;

public sealed class AdminDashboardRepositorySqliteTests
{
    [Fact]
    public async Task Activity_returns_accounts_departments_and_rows_in_range()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        connection.Open();
        using var db = new QtkdDbContext(new DbContextOptionsBuilder<QtkdDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var user = new UserAccount { Username = "an", CompanyEmail = "an@example.invalid", FullName = "An" };
        db.Add(user);
        db.Add(new Department { DepartmentName = "Kinh doanh", Code = "KD" });
        foreach (var day in new[] { -1, 0, 2, 3 })
            db.Add(new AuditLog { LogId = Guid.NewGuid(), ActorId = user.UserId, Action = "LOGIN_SUCCESS", EntityType = "UserAccount", ActedAt = start.AddDays(day) });
        await db.SaveChangesAsync();

        var source = await new AdminDashboardRepository(db).ActivityAsync(start, start.AddDays(2), default);

        Assert.Equal(user.UserId, Assert.Single(source.Accounts).UserId);
        Assert.Contains(source.Departments, d => d.Name == "Kinh doanh");
        Assert.Equal(2, source.Logs.Count);
        Assert.Equal(start.AddDays(2), source.LastLogins[user.UserId]);
    }
}
