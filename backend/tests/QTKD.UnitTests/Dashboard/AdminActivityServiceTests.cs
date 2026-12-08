using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Application.Features.Dashboard;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;
using Xunit;

namespace QTKD.UnitTests.Dashboard;

public sealed class AdminActivityServiceTests
{
    private static readonly Guid Sales = Guid.NewGuid(), Legal = Guid.NewGuid();
    private static readonly DateTime From = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), To = From.AddDays(7);
    // 10:00 in Vietnam.
    private static readonly DateTime Noon = From.AddDays(1).AddHours(3);

    private readonly Actor admin = new(Guid.NewGuid(), "SystemAdmin", Guid.NewGuid(), "Admin");
    private readonly FakeRepository repository = new();

    private Guid Account(string name, Guid department, UserStatus status = UserStatus.Active)
    {
        var id = Guid.NewGuid();
        repository.Accounts.Add(new(id, name, name.ToLowerInvariant(), department, status));
        return id;
    }

    private void Log(Guid? actor, DateTime at, string action = "CONTRACT_SUBMITTED", int times = 1, string? details = null)
    {
        for (var i = 0; i < times; i++) repository.Logs.Add(new(actor, action, at, details));
    }

    private Task<AdminActivity> Get(Guid? department = null) =>
        new AdminActivityService(repository, repository, TimeProvider.System)
            .Get(admin, "127.0.0.1", From.ToString("O"), To.ToString("O"), department, default);

    [Fact]
    public async Task Totals_separate_logins_failures_and_data_changes()
    {
        var an = Account("An", Sales);
        Account("Binh", Legal);
        var chi = Account("Chi", Legal, UserStatus.Disabled);
        Log(an, Noon);
        Log(an, Noon, "LOGIN_SUCCESS", 2);
        Log(an, Noon, "LOGIN_FAILED", details: """{"locked": false}""");
        Log(an, Noon, "LOGIN_FAILED", details: """{"locked": true}""");
        foreach (var read in new[] { "LOGOUT", "AUDIT_SEARCHED", "AUDIT_VIEWED", "AUDIT_MUTATION_REJECTED", "DASHBOARD_VIEWED" })
            Log(an, Noon, read);
        Log(an, Noon.AddDays(-7), "LOGIN_SUCCESS");
        Log(chi, Noon);
        Log(null, Noon);

        var result = await Get();

        Assert.Equal(new ActivityTotals(1, 2, 2, 1, 2, 1, 2), result.Totals);
    }

    [Fact]
    public async Task Departments_and_top_accounts_are_aggregated()
    {
        var an = Account("An", Sales);
        var binh = Account("Binh", Legal);
        Account("Chi", Legal);
        Log(an, Noon, times: 3);
        Log(binh, Noon, "LOGIN_SUCCESS", 2);
        Log(binh, Noon, "LOGIN_FAILED");

        var result = await Get();

        Assert.Equal([new(Sales, "Kinh doanh", 1, 1, 0, 3, 0), new(Legal, "Pháp chế", 2, 1, 2, 0, 1)], result.Departments);
        Assert.Equal([new ActiveAccount(an, "An", "an", "Kinh doanh", 0, 3, Noon), new(binh, "Binh", "binh", "Pháp chế", 2, 0, Noon)],
            result.TopAccounts);
    }

    [Fact]
    public async Task Top_accounts_are_limited_to_five()
    {
        for (var i = 0; i < 7; i++) Log(Account($"U{i}", Sales), Noon);

        Assert.Equal(5, (await Get()).TopAccounts.Count);
    }

    [Fact]
    public async Task Department_filter_limits_every_block()
    {
        var an = Account("An", Sales);
        var binh = Account("Binh", Legal);
        Log(an, Noon, times: 2);
        Log(binh, Noon);

        var result = await Get(Legal);

        Assert.Equal(1, result.Totals.Operations);
        Assert.Equal(Legal, Assert.Single(result.Departments).DepartmentId);
        Assert.Equal(binh, Assert.Single(result.TopAccounts).UserId);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public async Task Failed_logins_alert_from_five(int times, bool alerted)
    {
        Log(Account("An", Sales), Noon, "LOGIN_FAILED", times);

        Assert.Equal(alerted, (await Get()).Alerts.Any(a => a.Type == "FAILED_LOGINS"));
    }

    [Fact]
    public async Task Failed_logins_alert_reports_when_the_account_was_locked()
    {
        var an = Account("An", Sales);
        Log(an, Noon, "LOGIN_FAILED", 4);
        Log(an, Noon.AddMinutes(1), "LOGIN_FAILED", details: """{"locked": true}""");

        Assert.Equal(Noon.AddMinutes(1), Assert.Single((await Get()).Alerts).LockedAt);
    }

    [Theory]
    [InlineData("22:59", true)]  // 05:59 in Vietnam
    [InlineData("23:00", false)] // 06:00
    [InlineData("15:00", false)] // 22:00
    [InlineData("15:01", true)]  // 22:01
    public async Task Off_hours_alert_uses_Vietnam_time(string utc, bool alerted)
    {
        Log(Account("An", Sales), From.AddDays(1).Add(TimeSpan.Parse(utc)));

        Assert.Equal(alerted, (await Get()).Alerts.Any(a => a.Type == "OFF_HOURS"));
    }

    [Fact]
    public async Task Off_hours_alert_counts_operations_and_days()
    {
        var an = Account("An", Sales);
        Log(an, From.AddDays(1).AddHours(16), times: 2);
        Log(an, From.AddDays(2).AddHours(16));

        var alert = Assert.Single((await Get()).Alerts);

        Assert.Equal((3, 2), (alert.Count, alert.Days));
    }

    [Theory]
    [InlineData(9, true)]  // average (9+1+1+1)/4 = 3
    [InlineData(8, false)]
    public async Task High_volume_alert_compares_with_the_average_account(int times, bool alerted)
    {
        Log(Account("An", Sales), Noon, times: times);
        foreach (var name in new[] { "Binh", "Chi", "Dung" }) Log(Account(name, Legal), Noon);

        Assert.Equal(alerted, (await Get()).Alerts.Any(a => a.Type == "HIGH_VOLUME"));
    }

    [Theory]
    [InlineData(31, UserStatus.Active, true)]
    [InlineData(30, UserStatus.Active, false)]
    [InlineData(31, UserStatus.Disabled, false)]
    public async Task Inactive_alert_needs_an_active_account_without_login_for_over_thirty_days(int days, UserStatus status, bool alerted)
    {
        repository.LastLogins[Account("An", Sales, status)] = To.AddDays(-days);

        Assert.Equal(alerted, (await Get()).Alerts.Any(a => a.Type == "INACTIVE" && a.Days == days));
    }

    [Fact]
    public async Task Viewing_is_recorded_with_the_filter()
    {
        await Get(Sales);

        var entry = Assert.Single(repository.Appended);
        Assert.Equal((admin.Id, "DASHBOARD_VIEWED", "Dashboard", "127.0.0.1"),
            (entry.ActorId, entry.Action, entry.EntityType, entry.IpAddress));
        Assert.Contains(Sales.ToString(), JsonSerializer.Serialize(entry.ValueAfter));
    }

    [Fact]
    public async Task Default_period_is_the_last_seven_days()
    {
        var result = await new AdminActivityService(repository, repository, TimeProvider.System)
            .Get(admin, null, null, null, null, default);

        Assert.Equal(TimeSpan.FromDays(7), result.To - result.From);
    }

    [Theory]
    [InlineData("2026-12-08", "2026-12-01")]
    [InlineData("2025-01-01", "2026-12-01")]
    public async Task Invalid_range_is_rejected_and_not_recorded(string from, string to)
    {
        var service = new AdminActivityService(repository, repository, TimeProvider.System);

        var error = await Assert.ThrowsAsync<BusinessException>(() => service.Get(admin, null, from, to, null, default));

        Assert.Equal(("VALIDATION", 400), (error.Code, error.Status));
        Assert.Empty(repository.Appended);
    }

    private sealed class FakeRepository : IAdminDashboardRepository, IAuditLogRepository
    {
        public List<ActivityAccount> Accounts { get; } = [];
        public List<ActivityLog> Logs { get; } = [];
        public Dictionary<Guid, DateTime> LastLogins { get; } = [];
        public List<AuditEntry> Appended { get; } = [];

        public Task<ActivitySource> ActivityAsync(DateTime from, DateTime to, CancellationToken ct) =>
            Task.FromResult(new ActivitySource([new(Sales, "Kinh doanh"), new(Legal, "Pháp chế")], Accounts,
                Logs.Where(l => l.ActedAt >= from && l.ActedAt <= to).ToList(), LastLogins));

        public Task AppendAsync(AuditEntry entry, CancellationToken ct)
        {
            Appended.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<FailedNotificationRow>> FailedNotificationsAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<(IReadOnlyList<AuditLogRecord> Items, int Total)> SearchAsync(AuditQuery query, CancellationToken ct) => throw new NotSupportedException();
        public Task<AuditLogRecord?> FindAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<AuditFilterOptions> OptionsAsync(CancellationToken ct) => throw new NotSupportedException();
    }
}
