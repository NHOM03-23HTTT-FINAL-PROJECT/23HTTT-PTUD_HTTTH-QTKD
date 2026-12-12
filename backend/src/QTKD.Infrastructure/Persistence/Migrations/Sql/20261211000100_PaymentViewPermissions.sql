INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, 'payments.view'
FROM unnest(ARRAY['Accountant', 'BoardChair', 'BoardMember', 'SalesStaff', 'SalesManager',
                  'OperationsStaff', 'OperationsManager']) AS roles(role)
ON CONFLICT DO NOTHING;
