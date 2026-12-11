-- Accounting's check of each volume line performed after a suspension, against the confirmed handling plan.
CREATE TABLE qtkd.billing_line_mark (
  mark_id uuid NOT NULL,
  customer_id uuid NOT NULL,
  decision_id uuid NOT NULL,
  volume_line_id uuid NOT NULL,
  mark varchar(30) NOT NULL,
  note varchar(2000),
  marked_by uuid NOT NULL,
  marked_at timestamptz NOT NULL,
  CONSTRAINT billing_line_mark_pkey PRIMARY KEY (mark_id),
  CONSTRAINT billing_line_mark_customer_id_fkey FOREIGN KEY (customer_id) REFERENCES qtkd.customer(customer_id) ON DELETE RESTRICT,
  CONSTRAINT billing_line_mark_volume_line_id_fkey FOREIGN KEY (volume_line_id) REFERENCES qtkd.volume_line(volume_line_id) ON DELETE RESTRICT,
  CONSTRAINT billing_line_mark_marked_by_fkey FOREIGN KEY (marked_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT billing_line_mark_valid CHECK (
    mark IN ('matches-plan', 'needs-clarification') AND (mark = 'matches-plan' OR btrim(coalesce(note, '')) <> ''))
);

CREATE UNIQUE INDEX billing_line_mark_decision_line_key ON qtkd.billing_line_mark (decision_id, volume_line_id);

ALTER TABLE qtkd.billing_line_mark ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.billing_line_mark FROM %I', browser_role);
  END LOOP;
END;
$$;

INSERT INTO qtkd.permission(permission_code, name) VALUES ('customers.billing-dossier', 'Hoàn thiện hồ sơ tính phí khách hàng tạm ngưng')
ON CONFLICT (permission_code) DO NOTHING;
INSERT INTO qtkd.role_permission(role, permission_code) VALUES ('Accountant', 'customers.billing-dossier') ON CONFLICT DO NOTHING;
