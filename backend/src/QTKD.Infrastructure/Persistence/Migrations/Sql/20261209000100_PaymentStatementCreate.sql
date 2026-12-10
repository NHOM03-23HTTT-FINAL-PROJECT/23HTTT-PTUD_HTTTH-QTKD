-- Statement code and the locked volume revision a statement was built from; accounting may create statements.
ALTER TABLE qtkd.payment_statement
  ADD COLUMN payment_statement_code varchar(20),
  ADD COLUMN volume_revision integer;

WITH numbered AS (
  SELECT payment_statement_id,
         'BTT-' || to_char(created_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYYY') || '-' ||
         lpad(row_number() OVER (PARTITION BY to_char(created_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYYY')
                                 ORDER BY created_at, payment_statement_id)::text, 3, '0') AS code
  FROM qtkd.payment_statement
)
UPDATE qtkd.payment_statement s SET payment_statement_code = n.code FROM numbered n
WHERE n.payment_statement_id = s.payment_statement_id;

UPDATE qtkd.payment_statement s SET volume_revision = coalesce(
  (SELECT max(v.revision) FROM qtkd.volume_period_version v WHERE v.volume_period_id = s.volume_period_id), 1);

ALTER TABLE qtkd.payment_statement
  ALTER COLUMN payment_statement_code SET NOT NULL,
  ALTER COLUMN volume_revision SET NOT NULL,
  ADD CONSTRAINT payment_statement_code_format CHECK (payment_statement_code ~ '^BTT-[0-9]{4}-[0-9]{3,}$'),
  ADD CONSTRAINT payment_volume_revision_positive CHECK (volume_revision > 0);
CREATE UNIQUE INDEX payment_statement_code_key ON qtkd.payment_statement (payment_statement_code);

INSERT INTO qtkd.permission (permission_code, name) VALUES ('payments.create', 'payments.create') ON CONFLICT DO NOTHING;
WITH grants(role, permission_code) AS (
  SELECT 'Accountant', unnest(ARRAY['payments.view', 'payments.create'])
) INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
