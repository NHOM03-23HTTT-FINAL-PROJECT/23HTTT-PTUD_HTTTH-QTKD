INSERT INTO qtkd.permission(permission_code,name) VALUES
  ('payments.cancel','Đề nghị hủy bảng thanh toán'),
  ('payments.cancel-approve','Duyệt đề nghị hủy bảng thanh toán')
ON CONFLICT (permission_code) DO NOTHING;
WITH grants(role, permission_code) AS (
  SELECT 'Accountant', 'payments.cancel' UNION ALL
  SELECT 'BoardMember', 'payments.cancel-approve' UNION ALL
  SELECT 'BoardChair', 'payments.cancel-approve'
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
CREATE UNIQUE INDEX IF NOT EXISTS change_request_one_pending_payment_cancellation ON qtkd.change_request (payment_statement_id)
  WHERE request_type = 'Cancellation' AND status = 'Pending' AND payment_statement_id IS NOT NULL;
