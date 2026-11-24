using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc của Nhân viên Khai thác. Phạm vi là khu vực đang được phân công cho chính người dùng; kỳ sản lượng được suy ra từ các dòng sản lượng của khu vực đó.</summary>
public sealed class OperationsDashboardRepository(QtkdDbContext db) : IOperationsDashboardRepository
{
    // {0} người dùng, {1} thời điểm hiện tại, {2} phòng ban. mine: khu vực đang phân công; pl: kỳ sản lượng có dòng thuộc khu vực đó.
    private const string MyAreas = """
        WITH mine AS (
          SELECT aa.area_id, aa.from_date FROM qtkd.area_assignment aa
          WHERE aa.user_account_id = {0} AND aa.from_date <= {1} AND (aa.to_date IS NULL OR aa.to_date > {1})),
        """;

    private const string DepartmentAreas = """
        WITH mine AS (
          SELECT aa.area_id, aa.from_date FROM qtkd.area_assignment aa
          JOIN qtkd.user_account u ON u.user_account_id = aa.user_account_id AND u.department_id = {2} AND u.status = 'Active'
          WHERE aa.from_date <= {1} AND (aa.to_date IS NULL OR aa.to_date > {1})),
        """;

    private const string Periods = """
        pl AS (
          SELECT vp.volume_period_id, vp.billing_period, vp.status::text AS status, vp.return_reason, vp.submitted_at, vp.submitted_by, c.contract_code, c.title,
                 'T' || right(vp.billing_period, 2) || '/' || left(vp.billing_period, 4) AS label,
                 string_agg(DISTINCT a.area_code, ', ' ORDER BY a.area_code) AS areas,
                 coalesce(bool_or(vl.confirmation_status = 'Exception'), false) AS has_exception,
                 max(vl.recorded_at) AS last_at
          FROM qtkd.volume_period vp
          JOIN qtkd.contract c ON c.contract_id = vp.contract_id
          JOIN qtkd.volume_line vl ON vl.volume_period_id = vp.volume_period_id
          JOIN qtkd.area a ON a.area_id = vl.area_id
          WHERE vl.area_id IN (SELECT area_id FROM mine)
          GROUP BY vp.volume_period_id, c.contract_id)
        """;

    private IQueryable<T> Query<T>(string areas, string select, Guid user, DateTime now, params object[] more) =>
        db.Database.SqlQueryRaw<T>(areas + Periods + select, [user, now, .. more]);

    public async Task<IReadOnlyList<OperationsTaskRow>> TasksAsync(Guid user, DateTime now, string currentPeriod, CancellationToken ct) =>
        await Query<OperationsTaskRow>(MyAreas, """
            SELECT 'Area' AS "RecordType", a.area_code AS "Code", a.area_name AS "Title", a.area_name AS "Subject", 'AreaIncomplete' AS "Kind",
                   a.area_code AS "Ref", mine.from_date AS "Since", NULL::text AS "Person", NULL::date AS "DueDate"
            FROM mine JOIN qtkd.area a ON a.area_id = mine.area_id
            WHERE a.area_m2 <= 0 OR a.capacity <= 0
            UNION ALL
            SELECT 'Area', a.area_code, a.area_name, a.area_name, 'AreaSuspended', a.area_code, max(c.updated_at), NULL, NULL
            FROM mine JOIN qtkd.area a ON a.area_id = mine.area_id
            JOIN qtkd.contract_item i ON i.area_id = a.area_id JOIN qtkd.contract c ON c.contract_id = i.contract_id
            WHERE a.status = 'Suspended' AND c.status = 'Active'
            GROUP BY a.area_id
            UNION ALL
            SELECT 'VolumePeriod', pl.label || ' · ' || pl.contract_code, pl.title, 'Khu vực ' || pl.areas,
                   CASE WHEN pl.return_reason IS NOT NULL THEN 'VolumeReturned' WHEN pl.has_exception THEN 'VolumeException' ELSE 'VolumeSummarize' END,
                   pl.volume_period_id::text, coalesce(pl.last_at, {1}), NULL, NULL
            FROM pl
            WHERE pl.status = 'Draft' AND (pl.return_reason IS NOT NULL OR pl.has_exception OR pl.billing_period < {2})
            """, user, now, currentPeriod).ToListAsync(ct);

    public async Task<IReadOnlyList<OperationsWaitingRow>> WaitingAsync(Guid user, Guid department, DateTime now, CancellationToken ct) =>
        await Query<OperationsWaitingRow>(MyAreas, """
            SELECT pl.label || ' · ' || pl.contract_code AS "Code", pl.title AS "Title", 'Khu vực ' || pl.areas AS "Subject", pl.volume_period_id::text AS "Ref",
                   coalesce(pl.submitted_at, pl.last_at, {1}) AS "Since", m.full_name AS "Person"
            FROM pl
            LEFT JOIN qtkd.department d ON d.department_id = {2}
            LEFT JOIN qtkd.user_account m ON m.user_account_id = d.manager_id
            WHERE pl.status = 'Confirmed'
            """, user, now, department).ToListAsync(ct);

    public async Task<OperationsCountsRow> CountsAsync(Guid user, DateTime now, CancellationToken ct) =>
        await Query<OperationsCountsRow>(MyAreas, """
            SELECT (SELECT count(*) FROM mine)::int AS "Areas",
                   (SELECT count(*) FROM mine JOIN qtkd.area a ON a.area_id = mine.area_id WHERE a.status = 'Active')::int AS "ActiveAreas",
                   (SELECT count(*) FROM pl WHERE pl.status = 'Draft')::int AS "OpenPeriods"
            """, user, now).SingleAsync(ct);

