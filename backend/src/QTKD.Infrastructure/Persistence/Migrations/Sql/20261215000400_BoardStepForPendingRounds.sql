-- Rounds that finished the legal step before the Board stage was routed automatically still wait for a manual
-- Board assignment that no screen offers any more. Give that step to the active Board member of its role and open it,
-- keeping the assignee and the completed history.
DO $$
DECLARE
    r record;
    approver uuid;
BEGIN
    FOR r IN
        SELECT s.approval_step_id, rd.contract_id, rd.price_list_id,
               CASE WHEN stage.name = 'BoardChair' THEN 'BoardChair' ELSE 'BoardMember' END AS board_role,
               rd.contract_id IS NOT NULL AND s.step_order = (SELECT max(o.step_order) FROM qtkd.approval_step o
                   WHERE o.approval_round_id = s.approval_round_id) AS must_sign,
               COALESCE(c.title, 'Bảng giá ' || pl.price_list_code) AS title
        FROM qtkd.approval_round rd
        JOIN qtkd.approval_step s ON s.approval_round_id = rd.approval_round_id
        CROSS JOIN LATERAL (
            SELECT CASE WHEN jsonb_typeof(t.e) = 'string' THEN t.e #>> '{}' ELSE t.e ->> 'key' END AS name
            FROM jsonb_array_elements(CASE WHEN jsonb_typeof(rd.record_snapshot -> 'workflow' -> 'stages') = 'array'
                THEN rd.record_snapshot -> 'workflow' -> 'stages' ELSE '[]'::jsonb END) WITH ORDINALITY AS t(e, n)
            WHERE t.n = s.step_order) stage
        LEFT JOIN qtkd.contract c ON c.contract_id = rd.contract_id
        LEFT JOIN qtkd.price_list pl ON pl.price_list_id = rd.price_list_id
        WHERE rd.result = 'Running' AND s.step_status = 'NotStarted' AND s.assignee_id IS NULL
            AND stage.name IN ('BoardMember', 'BoardChair', 'board')
            AND (rd.price_list_id IS NULL OR rd.record_snapshot -> 'workflow' -> 'stages' @> '["LegalStaff"]'::jsonb)
            AND NOT EXISTS (SELECT 1 FROM qtkd.approval_step p WHERE p.approval_round_id = s.approval_round_id
                AND p.step_order < s.step_order AND (p.step_status <> 'Completed' OR p.decision IS DISTINCT FROM 'Approve'))
        ORDER BY rd.submitted_at, s.step_order
    LOOP
        SELECT u.user_account_id INTO approver
        FROM qtkd.user_account u JOIN qtkd.department d ON d.department_id = u.department_id
        WHERE d.code = 'BGD' AND u.role = r.board_role::qtkd.user_role AND u.status = 'Active' AND NOT u.must_change_password
            AND (NOT r.must_sign OR u.can_sign)
            AND EXISTS (SELECT 1 FROM qtkd.role_permission p WHERE p.role = u.role AND p.permission_code = 'approvals.approve')
        ORDER BY u.user_account_id LIMIT 1;
        IF approver IS NULL THEN
            RAISE WARNING 'No active % can take the Board step %', r.board_role, r.approval_step_id;
            CONTINUE;
        END IF;
        -- The history guard accepts a new assignee only on the move from NotStarted to Pending.
        UPDATE qtkd.approval_step SET step_status = 'Pending', assignee_id = approver, assigned_at = now()
        WHERE approval_step_id = r.approval_step_id;
        UPDATE qtkd.approval_step SET step_status = 'Reviewing', accepted_at = now() WHERE approval_step_id = r.approval_step_id;
        INSERT INTO qtkd.notification(recipient_id, record_type, record_id, content, source_event_key, send_status)
        VALUES (approver, CASE WHEN r.price_list_id IS NULL THEN 'Contract' ELSE 'PriceList' END::qtkd.record_type,
            COALESCE(r.contract_id, r.price_list_id), 'Bạn được phân công Phê duyệt hồ sơ ' || r.title || '.',
            'board-step:' || r.approval_step_id, 'Pending')
        ON CONFLICT DO NOTHING;
    END LOOP;
END;
$$;
