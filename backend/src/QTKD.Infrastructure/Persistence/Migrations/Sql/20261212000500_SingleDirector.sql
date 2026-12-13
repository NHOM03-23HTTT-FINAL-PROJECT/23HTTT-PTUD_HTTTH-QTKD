-- PostgreSQL cannot drop an enum label, so 'BoardChair' stays in qtkd.user_role but nothing uses it any more.
CREATE TEMP TABLE single_director ON COMMIT DROP AS
SELECT u.user_account_id
FROM qtkd.user_account u
LEFT JOIN qtkd.department d ON d.manager_id = u.user_account_id AND d.code = 'BGD'
WHERE u.role IN ('BoardMember', 'BoardChair') AND u.status <> 'Disabled'
ORDER BY (d.department_id IS NOT NULL) DESC, (u.role = 'BoardChair') DESC, u.user_account_id
LIMIT 1;

UPDATE qtkd.login_session s
SET is_revoked = true, end_reason = 'Revoked', revocation_reason = 'permissions-changed'
FROM qtkd.user_account u
WHERE u.user_account_id = s.user_account_id AND u.role IN ('BoardMember', 'BoardChair') AND NOT s.is_revoked;

UPDATE qtkd.user_account u
SET role = 'BoardMember',
    status = CASE WHEN u.user_account_id IN (SELECT user_account_id FROM single_director) THEN u.status ELSE 'Disabled' END,
    can_sign = u.user_account_id IN (SELECT user_account_id FROM single_director)
WHERE u.role IN ('BoardMember', 'BoardChair');

UPDATE qtkd.department SET manager_id = (SELECT user_account_id FROM single_director)
WHERE code = 'BGD' AND EXISTS (SELECT 1 FROM single_director);

-- Undecided steps of running rounds move to the director; the history guard forbids changing an assignee.
ALTER TABLE qtkd.approval_step DISABLE TRIGGER step_history;

UPDATE qtkd.approval_step s
SET assignee_id = d.user_account_id
FROM single_director d, qtkd.approval_round r, qtkd.user_account u
WHERE r.approval_round_id = s.approval_round_id AND r.result = 'Running' AND s.decision IS NULL
  AND u.user_account_id = s.assignee_id AND u.role = 'BoardMember' AND u.user_account_id <> d.user_account_id;

ALTER TABLE qtkd.approval_step ENABLE TRIGGER step_history;

-- Board steps that were due but still waiting for an assignment.
UPDATE qtkd.approval_step s
SET assignee_id = d.user_account_id, assigned_at = CURRENT_TIMESTAMP, step_status = 'Pending'
FROM single_director d, qtkd.approval_round r
WHERE r.approval_round_id = s.approval_round_id AND r.result = 'Running'
  AND s.step_name IN ('Phê duyệt', 'Ban Giám đốc') AND s.assignee_id IS NULL AND s.step_status = 'NotStarted'
  AND NOT EXISTS (SELECT 1 FROM qtkd.approval_step p WHERE p.approval_round_id = s.approval_round_id
    AND p.step_order < s.step_order AND (p.step_status <> 'Completed' OR p.decision IS DISTINCT FROM 'Approve'));

UPDATE qtkd.contract_cancellation_request SET board_assignee_id = (SELECT user_account_id FROM single_director)
WHERE status IN ('pending-sales', 'pending-board') AND board_assignee_id IS NOT NULL AND EXISTS (SELECT 1 FROM single_director);

INSERT INTO qtkd.role_permission (role, permission_code)
SELECT 'BoardMember', permission_code FROM qtkd.role_permission WHERE role = 'BoardChair'
ON CONFLICT DO NOTHING;
DELETE FROM qtkd.role_permission WHERE role = 'BoardChair' OR (role = 'BoardMember' AND permission_code = 'approvals.assign');
DELETE FROM qtkd.role_definition WHERE role = 'BoardChair';
UPDATE qtkd.role_definition SET name = 'Giám đốc' WHERE role = 'BoardMember';

CREATE UNIQUE INDEX user_account_single_director_key ON qtkd.user_account (role)
  WHERE role = 'BoardMember' AND status <> 'Disabled';