    public async Task<IReadOnlyList<OperationsOutputRow>> OutputsAsync(Guid user, DateTime now, int size, CancellationToken ct) =>
        await Query<OperationsOutputRow>(MyAreas, """
            SELECT a.area_code AS "AreaCode", a.area_name AS "AreaName", vp.billing_period AS "BillingPeriod", vp.status::text AS "Status",
                   sum(vl.quantity) AS "Quantity", coalesce(vl.unit, '') AS "Unit"
            FROM qtkd.volume_line vl
            JOIN qtkd.volume_period vp ON vp.volume_period_id = vl.volume_period_id
            JOIN mine ON mine.area_id = vl.area_id
            JOIN qtkd.area a ON a.area_id = vl.area_id
            GROUP BY a.area_code, a.area_name, vp.billing_period, vp.status, vl.unit
            ORDER BY vp.billing_period DESC, a.area_code
            LIMIT {2}
            """, user, now, size).ToListAsync(ct);

    public async Task<IReadOnlyList<OperationsTaskRow>> DepartmentTasksAsync(Guid department, DateTime now, CancellationToken ct) =>
        await Query<OperationsTaskRow>(DepartmentAreas, """
            SELECT 'Area' AS "RecordType", a.area_code AS "Code", a.area_name AS "Title", a.area_name AS "Subject", 'AreaUnassigned' AS "Kind", a.area_code AS "Ref",
                   coalesce((SELECT max(aa.to_date) FROM qtkd.area_assignment aa WHERE aa.area_id = a.area_id), {1}) AS "Since",
                   NULL::text AS "Person", NULL::date AS "DueDate"
            FROM qtkd.area a
            WHERE a.status = 'Active' AND NOT EXISTS (SELECT 1 FROM mine WHERE mine.area_id = a.area_id)
            UNION ALL
            SELECT 'Area', a.area_code, a.area_name, a.area_name, 'AreaAssignmentExpiring', a.area_code, aa.from_date, u.full_name, aa.to_date::date
            FROM qtkd.area_assignment aa
            JOIN qtkd.area a ON a.area_id = aa.area_id
            JOIN qtkd.user_account u ON u.user_account_id = aa.user_account_id AND u.department_id = {2} AND u.status = 'Active'
            WHERE a.status = 'Active' AND aa.from_date <= {1} AND aa.to_date > {1} AND aa.to_date <= {1} + interval '30 days'
            UNION ALL
            SELECT 'VolumePeriod', pl.label || ' · ' || pl.contract_code, pl.title, 'Khu vực ' || pl.areas, 'VolumeLock', pl.volume_period_id::text,
                   coalesce(pl.submitted_at, pl.last_at, {1}), s.full_name, NULL
            FROM pl LEFT JOIN qtkd.user_account s ON s.user_account_id = pl.submitted_by
            WHERE pl.status = 'Confirmed'
            UNION ALL
            SELECT 'Area', a.area_code, a.area_name, a.area_name,
                   CASE WHEN EXISTS (SELECT 1 FROM qtkd.area c WHERE c.parent_area_id = a.area_id AND c.status = 'Active') THEN 'AreaSuspendedWithChildren' ELSE 'AreaSuspended' END,
                   a.area_code, {1}, NULL, NULL
            FROM qtkd.area a WHERE a.status = 'Suspended'
            """, Guid.Empty, now, department).ToListAsync(ct);

    public async Task<IReadOnlyList<OperationsWaitingRow>> ReturnedPeriodsAsync(Guid department, DateTime now, CancellationToken ct) =>
        await Query<OperationsWaitingRow>(DepartmentAreas, """
            SELECT pl.label || ' · ' || pl.contract_code AS "Code", pl.title AS "Title", 'Khu vực ' || pl.areas AS "Subject", pl.volume_period_id::text AS "Ref",
                   coalesce(pl.last_at, {1}) AS "Since", s.full_name AS "Person"
            FROM pl LEFT JOIN qtkd.user_account s ON s.user_account_id = pl.submitted_by
            WHERE pl.status = 'Draft' AND pl.return_reason IS NOT NULL
            """, Guid.Empty, now, department).ToListAsync(ct);

    public async Task<IReadOnlyList<OperationsWorkloadRow>> WorkloadAsync(Guid department, DateTime now, CancellationToken ct) =>
        await db.Database.SqlQueryRaw<OperationsWorkloadRow>("""
            SELECT u.full_name AS "Name",
                   (SELECT count(*) FROM qtkd.area_assignment aa WHERE aa.user_account_id = u.user_account_id
                      AND aa.from_date <= {0} AND (aa.to_date IS NULL OR aa.to_date > {0}))::int AS "Areas",
                   (SELECT count(DISTINCT vl.volume_period_id) FROM qtkd.volume_line vl
                    JOIN qtkd.volume_period vp ON vp.volume_period_id = vl.volume_period_id AND vp.status = 'Draft'
                    JOIN qtkd.area_assignment aa ON aa.area_id = vl.area_id AND aa.user_account_id = u.user_account_id
                      AND aa.from_date <= {0} AND (aa.to_date IS NULL OR aa.to_date > {0}))::int AS "OpenPeriods"
            FROM qtkd.user_account u
            WHERE u.department_id = {1} AND u.role::text = 'OperationsStaff' AND u.status = 'Active'
            ORDER BY u.full_name
            """, now, department).ToListAsync(ct);
}
