using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc của Ban Giám đốc.</summary>
public sealed class BoardDashboardRepository(QtkdDbContext db) : IBoardDashboardRepository
{
    public async Task<IReadOnlyList<BoardTaskRow>> AssignedAsync(Guid member, CancellationToken ct) =>
        await db.Database.SqlQuery<BoardTaskRow>($"""
            WITH mine AS (
              SELECT r.approval_round_id, r.contract_id, r.price_list_id, r.payment_statement_id, s.step_name, s.step_order,
                     CASE s.step_status::text WHEN 'NotStarted' THEN 'Pending' ELSE s.step_status::text END AS state,
                     coalesce(s.assigned_at, r.submitted_at) AS since
              FROM qtkd.approval_round r JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
              WHERE r.result = 'Running' AND s.assignee_id = {member}
                AND (s.step_status IN ('Pending', 'Reviewing')
                  OR (s.step_status = 'NotStarted' AND r.contract_id IS NOT NULL AND NOT EXISTS (
                        SELECT 1 FROM qtkd.approval_step p WHERE p.approval_round_id = s.approval_round_id AND p.step_order < s.step_order
                          AND (p.step_status <> 'Completed' OR p.decision IS DISTINCT FROM 'Approve')))))
            SELECT 'Approval' AS "Kind", c.document_type::text AS "RecordType", c.contract_id AS "Id", c.contract_code AS "Code", NULL::text AS "BillingPeriod",
                   cu.customer_name AS "Customer", c.contract_value AS "Value", m.state AS "State", m.since AS "Since",
                   legal.decision AS "LegalDecision", legal.note AS "LegalNote", NULL::text AS "PaymentCode"
            FROM mine m JOIN qtkd.contract c ON c.contract_id = m.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN LATERAL (
              SELECT x.decision::text AS decision, coalesce(x.legal_conclusion, x.comment) AS note FROM qtkd.approval_step x
              WHERE x.approval_round_id = m.approval_round_id AND x.step_name = 'Rà soát pháp lý' LIMIT 1) legal ON true
            WHERE m.step_name = 'Phê duyệt' AND c.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'Approval', 'PriceList', p.price_list_id, p.price_list_code, NULL, cu.customer_name, 0, m.state, m.since, NULL, NULL, NULL
            FROM mine m JOIN qtkd.price_list p ON p.price_list_id = m.price_list_id
            JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE m.step_order = (SELECT max(x.step_order) FROM qtkd.approval_step x WHERE x.approval_round_id = m.approval_round_id) AND p.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'Approval', 'PaymentStatement', t.payment_statement_id, c.contract_code, t.billing_period, t.customer_name_snapshot, t.total_amount,
                   m.state, m.since, NULL, NULL, t.payment_statement_code
            FROM mine m JOIN qtkd.payment_statement t ON t.payment_statement_id = m.payment_statement_id
            JOIN qtkd.contract c ON c.contract_id = t.contract_id
            WHERE m.step_name = 'Phê duyệt' AND t.status = 'Submitted'
            UNION ALL
            SELECT 'Signing', CASE WHEN g.payment_statement_id IS NULL THEN c.document_type::text ELSE 'PaymentStatement' END,
                   coalesce(g.payment_statement_id, c.contract_id), c.contract_code, t.billing_period, cu.customer_name,
                   coalesce(t.total_amount, c.contract_value), 'Signing', coalesce(g.customer_signed_at, g.sent_at), NULL, NULL, t.payment_statement_code
            FROM qtkd.signing_session g
            LEFT JOIN qtkd.payment_statement t ON t.payment_statement_id = g.payment_statement_id
            JOIN qtkd.contract c ON c.contract_id = coalesce(g.contract_id, t.contract_id)
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            -- Hợp đồng, phụ lục: khách hàng ký trước, đại diện công ty ký sau.
            WHERE g.company_signer_id = {member} AND g.status = 'Signing' AND g.company_signed_at IS NULL
              AND (g.payment_statement_id IS NOT NULL OR g.customer_signed_at IS NOT NULL)
            UNION ALL
            SELECT 'Cancel', 'CancelRequest', q.contract_id, c.contract_code, NULL, cu.customer_name, c.contract_value, 'Pending',
                   coalesce(q.sales_decided_at, q.requested_at), NULL, NULL, NULL
            FROM qtkd.contract_cancellation_request q JOIN qtkd.contract c ON c.contract_id = q.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE q.status = 'pending-board' AND q.board_assignee_id = {member}
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<BoardWaitingRow>> WaitingAsync(Guid member, bool chair, CancellationToken ct) =>
        await db.Database.SqlQuery<BoardWaitingRow>($"""
            WITH cur AS (
              SELECT r.approval_round_id, r.contract_id, r.price_list_id, s.step_name, s.step_order, s.step_status::text AS state, u.full_name AS person,
                     coalesce(s.assigned_at, prev.decided_at, r.submitted_at) AS since
              FROM qtkd.approval_round r
              JOIN LATERAL (SELECT x.* FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id
                            AND x.step_status NOT IN ('Completed', 'Skipped') ORDER BY x.step_order LIMIT 1) s ON true
              LEFT JOIN LATERAL (SELECT max(p.decided_at) AS decided_at FROM qtkd.approval_step p WHERE p.approval_round_id = r.approval_round_id) prev ON true
              LEFT JOIN qtkd.user_account u ON u.user_account_id = s.assignee_id
              WHERE r.result = 'Running' AND (s.assignee_id IS NULL OR ({chair} AND s.assignee_id <> {member})))
            SELECT 'Step' AS "Kind", c.document_type::text AS "RecordType", c.contract_id AS "Id", c.contract_code AS "Code",
                   cu.customer_name AS "Customer", c.contract_value AS "Value", cur.state AS "State", cur.person AS "Person", cur.since AS "Since"
            FROM cur JOIN qtkd.contract c ON c.contract_id = cur.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE cur.step_name = 'Phê duyệt' AND c.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'Step', 'PriceList', p.price_list_id, p.price_list_code, cu.customer_name, 0, cur.state, cur.person, cur.since
            FROM cur JOIN qtkd.price_list p ON p.price_list_id = cur.price_list_id
            JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE cur.step_order = (SELECT max(x.step_order) FROM qtkd.approval_step x WHERE x.approval_round_id = cur.approval_round_id)
              AND p.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'Signing', c.document_type::text, c.contract_id, c.contract_code, cu.customer_name, c.contract_value, 'Completed', o.full_name, approved.at
            FROM qtkd.contract c JOIN qtkd.customer cu ON cu.customer_id = c.customer_id JOIN qtkd.user_account o ON o.user_account_id = c.owner_id
            JOIN LATERAL (
              SELECT max(s.decided_at) AS at FROM qtkd.approval_round r JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
              WHERE r.contract_id = c.contract_id AND s.step_name = 'Phê duyệt' AND s.assignee_id = {member} AND s.decision = 'Approve') approved
              ON approved.at IS NOT NULL
            WHERE c.status IN ('Approved', 'Signing')
              AND NOT EXISTS (SELECT 1 FROM qtkd.signing_session g WHERE g.contract_id = c.contract_id AND g.status = 'Signing'
                              AND g.company_signer_id = {member} AND g.company_signed_at IS NULL AND g.customer_signed_at IS NOT NULL)
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<BoardOverviewRow>> OverviewAsync(CancellationToken ct) =>
        await db.Database.SqlQuery<BoardOverviewRow>($"""
            SELECT 'Contract' AS "Group", c.status::text AS "Key", count(*)::int AS "Count"
            FROM qtkd.contract c WHERE c.document_type = 'Contract' GROUP BY c.status
            UNION ALL
            SELECT 'PriceList', s.step_order::text, count(*)::int
            FROM qtkd.price_list p
            JOIN qtkd.approval_round r ON r.price_list_id = p.price_list_id AND r.result = 'Running'
            JOIN LATERAL (SELECT x.step_order FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id
                          AND x.step_status NOT IN ('Completed', 'Skipped') ORDER BY x.step_order LIMIT 1) s ON true
            WHERE p.status IN ('Submitted', 'UnderReview') GROUP BY s.step_order
            UNION ALL
            SELECT 'Payment', t.status::text, count(*)::int
            FROM qtkd.payment_statement t WHERE t.status IN ('Submitted', 'Signing') GROUP BY t.status
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<BoardResultRow>> ResultsAsync(Guid member, CancellationToken ct) =>
        await db.Database.SqlQuery<BoardResultRow>($"""
            SELECT CASE WHEN r.price_list_id IS NOT NULL THEN 'PriceList' WHEN r.payment_statement_id IS NOT NULL THEN 'PaymentStatement'
                        ELSE c.document_type::text END AS "RecordType",
                   coalesce(p.price_list_code, c.contract_code) AS "Code", t.billing_period AS "BillingPeriod", cu.customer_name AS "Customer",
                   s.decision::text AS "Decision", s.comment AS "Comment", s.decided_at AS "At", c.title AS "Title",
                   coalesce(p.status::text, t.status::text, c.status::text) AS "Status", r.round_no::int AS "RoundNo",
                   (SELECT max(l.round_no) FROM qtkd.approval_round l
                    WHERE l.contract_id IS NOT DISTINCT FROM r.contract_id AND l.price_list_id IS NOT DISTINCT FROM r.price_list_id
                      AND l.payment_statement_id IS NOT DISTINCT FROM r.payment_statement_id)::int AS "LatestRoundNo"
            FROM qtkd.approval_step s JOIN qtkd.approval_round r ON r.approval_round_id = s.approval_round_id
            LEFT JOIN qtkd.price_list p ON p.price_list_id = r.price_list_id
            LEFT JOIN qtkd.payment_statement t ON t.payment_statement_id = r.payment_statement_id
            JOIN qtkd.contract c ON c.contract_id = coalesce(r.contract_id, p.contract_id, t.contract_id)
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE s.assignee_id = {member} AND s.decision IS NOT NULL AND s.decided_at IS NOT NULL
              AND (s.step_name = 'Phê duyệt' OR (r.price_list_id IS NOT NULL AND s.step_order = (SELECT max(x.step_order) FROM qtkd.approval_step x WHERE x.approval_round_id = s.approval_round_id)))
            ORDER BY s.decided_at DESC
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid contractId, CancellationToken ct) =>
        await db.Database.SqlQuery<AccountingStepRow>($"""
            SELECT x.step_name AS "Step", x.step_status::text AS "State", u.full_name AS "Person", x.decided_at AS "At"
            FROM qtkd.approval_step x LEFT JOIN qtkd.user_account u ON u.user_account_id = x.assignee_id
            WHERE x.approval_round_id = (SELECT a.approval_round_id FROM qtkd.approval_round a
                                         WHERE a.contract_id = {contractId} ORDER BY a.round_no DESC LIMIT 1)
            ORDER BY x.step_order
            """).ToListAsync(ct);
}
