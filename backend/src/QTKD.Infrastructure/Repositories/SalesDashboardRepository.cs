using Microsoft.EntityFrameworkCore;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Infrastructure.Persistence;

namespace QTKD.Infrastructure.Repositories;

/// <summary>Số liệu trang làm việc của nhân viên kinh doanh. Mọi truy vấn lọc theo chủ hồ sơ; trạng thái được suy ra từ dữ liệu, không có bảng việc riêng.</summary>
public sealed class SalesDashboardRepository(QtkdDbContext db) : ISalesDashboardRepository
{
    public async Task<IReadOnlyList<SalesTaskRow>> TasksAsync(Guid owner, DateOnly today, DateOnly horizon, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesTaskRow>($"""
            WITH k AS (
              SELECT c.contract_id, c.contract_code, c.document_type::text AS dt, c.title, cu.customer_name, c.status::text AS status, c.updated_at,
                     GREATEST(c.end_date, coalesce((SELECT max(d.new_contract_end_date) FROM qtkd.contract_appendix_detail d
                       JOIN qtkd.contract a ON a.contract_id = d.contract_id
                       WHERE a.parent_contract_id = c.contract_id AND a.status IN ('Signed', 'Active') AND a.start_date <= {today}), c.end_date)) AS end_date
              FROM qtkd.contract c JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
              WHERE c.owner_id = {owner} AND c.document_type IN ('Contract', 'Appendix')),
            rv AS (
              SELECT DISTINCT ON (r.contract_id) r.contract_id, s.step_name
              FROM qtkd.approval_round r
              JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id AND s.decision IN ('RequestRevision', 'Reject')
              WHERE r.contract_id IN (SELECT contract_id FROM k)
              ORDER BY r.contract_id, r.round_no DESC, s.step_order DESC),
            pl AS (
              SELECT p.price_list_id, p.price_list_code, p.status::text AS status, p.version, p.effective_from, p.effective_to, p.updated_at,
                     c.title, c.status::text AS contract_status, cu.customer_name,
                     (SELECT max(q.effective_to) FROM qtkd.price_list q WHERE q.contract_id = p.contract_id AND q.status NOT IN ('Cancelled', 'Rejected')) AS last_to,
                     qtkd.price_customer_agreed(p.price_list_id) AS agreed,
                     EXISTS (SELECT 1 FROM qtkd.mail_outbox m WHERE m.price_list_id = p.price_list_id AND m.content_version = p.version
                             AND m.purpose = 'PriceListDraft' AND m.state = 'Sent') AS sent,
                     EXISTS (SELECT 1 FROM qtkd.price_list_customer_response r WHERE r.price_list_id = p.price_list_id AND r.version = p.version) AS responded,
                     (SELECT count(DISTINCT x.party) FROM qtkd.price_delivery_receipt x WHERE x.price_list_id = p.price_list_id) AS parties
              FROM qtkd.price_list p JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
              WHERE p.owner_id = {owner}),
            t AS (
              SELECT CASE k.dt WHEN 'Appendix' THEN 'Appendix' ELSE 'Contract' END AS rt, k.contract_code AS code, k.title, k.customer_name AS customer,
                     CASE k.status WHEN 'Draft' THEN 'Draft' WHEN 'RevisionRequested' THEN 'Revision' WHEN 'Rejected' THEN 'Rejected' ELSE 'Sign' END AS kind,
                     rv.step_name AS reviewer, k.updated_at AS since, NULL::date AS due
              FROM k LEFT JOIN rv ON rv.contract_id = k.contract_id
              WHERE k.status IN ('Draft', 'RevisionRequested', 'Rejected', 'Approved')
              UNION ALL
              SELECT 'Contract', k.contract_code, k.title, k.customer_name, 'Expiring', NULL, k.updated_at, k.end_date
              FROM k WHERE k.dt = 'Contract' AND k.status = 'Active' AND k.end_date BETWEEN {today} AND {horizon}
              UNION ALL
              SELECT 'PriceList', pl.price_list_code, pl.title, pl.customer_name,
                     CASE WHEN pl.agreed THEN 'PriceReady' ELSE 'PriceSend' END, NULL, pl.updated_at, NULL
              FROM pl WHERE pl.status = 'Draft' AND (pl.agreed OR NOT (pl.sent AND NOT pl.responded))
              UNION ALL
              SELECT 'PriceList', pl.price_list_code, pl.title, pl.customer_name,
                     CASE pl.status WHEN 'RevisionRequested' THEN 'Revision' ELSE 'Rejected' END, NULL, pl.updated_at, NULL
              FROM pl WHERE pl.status IN ('RevisionRequested', 'Rejected')
              UNION ALL
              SELECT 'PriceList', pl.price_list_code, pl.title, pl.customer_name, 'PriceOfficial', NULL, pl.updated_at, pl.effective_from
              FROM pl WHERE pl.status = 'Approved' AND pl.parties < 2
              UNION ALL
              SELECT 'PriceList', pl.price_list_code, pl.title, pl.customer_name, 'PriceExpiring', NULL, pl.updated_at, pl.effective_to
              FROM pl WHERE pl.status = 'Effective' AND pl.effective_to = pl.last_to AND pl.effective_to BETWEEN {today} AND {horizon}
              UNION ALL
              SELECT 'PriceList', pl.price_list_code, pl.title, pl.customer_name, 'PriceMissing', NULL, pl.updated_at, NULL
              FROM pl WHERE pl.status = 'Expired' AND pl.effective_to = pl.last_to AND pl.contract_status = 'Active')
            SELECT rt AS "RecordType", code AS "Code", title AS "Title", customer AS "Customer", kind AS "Kind", reviewer AS "Reviewer",
                   since AS "Since", due AS "DueDate"
            FROM t
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesWaitingRow>> WaitingAsync(Guid owner, CancellationToken ct) =>
        await db.Database.SqlQuery<SalesWaitingRow>($"""
            WITH cur AS (
              SELECT r.contract_id, r.price_list_id, s.step_name, u.full_name, coalesce(s.assigned_at, r.submitted_at) AS since
              FROM qtkd.approval_round r
              JOIN LATERAL (SELECT x.* FROM qtkd.approval_step x WHERE x.approval_round_id = r.approval_round_id
                            AND x.step_status NOT IN ('Completed', 'Skipped') ORDER BY x.step_order LIMIT 1) s ON true
              LEFT JOIN qtkd.user_account u ON u.user_account_id = s.assignee_id
              WHERE r.result = 'Running')
            SELECT CASE c.document_type::text WHEN 'Appendix' THEN 'Appendix' ELSE 'Contract' END AS "RecordType", c.contract_code AS "Code", c.title AS "Title",
                   cu.customer_name AS "Customer", 'Review' AS "Kind", c.status::text AS "Status", cur.step_name AS "Step", cur.full_name AS "Person",
                   coalesce(cur.since, c.updated_at) AS "Since"
            FROM qtkd.contract c JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN cur ON cur.contract_id = c.contract_id
            WHERE c.owner_id = {owner} AND c.document_type IN ('Contract', 'Appendix') AND c.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'PriceList', p.price_list_code, c.title, cu.customer_name, 'Review', p.status::text, cur.step_name, cur.full_name, coalesce(cur.since, p.updated_at)
            FROM qtkd.price_list p JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN cur ON cur.price_list_id = p.price_list_id
            WHERE p.owner_id = {owner} AND p.status IN ('Submitted', 'UnderReview')
            UNION ALL
            SELECT 'PriceList', p.price_list_code, c.title, cu.customer_name, 'Customer', 'SentToCustomer', 'Khách hàng', 'Khách hàng phản hồi',
                   (SELECT max(m.sent_at) FROM qtkd.mail_outbox m WHERE m.price_list_id = p.price_list_id AND m.content_version = p.version
                      AND m.purpose = 'PriceListDraft' AND m.state = 'Sent')
            FROM qtkd.price_list p JOIN qtkd.contract c ON c.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            WHERE p.owner_id = {owner} AND p.status = 'Draft' AND NOT qtkd.price_customer_agreed(p.price_list_id)
              AND EXISTS (SELECT 1 FROM qtkd.mail_outbox m WHERE m.price_list_id = p.price_list_id AND m.content_version = p.version
                          AND m.purpose = 'PriceListDraft' AND m.state = 'Sent')
              AND NOT EXISTS (SELECT 1 FROM qtkd.price_list_customer_response r WHERE r.price_list_id = p.price_list_id AND r.version = p.version)
            UNION ALL
            SELECT 'CancelRequest', c.contract_code, c.title, cu.customer_name, 'CancelRequest', q.status,
                   CASE q.status WHEN 'pending-sales' THEN 'Trưởng phòng Kinh doanh quyết định' ELSE 'Ban Giám đốc quyết định' END,
                   a.full_name, q.requested_at
            FROM qtkd.contract_cancellation_request q JOIN qtkd.contract c ON c.contract_id = q.contract_id JOIN qtkd.customer cu ON cu.customer_id = c.customer_id
            LEFT JOIN qtkd.user_account a ON a.user_account_id = CASE q.status WHEN 'pending-sales' THEN q.sales_assignee_id ELSE q.board_assignee_id END
            WHERE q.requested_by = {owner} AND q.status IN ('pending-sales', 'pending-board')
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesContractRow>> LatestContractsAsync(Guid owner, int size, CancellationToken ct) =>
        await (from c in db.Set<Contract>().AsNoTracking()
               join u in db.Set<Customer>().AsNoTracking() on c.CustomerId equals u.CustomerId
               where c.OwnerId == owner && c.DocumentType == ContractDocumentType.Contract
               orderby c.UpdatedAt descending, c.ContractCode
               select new SalesContractRow(c.ContractCode, c.Title, u.CustomerName, c.ContractValue, c.Status.ToString(), c.UpdatedAt))
            .Take(size).ToListAsync(ct);

    public async Task<IReadOnlyList<SalesProgressStepRow>> LatestProgressAsync(Guid owner, CancellationToken ct)
    {
        var latest = await (from c in db.Set<Contract>().AsNoTracking()
                            join u in db.Set<Customer>().AsNoTracking() on c.CustomerId equals u.CustomerId
                            where c.OwnerId == owner && (c.Status == ContractStatus.Submitted || c.Status == ContractStatus.UnderReview)
                                && (c.DocumentType == ContractDocumentType.Contract || c.DocumentType == ContractDocumentType.Appendix)
                            orderby c.UpdatedAt descending
                            select new { c.ContractId, c.ContractCode, u.CustomerName }).FirstOrDefaultAsync(ct);
        if (latest is null) return [];
        var round = await db.Set<ApprovalRound>().AsNoTracking().Where(r => r.ContractId == latest.ContractId)
            .OrderByDescending(r => r.RoundNo).Select(r => r.RoundId).FirstOrDefaultAsync(ct);
        if (round == Guid.Empty) return [];
        return await (from s in db.Set<ApprovalStep>().AsNoTracking()
                      join a in db.UserAccounts.AsNoTracking() on s.AssigneeId equals a.UserId into assignees
                      from a in assignees.DefaultIfEmpty()
                      where s.RoundId == round
                      orderby s.StepOrder
                      select new SalesProgressStepRow(latest.ContractCode, latest.CustomerName, s.StepName, s.StepOrder, s.StepStatus.ToString(),
                          s.Decision == null ? null : s.Decision.ToString(), a == null ? null : a.FullName, s.DecidedAt ?? s.AcceptedAt ?? s.AssignedAt))
            .ToListAsync(ct);
    }
}
