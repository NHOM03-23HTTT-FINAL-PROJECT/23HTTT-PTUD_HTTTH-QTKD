-- The permission existed without any holder, so nobody could correct a customer tax code.
INSERT INTO qtkd.role_permission(role, permission_code) VALUES ('SalesManager', 'customers.change-tax')
ON CONFLICT (role, permission_code) DO NOTHING;
