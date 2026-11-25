-- Only the Operations Manager creates areas; accounting and the board can view them.
DELETE FROM qtkd.role_permission WHERE role = 'OperationsStaff' AND permission_code = 'areas.create';
WITH grants(role, permission_code) AS (
  SELECT 'Accountant', unnest(ARRAY['areas.view']) UNION ALL
  SELECT 'BoardMember', unnest(ARRAY['areas.view']) UNION ALL
  SELECT 'BoardChair', unnest(ARRAY['areas.view'])
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
