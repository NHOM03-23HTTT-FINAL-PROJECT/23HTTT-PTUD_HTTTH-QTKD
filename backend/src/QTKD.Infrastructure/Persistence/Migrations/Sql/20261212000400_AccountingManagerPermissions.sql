INSERT INTO qtkd.role_definition (role, name, department_code)
VALUES ('AccountingManager', 'Kế toán trưởng', 'KTOAN')
ON CONFLICT (role) DO NOTHING;

WITH grants(role, permission_code) AS (
  SELECT 'AccountingManager', unnest(ARRAY[
    'areas.view', 'outputs.view', 'payments.view', 'prices.view', 'customers.billing-dossier',
    'payments.create', 'payments.reconcile', 'payments.cancel', 'payments.request-revision',
    'approvals.track', 'approvals.approve', 'approvals.assign'
  ])
)
INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;

-- Upgrade the current accounting manager without touching credentials or historical actors.
UPDATE qtkd.user_account AS u
SET role = 'AccountingManager'
FROM qtkd.department AS d
WHERE d.code = 'KTOAN' AND d.manager_id = u.user_account_id
  AND d.department_id = u.department_id AND u.role = 'Accountant';
