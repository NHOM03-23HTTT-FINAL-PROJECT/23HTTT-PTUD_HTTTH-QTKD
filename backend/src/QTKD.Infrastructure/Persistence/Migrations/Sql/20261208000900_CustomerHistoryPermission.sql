INSERT INTO qtkd.permission(permission_code,name) VALUES ('customers.history','Xem lịch sử thay đổi khách hàng') ON CONFLICT (permission_code) DO NOTHING;
WITH grants(role, permission_code) AS (
  SELECT 'SalesManager', 'customers.history' UNION ALL
  SELECT 'SystemAdmin', 'customers.history'
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
