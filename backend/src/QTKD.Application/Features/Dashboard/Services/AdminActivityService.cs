using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Audit;
using QTKD.Domain.Contracts;
using QTKD.Domain.Identity;

namespace QTKD.Application.Features.Dashboard;

public sealed record ActivityTotals(int ActiveAccounts, int Accounts, int Logins, int PreviousLogins, int FailedLogins,
    int LockedAccounts, int Operations);
public sealed record DepartmentActivity(Guid DepartmentId, string DepartmentName, int Accounts, int ActiveAccounts, int Logins,
    int Operations, int FailedLogins);
public sealed record ActiveAccount(Guid UserId, string FullName, string Username, string DepartmentName, int Logins, int Operations,
    DateTime LastActedAt);
public sealed record ActivityAlert(string Type, Guid UserId, string FullName, string Username, int Count = 0, int? Days = null,
    double? Ratio = null, DateTime? LockedAt = null);

public sealed record AdminActivity(DateTime From, DateTime To, ActivityTotals Totals, IReadOnlyList<DepartmentActivity> Departments,
    IReadOnlyList<ActiveAccount> TopAccounts, IReadOnlyList<ActivityAlert> Alerts);

/// <summary>Account activity aggregated from the audit log, by each account's current department.</summary>
public sealed class AdminActivityService(IAdminDashboardRepository repository, IAuditLogRepository audit, TimeProvider clock)
{
    private const int TopCount = 5, FailedLoginThreshold = 5, HighVolumeFactor = 3, InactiveDays = 30;
    private const string Viewed = "DASHBOARD_VIEWED";
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7), DayStart = TimeSpan.FromHours(6), DayEnd = TimeSpan.FromHours(22);
    // Every other action changes data.
    private static readonly HashSet<string> NotOperations =
        ["LOGIN_SUCCESS", "LOGIN_FAILED", "LOGOUT", AuditActions.Search, AuditActions.View, AuditActions.MutationRejected, Viewed];

    public async Task<AdminActivity> Get(Actor actor, string? ip, string? from, string? to, Guid? departmentId, CancellationToken ct)
    {
        var query = AuditLogValidator.Query(new AuditLogListQuery { From = from, To = to }, clock.GetUtcNow().UtcDateTime);
        DateTime start = query.From!.Value, end = query.To!.Value;
        var source = await repository.ActivityAsync(start - (end - start), end, ct);

        var departments = source.Departments.Where(d => departmentId is null || d.DepartmentId == departmentId).ToList();
        var names = departments.ToDictionary(d => d.DepartmentId, d => d.Name);
        var accounts = source.Accounts.Where(a => names.ContainsKey(a.DepartmentId)).ToList();
        var inPeriod = source.Logs.Where(l => l.ActedAt >= start && l.ActorId is not null).ToLookup(l => l.ActorId!.Value);
        var usage = accounts.Select(a => Usage.Of(a, inPeriod[a.UserId].ToList())).ToList();
        var active = usage.Where(u => u.Logs.Count > 0)
            .OrderByDescending(u => u.Operations).ThenByDescending(u => u.Logins).ThenBy(u => u.Account.FullName)
            .ToList();

        var ids = accounts.Select(a => a.UserId).ToHashSet();
        var totals = new ActivityTotals(
            active.Count(u => u.Enabled), usage.Count(u => u.Enabled), usage.Sum(u => u.Logins),
            source.Logs.Count(l => l.ActedAt < start && l.Action == "LOGIN_SUCCESS" && l.ActorId is { } id && ids.Contains(id)),
            usage.Sum(u => u.FailedLogins), usage.Count(u => u.LockedAt is not null), usage.Sum(u => u.Operations));

        var rows = departments.Select(d =>
        {
            var own = usage.Where(u => u.Account.DepartmentId == d.DepartmentId).ToList();
            return new DepartmentActivity(d.DepartmentId, d.Name, own.Count(u => u.Enabled), own.Count(u => u.Enabled && u.Logs.Count > 0),
                own.Sum(u => u.Logins), own.Sum(u => u.Operations), own.Sum(u => u.FailedLogins));
        }).OrderByDescending(r => r.Operations).ThenBy(r => r.DepartmentName).ToList();

        var top = active.Take(TopCount).Select(u => new ActiveAccount(u.Account.UserId, u.Account.FullName, u.Account.Username,
            names[u.Account.DepartmentId], u.Logins, u.Operations, u.Logs.Max(l => l.ActedAt))).ToList();

        // The average covers the whole company, so filtering by department does not move the threshold.
        var perAccount = inPeriod.Select(g => g.Count(IsOperation)).Where(count => count > 0).ToList();
        var alerts = Alerts(source, usage, perAccount.Count == 0 ? 0 : perAccount.Average(), end);

        await audit.AppendAsync(new(actor.Id, Viewed, "Dashboard", null, new { From = start, To = end, DepartmentId = departmentId }, ip), ct);
        return new(start, end, totals, rows, top, alerts);
    }

    private static List<ActivityAlert> Alerts(ActivitySource source, List<Usage> usage, double average, DateTime end)
    {
        var alerts = new List<ActivityAlert>();
        foreach (var u in usage)
        {
            ActivityAlert Alert(string type) => new(type, u.Account.UserId, u.Account.FullName, u.Account.Username);

            if (u.FailedLogins >= FailedLoginThreshold)
                alerts.Add(Alert("FAILED_LOGINS") with { Count = u.FailedLogins, LockedAt = u.LockedAt });
            var offHours = u.Logs.Where(l => IsOperation(l) && IsOffHours(l)).ToList();
            if (offHours.Count > 0)
                alerts.Add(Alert("OFF_HOURS") with
                {
                    Count = offHours.Count, Days = offHours.Select(l => DateOnly.FromDateTime(l.ActedAt + Vietnam)).Distinct().Count(),
                });
            if (average > 0 && u.Operations >= HighVolumeFactor * average)
                alerts.Add(Alert("HIGH_VOLUME") with { Count = u.Operations, Ratio = Math.Round(u.Operations / average, 1) });
            if (u.Account.Status == UserStatus.Active && source.LastLogins.TryGetValue(u.Account.UserId, out var last)
                && end - last > TimeSpan.FromDays(InactiveDays))
                alerts.Add(Alert("INACTIVE") with { Days = (end - last).Days });
        }
        return alerts;
    }

    private static bool IsOperation(ActivityLog log) => !NotOperations.Contains(log.Action);

    private static bool IsOffHours(ActivityLog log)
    {
        var time = (log.ActedAt + Vietnam).TimeOfDay;
        return time < DayStart || time > DayEnd;
    }

    private static bool Locked(ActivityLog log)
    {
        if (log.Details is null) return false;
        using var json = JsonDocument.Parse(log.Details);
        return json.RootElement.TryGetProperty("locked", out var locked) && locked.ValueKind == JsonValueKind.True;
    }

    private sealed record Usage(ActivityAccount Account, List<ActivityLog> Logs, int Logins, int FailedLogins, int Operations,
        DateTime? LockedAt)
    {
        public bool Enabled => Account.Status != UserStatus.Disabled;

        public static Usage Of(ActivityAccount account, List<ActivityLog> logs)
        {
            var failed = logs.Where(l => l.Action == "LOGIN_FAILED").ToList();
            return new(account, logs, logs.Count(l => l.Action == "LOGIN_SUCCESS"), failed.Count, logs.Count(IsOperation),
                failed.Where(Locked).Max(l => (DateTime?)l.ActedAt));
        }
    }
}
