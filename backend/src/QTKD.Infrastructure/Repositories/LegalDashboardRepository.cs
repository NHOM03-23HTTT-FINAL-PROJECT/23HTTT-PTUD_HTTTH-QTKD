using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc của Phòng Pháp chế.</summary>
public sealed class LegalDashboardRepository(QtkdDbContext db) : ILegalDashboardRepository
{
    public async Task<IReadOnlyList<LegalTaskRow>> AssignedAsync(Guid reviewer, CancellationToken ct) =>
        await db.Database.SqlQuery<LegalTaskRow>($"""
            SELECT c.contract_id AS "ContractId", c.contract_code AS "Code", cu.customer_name AS "Customer", c.document_type::text AS "DocumentType",
                   c.contract_value AS "Value", CASE s.step_status::text WHEN 'NotStarted' THEN 'Pending' ELSE s.step_status::text END AS "State",
                   coalesce(s.assigned_at, r.submitted_at) AS "Since"
            FROM qtkd.approval_round r
            JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
            JOIN qtkd.contract c ON c.contract_id = r.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE r.result = 'Running' AND c.status IN ('Submitted', 'UnderReview')
              AND s.step_name = 'Rà soát pháp lý' AND s.assignee_id = {reviewer}
              AND (s.step_status IN ('Pending', 'Reviewing')
                OR (s.step_status = 'NotStarted' AND NOT EXISTS (
                      SELECT 1 FROM qtkd.approval_step p WHERE p.approval_round_id = s.approval_round_id AND p.step_order < s.step_order
                        AND (p.step_status <> 'Completed' OR p.decision IS DISTINCT FROM 'Approve'))))
            UNION ALL
            SELECT pl.price_list_id, pl.price_list_code, cu.customer_name, 'PriceList', 0::numeric,
                   CASE s.step_status::text WHEN 'NotStarted' THEN 'Pending' ELSE s.step_status::text END,
                   coalesce(s.assigned_at, r.submitted_at)
            FROM qtkd.approval_round r
            JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
            JOIN qtkd.price_list pl ON pl.price_list_id = r.price_list_id
            JOIN qtkd.contract c ON c.contract_id = pl.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE r.result = 'Running' AND pl.status IN ('Submitted', 'UnderReview')
              AND s.step_name = 'Rà soát pháp lý' AND s.assignee_id = {reviewer}
              AND (s.step_status IN ('Pending', 'Reviewing')
                OR (s.step_status = 'NotStarted' AND NOT EXISTS (
                      SELECT 1 FROM qtkd.approval_step p WHERE p.approval_round_id = s.approval_round_id AND p.step_order < s.step_order
                        AND (p.step_status <> 'Completed' OR p.decision IS DISTINCT FROM 'Approve'))))
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<LegalWaitingRow>> WaitingAsync(Guid reviewer, bool manager, CancellationToken ct) =>
        await db.Database.SqlQuery<LegalWaitingRow>($"""
            WITH cur AS (
              SELECT r.contract_id, r.price_list_id, r.approval_round_id, s.step_name, s.step_status::text AS state, s.assignee_id, coalesce(s.assigned_at, prev.decided_at, r.submitted_at) AS since
              FROM qtkd.approval_round r
              JOIN LATERAL (SELECT x.* FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id
                            AND x.step_status NOT IN ('Completed', 'Skipped') ORDER BY x.step_order LIMIT 1) s ON true
              LEFT JOIN LATERAL (SELECT max(p.decided_at) AS decided_at FROM qtkd.approval_step p WHERE p.approval_round_id = r.approval_round_id) prev ON true
              WHERE r.result = 'Running')
            SELECT c.contract_id AS "ContractId", c.contract_code AS "Code", cu.customer_name AS "Customer", c.document_type::text AS "DocumentType",
                   cur.step_name AS "Step", cur.state AS "State", u.full_name AS "Person", cur.since AS "Since"
            FROM cur
            JOIN qtkd.contract c ON c.contract_id = cur.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN qtkd.user_account u ON u.user_account_id = cur.assignee_id
            WHERE c.status IN ('Submitted', 'UnderReview')
              AND ((cur.step_name = 'Rà soát pháp lý' AND (cur.assignee_id IS NULL OR ({manager} AND cur.assignee_id <> {reviewer})))
                OR (cur.step_name = 'Phê duyệt' AND ({manager} OR EXISTS (
                      SELECT 1 FROM qtkd.approval_step m WHERE m.approval_round_id = cur.approval_round_id
                        AND m.step_name = 'Rà soát pháp lý' AND m.assignee_id = {reviewer} AND m.decision = 'Approve'))))
            UNION ALL
            SELECT pl.price_list_id, pl.price_list_code, cu.customer_name, 'PriceList',
                   cur.step_name, cur.state, u.full_name, cur.since
            FROM cur
            JOIN qtkd.price_list pl ON pl.price_list_id = cur.price_list_id
            JOIN qtkd.contract c ON c.contract_id = pl.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN qtkd.user_account u ON u.user_account_id = cur.assignee_id
            WHERE pl.status IN ('Submitted', 'UnderReview')
              AND EXISTS (SELECT 1 FROM qtkd.approval_step g WHERE g.approval_round_id = cur.approval_round_id AND g.step_name = 'Rà soát pháp lý')
              AND ((cur.step_name = 'Rà soát pháp lý' AND (cur.assignee_id IS NULL OR ({manager} AND cur.assignee_id <> {reviewer})))
                OR (cur.step_name = 'Phê duyệt' AND ({manager} OR EXISTS (
                      SELECT 1 FROM qtkd.approval_step m WHERE m.approval_round_id = cur.approval_round_id
                        AND m.step_name = 'Rà soát pháp lý' AND m.assignee_id = {reviewer} AND m.decision = 'Approve'))))
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<LegalConclusionRow>> ConclusionsAsync(Guid reviewer, CancellationToken ct) =>
        await db.Database.SqlQuery<LegalConclusionRow>($"""
            SELECT c.contract_code AS "Code", s.decision::text AS "Decision", s.comment AS "Comment", s.decided_at AS "At",
                   c.document_type::text AS "DocumentType", c.title AS "Title", cu.customer_name AS "Customer", c.contract_value AS "Value",
                   c.status::text AS "Status", r.round_no::int AS "RoundNo", s.step_order::int AS "StepOrder",
                   (SELECT count(*) FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id)::int AS "StepCount",
                   r.submitted_at AS "SubmittedAt", u.full_name AS "SubmittedByName", c.start_date AS "StartDate", c.end_date AS "EndDate",
                   (SELECT string_agg(DISTINCT i.area_name_snapshot, '|') FROM qtkd.contract_item i WHERE i.contract_id = c.contract_id) AS "Areas",
                   (SELECT max(l.round_no) FROM qtkd.approval_round l WHERE l.contract_id = c.contract_id)::int AS "LatestRoundNo"
            FROM qtkd.approval_step s
            JOIN qtkd.approval_round r ON r.approval_round_id = s.approval_round_id
            JOIN qtkd.contract c ON c.contract_id = r.contract_id
            JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN qtkd.user_account u ON u.user_account_id = r.submitted_by
            WHERE s.step_name = 'Rà soát pháp lý' AND s.assignee_id = {reviewer} AND s.decision IS NOT NULL AND s.decided_at IS NOT NULL
            ORDER BY s.decided_at DESC
            """).ToListAsync(ct);
}
