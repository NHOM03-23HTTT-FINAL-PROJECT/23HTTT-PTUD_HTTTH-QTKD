ALTER TABLE qtkd.approval_step ADD COLUMN company_signature_canvas text;

-- Upgrade only open payment routes whose Board step has never been assigned.
-- Keep the submitted amounts and any recorded accounting work in the same round.
ALTER TABLE qtkd.approval_round DISABLE TRIGGER round_history;
DO $payment_route$
DECLARE
    item record;
    board_stages jsonb;
    accounting_stages jsonb;
    first_name text;
BEGIN
    FOR item IN
        SELECT r.approval_round_id, r.record_snapshot, s.approval_step_id, s.step_order,
            c.contract_value
        FROM qtkd.approval_round r
        JOIN qtkd.payment_statement p ON p.payment_statement_id = r.payment_statement_id
        JOIN qtkd.contract c ON c.contract_id = p.contract_id
        JOIN LATERAL (
            SELECT step.* FROM qtkd.approval_step step
            WHERE step.approval_round_id = r.approval_round_id
            ORDER BY step.step_order DESC LIMIT 1
        ) s ON true
        WHERE r.record_type = 'PaymentStatement' AND r.result = 'Running' AND p.status = 'Submitted'
          AND jsonb_typeof(r.record_snapshot) = 'object'
          AND COALESCE(r.record_snapshot #>> '{workflow,version}', '1') IN ('1','2')
          AND s.assignee_id IS NULL AND s.decision IS NULL AND s.step_status = 'NotStarted'
          AND s.step_order IN (1, 2)
          AND (s.step_name LIKE 'Ký duyệt%' OR s.step_name = 'Phê duyệt'
               OR s.step_order = 2 AND s.step_name IN ('BoardMember', 'BoardChair'))
    LOOP
        accounting_stages := '[]'::jsonb;
        IF item.step_order = 2 THEN
            accounting_stages := jsonb_build_array(jsonb_build_object(
                'order', 1, 'name', 'Duyệt kế toán', 'type', 'AccountingReview',
                'department', 'KTOAN', 'requiresSignature', false
            ));
        END IF;

        IF item.contract_value < 2000000000 THEN
            first_name := 'Ký duyệt (Phó Giám đốc)';
            board_stages := jsonb_build_array(jsonb_build_object(
                'order', item.step_order, 'name', first_name, 'type', 'BoardSignApproval',
                'department', 'BGD', 'role', 'BoardMember', 'requiresSignature', true
            ));
        ELSE
            first_name := 'Duyệt Phó Giám đốc';
            board_stages := jsonb_build_array(
                jsonb_build_object(
                    'order', item.step_order, 'name', first_name, 'type', 'BoardReview',
                    'department', 'BGD', 'role', 'BoardMember', 'requiresSignature', false
                ),
                jsonb_build_object(
                    'order', item.step_order + 1, 'name', 'Ký duyệt (Tổng Giám đốc)', 'type', 'BoardSignApproval',
                    'department', 'BGD', 'role', 'BoardChair', 'requiresSignature', true
                )
            );
            INSERT INTO qtkd.approval_step(approval_round_id, step_name, step_order, step_status)
            VALUES (item.approval_round_id, 'Ký duyệt (Tổng Giám đốc)', item.step_order + 1, 'NotStarted');
        END IF;

        UPDATE qtkd.approval_step SET step_name = first_name WHERE approval_step_id = item.approval_step_id;
        UPDATE qtkd.approval_round
            SET record_snapshot = jsonb_set(item.record_snapshot, '{workflow}',
                jsonb_build_object('version', 3, 'stages', accounting_stages || board_stages))
        WHERE approval_round_id = item.approval_round_id;
    END LOOP;
END
$payment_route$;
ALTER TABLE qtkd.approval_round ENABLE TRIGGER round_history;

-- Assign the current Board step once its previous steps have been completed.
-- Subsequent steps are assigned when the running workflow advances.
WITH candidates AS (
    SELECT s.approval_step_id, p.payment_statement_id, p.payment_statement_code, s.step_name, reviewer.user_account_id
    FROM qtkd.approval_step s
    JOIN qtkd.approval_round r ON r.approval_round_id = s.approval_round_id
    JOIN qtkd.payment_statement p ON p.payment_statement_id = r.payment_statement_id
    CROSS JOIN LATERAL jsonb_array_elements(
        CASE WHEN jsonb_typeof(r.record_snapshot #> '{workflow,stages}') = 'array'
            THEN r.record_snapshot #> '{workflow,stages}' ELSE '[]'::jsonb END
    ) AS stages(stage)
    JOIN LATERAL (
        SELECT u.user_account_id
        FROM qtkd.user_account u
        JOIN qtkd.department d ON d.department_id = u.department_id
        WHERE d.code = 'BGD' AND u.role::text = stage ->> 'role'
          AND u.status = 'Active' AND NOT u.must_change_password
          AND u.user_account_id <> p.created_by AND u.user_account_id <> r.submitted_by
          AND EXISTS (SELECT FROM qtkd.role_permission g WHERE g.role = u.role AND g.permission_code = 'approvals.approve')
          AND EXISTS (SELECT FROM qtkd.role_permission g WHERE g.role = u.role AND g.permission_code = 'payments.view')
        ORDER BY CASE WHEN u.role::text = 'BoardChair' AND u.user_account_id = d.manager_id THEN 0 ELSE 1 END,
            u.user_account_id
        LIMIT 1
    ) reviewer ON true
    WHERE r.record_type = 'PaymentStatement' AND r.result = 'Running' AND p.status = 'Submitted'
      AND r.record_snapshot #>> '{workflow,version}' = '3'
      AND s.assignee_id IS NULL AND s.decision IS NULL AND s.step_status = 'NotStarted'
      AND stage ->> 'department' = 'BGD' AND stage ->> 'order' = s.step_order::text
      AND stage ->> 'role' IN ('BoardChair','BoardMember')
      AND NOT EXISTS (
          SELECT FROM qtkd.approval_step prior
          WHERE prior.approval_round_id = s.approval_round_id AND prior.step_order < s.step_order
            AND (prior.step_status <> 'Completed' OR prior.decision IS DISTINCT FROM 'Approve')
      )
), assigned AS (
    UPDATE qtkd.approval_step s
    SET assignee_id = c.user_account_id, assigned_at = CURRENT_TIMESTAMP, step_status = 'Pending'
    FROM candidates c WHERE c.approval_step_id = s.approval_step_id
    RETURNING s.approval_step_id, s.assignee_id, c.payment_statement_id, c.payment_statement_code, c.step_name
)
INSERT INTO qtkd.notification (recipient_id, record_type, record_id, content, source_event_key)
SELECT assignee_id, 'PaymentStatement', payment_statement_id,
    'Bảng thanh toán ' || payment_statement_code || ' chờ bạn xử lý bước ' || step_name || '.',
    'payments:board-route:' || approval_step_id
FROM assigned ON CONFLICT DO NOTHING;
