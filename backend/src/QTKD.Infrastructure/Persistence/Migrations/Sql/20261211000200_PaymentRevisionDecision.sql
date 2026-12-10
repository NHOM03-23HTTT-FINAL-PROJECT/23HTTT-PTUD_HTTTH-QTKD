INSERT INTO qtkd.permission (permission_code, name) VALUES ('payments.approve-revision', 'Duyệt yêu cầu chỉnh sửa bảng thanh toán')
ON CONFLICT DO NOTHING;
WITH grants(role, permission_code) AS (
  SELECT 'BoardMember', 'payments.approve-revision' UNION ALL
  SELECT 'BoardChair', 'payments.approve-revision'
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
