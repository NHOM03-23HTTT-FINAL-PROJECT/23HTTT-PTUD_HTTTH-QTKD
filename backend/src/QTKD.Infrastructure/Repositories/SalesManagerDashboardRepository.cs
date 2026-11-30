using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc của Trưởng phòng Kinh doanh. Việc chờ tôi là bước được giao cho chính người dùng; phạm vi phòng theo phòng sở hữu hồ sơ.</summary>
public sealed class SalesManagerDashboardRepository(QtkdDbContext db) : ISalesManagerDashboardRepository
{
    public async Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid manager, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesTaskRow>($"""
            WITH mine AS (
              SELECT r.contract_id, r.price_list_id, CASE s.step_status::text WHEN 'NotStarted' THEN 'Pending' ELSE s.step_status::text END AS state,
                     coalesce(s.assigned_at, r.submitted_at) AS since
              FROM qtkd.approval_round r
              JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
              WHERE r.result = 'Running' AND s.step_order = 1 AND s.assignee_id = {manager}
                AND (s.step_status IN ('Pending', 'Reviewing') OR (s.step_status = 'NotStarted' AND r.contract_id IS NOT NULL))),
            withdrawal AS (
              SELECT contract_id, requested_at FROM qtkd.change_request WHERE request_type = 'Withdrawal' AND status = 'Pending')
            SELECT CASE c.document_type::text WHEN 'Appendix' THEN 'Appendix' ELSE 'Contract' END AS "RecordType", c.contract_code AS "Code", c.title AS "Title",
                   cu.customer_name AS "Customer", CASE m.state WHEN 'Pending' THEN 'Accept' ELSE 'Review' END AS "Kind", NULL::text AS "Reviewer",
                   m.since AS "Since", NULL::date AS "DueDate"
            FROM mine m JOIN qtkd.contract c ON c.contract_id = m.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE c.status IN ('Submitted', 'UnderReview') AND NOT EXISTS (SELECT 1 FROM withdrawal w WHERE w.contract_id = c.contract_id)
            UNION ALL
            SELECT 'PriceList', p.price_list_code, c.title, cu.customer_name, 'PriceReview', NULL, m.since, NULL
            FROM mine m JOIN qtkd.price_list p ON p.price_list_id = m.price_list_id
            JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            UNION ALL
            SELECT 'CancelRequest', c.contract_code, c.title, cu.customer_name,
                   CASE q.original_status::text WHEN 'Approved' THEN 'CancelApproved' ELSE 'Cancel' END, NULL, q.requested_at, NULL
            FROM qtkd.contract_cancellation_request q JOIN qtkd.contract c ON c.contract_id = q.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE q.status = 'pending-sales' AND q.sales_assignee_id = {manager}
            UNION ALL
            SELECT 'WithdrawalRequest', c.contract_code, c.title, cu.customer_name, 'Withdraw', NULL, w.requested_at, NULL
            FROM mine m JOIN withdrawal w ON w.contract_id = m.contract_id JOIN qtkd.contract c ON c.contract_id = m.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE c.status = 'Submitted' AND m.state = 'Pending'
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid department, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesWaitingRow>($"""
            WITH cur AS (
              SELECT r.contract_id, r.price_list_id, s.step_name, u.full_name, coalesce(s.assigned_at, r.submitted_at) AS since
              FROM qtkd.approval_round r
              JOIN LATERAL (SELECT x.* FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id
                            AND x.step_status NOT IN ('Completed', 'Skipped') ORDER BY x.step_order LIMIT 1) s ON true
              LEFT JOIN qtkd.user_account u ON u.user_account_id = s.assignee_id
              WHERE r.result = 'Running' AND s.step_order > 1)
            SELECT CASE c.document_type::text WHEN 'Appendix' THEN 'Appendix' ELSE 'Contract' END AS "RecordType", c.contract_code AS "Code", c.title AS "Title",
                   cu.customer_name AS "Customer", 'Review' AS "Kind", c.status::text AS "Status", cur.step_name AS "Step", cur.full_name AS "Person", cur.since AS "Since"
            FROM cur JOIN qtkd.contract c ON c.contract_id = cur.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE c.owning_department_id = {department} AND c.document_type IN ('Contract', 'Appendix') AND c.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'PriceList', p.price_list_code, c.title, cu.customer_name, 'Review', p.status::text, cur.step_name, cur.full_name, cur.since
            FROM cur JOIN qtkd.price_list p ON p.price_list_id = cur.price_list_id
            JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE c.owning_department_id = {department} AND p.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT CASE c.document_type::text WHEN 'Appendix' THEN 'Appendix' ELSE 'Contract' END, c.contract_code, c.title, cu.customer_name, 'Revision', c.status::text,
                   'Nhân viên Kinh doanh', o.full_name, c.updated_at
            FROM qtkd.contract c JOIN qtkd.customer cu ON cu.customer_id = c.customer_id JOIN qtkd.user_account o ON o.user_account_id = c.owner_id
            WHERE c.owning_department_id = {department} AND c.document_type IN ('Contract', 'Appendix') AND c.status = 'RevisionRequested'
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesStatusCountRow>> StatusCountsAsync(Guid department, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesStatusCountRow>($"""
            SELECT c.status::text AS "Status", count(*)::int AS "Count"
            FROM qtkd.contract c
            WHERE c.owning_department_id = {department} AND c.document_type IN ('Contract', 'Appendix')
            GROUP BY c.status
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesSuspendedRow>> SuspendedAsync(Guid department, int size, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesSuspendedRow>($"""
            SELECT cu.customer_code AS "Code", cu.customer_name AS "Name", cu.status_reason AS "Reason", cu.status_decided_at AS "At", (count(*) OVER ())::int AS "Total"
            FROM qtkd.customer cu JOIN qtkd.user_account a ON a.user_account_id = cu.account_manager_id
            WHERE a.department_id = {department} AND cu.status = 'Suspended'
            ORDER BY cu.status_decided_at DESC NULLS LAST, cu.customer_code
            LIMIT {size}
            """).ToListAsync(ct);
}
