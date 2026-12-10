-- Volume reconciliation request: accounting sends it, operations confirms the volume or reports a discrepancy.
ALTER TABLE qtkd.reconciliation
  ADD COLUMN volume_status varchar(20),
  ADD COLUMN volume_requested_by uuid,
  ADD COLUMN volume_requested_at timestamp(6) with time zone,
  ADD COLUMN volume_revision integer,
  ADD COLUMN discrepancy_line_ids uuid[] NOT NULL DEFAULT ARRAY[]::uuid[];

UPDATE qtkd.reconciliation r SET volume_status = 'Confirmed', volume_revision = s.volume_revision
FROM qtkd.payment_statement s
WHERE s.payment_statement_id = r.payment_statement_id AND r.volume_confirmed_at IS NOT NULL;

ALTER TABLE qtkd.reconciliation
  ADD CONSTRAINT reconciliation_volume_status_check CHECK (volume_status IN ('Pending', 'Confirmed', 'Discrepancy')),
  ADD CONSTRAINT reconciliation_volume_revision_positive CHECK (volume_revision > 0),
  ADD CONSTRAINT reconciliation_discrepancy_note_check CHECK (volume_status IS DISTINCT FROM 'Discrepancy' OR nullif(btrim(discrepancy_note), '') IS NOT NULL),
  ADD CONSTRAINT reconciliation_volume_requested_by_fkey FOREIGN KEY (volume_requested_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;
CREATE INDEX reconciliation_volume_requested_by_idx ON qtkd.reconciliation (volume_requested_by);

INSERT INTO qtkd.permission (permission_code, name) VALUES
  ('payments.reconcile', 'payments.reconcile'), ('payments.confirm-volume', 'payments.confirm-volume') ON CONFLICT DO NOTHING;
WITH grants(role, permission_code) AS (
  VALUES ('Accountant', 'payments.reconcile'), ('OperationsStaff', 'payments.confirm-volume'), ('OperationsManager', 'payments.confirm-volume')
) INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
