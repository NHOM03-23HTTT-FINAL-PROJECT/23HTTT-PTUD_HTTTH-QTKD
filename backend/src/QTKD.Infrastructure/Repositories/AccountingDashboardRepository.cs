using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc Phòng Kế toán.</summary>
public sealed class AccountingDashboardRepository(QtkdDbContext db) : IAccountingDashboardRepository
{
    public async Task<IReadOnlyList<AccountingPeriodRow>> UnbilledPeriodsAsync(CancellationToken ct) =>
        await db.Database.SqlQuery<AccountingPeriodRow>($"""
            SELECT v.volume_period_id AS "PeriodId", c.contract_code AS "ContractCode", cu.customer_name AS "Customer", v.billing_period AS "BillingPeriod",
                   EXISTS (SELECT 1 FROM qtkd.price_list p WHERE p.contract_id = c.contract_id AND p.status IN ('Effective', 'Superseded', 'Expired')
                           AND p.effective_from < to_date(v.billing_period, 'YYYY-MM') + interval '1 month'
                           AND p.effective_to >= to_date(v.billing_period, 'YYYY-MM')) AS "HasPrice",
                   v.locked_at AS "Since", c.contract_id AS "ContractId"
            FROM qtkd.volume_period v JOIN qtkd.contract c ON c.contract_id = v.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE v.status = 'Locked' AND v.active_unlock_id IS NULL AND c.status = 'Active'
              AND NOT EXISTS (SELECT 1 FROM qtkd.payment_statement s WHERE s.volume_period_id = v.volume_period_id AND s.status <> 'Cancelled')
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<AccountingStatementRow>> StatementsAsync(CancellationToken ct) =>
        await db.Database.SqlQuery<AccountingStatementRow>($"""
            SELECT s.payment_statement_id AS "Id", c.contract_code AS "ContractCode", s.customer_name_snapshot AS "Customer", s.billing_period AS "BillingPeriod",
                   s.total_amount AS "Total", s.status::text AS "Status", s.created_at AS "CreatedAt",
                   r.volume_confirmed_at AS "VolumeConfirmedAt", r.sent_to_customer_at AS "SentToCustomerAt", r.customer_result::text AS "CustomerResult",
                   r.completed_at AS "ReconciledAt",
                   step.step_name AS "StepName", step.assignee_id AS "StepAssigneeId", step.full_name AS "StepPerson", step.since AS "StepSince",
                   ended.ended_at AS "RoundEndedAt",
                   sign.status AS "SigningStatus", sign.sent_at AS "SigningSentAt", sign.result_at AS "SigningResultAt", s.created_by AS "CreatedBy", s.payment_statement_code AS "PaymentCode"
            FROM qtkd.payment_statement s
            JOIN qtkd.contract c ON c.contract_id = s.contract_id
            LEFT JOIN qtkd.reconciliation r ON r.payment_statement_id = s.payment_statement_id
            LEFT JOIN LATERAL (
              SELECT x.step_name, x.assignee_id, u.full_name, coalesce(x.assigned_at, a.submitted_at) AS since
              FROM qtkd.approval_round a JOIN qtkd.approval_step x ON x.approval_round_id = a.approval_round_id
              LEFT JOIN qtkd.user_account u ON u.user_account_id = x.assignee_id
              WHERE a.payment_statement_id = s.payment_statement_id AND a.result = 'Running' AND x.step_status NOT IN ('Completed', 'Skipped')
              ORDER BY x.step_order LIMIT 1) step ON true
            LEFT JOIN LATERAL (
              SELECT max(a.ended_at) AS ended_at FROM qtkd.approval_round a WHERE a.payment_statement_id = s.payment_statement_id) ended ON true
            LEFT JOIN LATERAL (
              SELECT g.status::text AS status, g.sent_at, g.result_at FROM qtkd.signing_session g
              WHERE g.payment_statement_id = s.payment_statement_id ORDER BY g.sent_at DESC LIMIT 1) sign ON true
            WHERE s.status <> 'Cancelled'
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<AccountingChangeRow>> ChangeRequestsAsync(CancellationToken ct) =>
        await db.Database.SqlQuery<AccountingChangeRow>($"""
            SELECT q.change_request_id AS "Id", c.contract_code AS "ContractCode", s.customer_name_snapshot AS "Customer", s.billing_period AS "BillingPeriod",
                   q.status::text AS "Status", coalesce(q.decided_at, q.requested_at) AS "Since", s.created_by AS "CreatedBy", s.payment_statement_code AS "PaymentCode"
            FROM qtkd.change_request q
            JOIN qtkd.payment_statement s ON s.payment_statement_id = q.payment_statement_id
            JOIN qtkd.contract c ON c.contract_id = s.contract_id
            WHERE q.status = 'Pending'
               OR (q.status = 'Approved' AND q.request_type = 'Revision'
                   AND NOT EXISTS (SELECT 1 FROM qtkd.payment_statement n WHERE n.original_statement_id = s.payment_statement_id AND n.status <> 'Cancelled'))
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<AccountingStepRow>> ApprovalStepsAsync(Guid statementId, CancellationToken ct) =>
        await db.Database.SqlQuery<AccountingStepRow>($"""
            SELECT x.step_name AS "Step", x.step_status::text AS "State", u.full_name AS "Person", x.decided_at AS "At"
            FROM qtkd.approval_step x LEFT JOIN qtkd.user_account u ON u.user_account_id = x.assignee_id
            WHERE x.approval_round_id = (SELECT a.approval_round_id FROM qtkd.approval_round a
                                         WHERE a.payment_statement_id = {statementId} ORDER BY a.round_no DESC LIMIT 1)
            ORDER BY x.step_order
            """).ToListAsync(ct);
}
