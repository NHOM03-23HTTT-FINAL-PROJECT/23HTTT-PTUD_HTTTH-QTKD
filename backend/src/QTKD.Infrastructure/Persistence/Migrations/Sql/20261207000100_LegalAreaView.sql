-- Legal staff and managers look up the contracts of an area.
WITH grants(role, permission_code) AS (
  SELECT 'LegalStaff', unnest(ARRAY['areas.view']) UNION ALL
  SELECT 'LegalManager', unnest(ARRAY['areas.view'])
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
