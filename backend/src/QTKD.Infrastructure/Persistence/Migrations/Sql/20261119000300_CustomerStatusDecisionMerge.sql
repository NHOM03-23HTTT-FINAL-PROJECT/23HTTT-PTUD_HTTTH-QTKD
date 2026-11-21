-- customer_status_decision is folded into customer: the customer keeps its most recent suspend/reactivate decision.
-- Older decisions that have no audit_log row yet are copied to audit_log (append-only) before the table is dropped.
BEGIN;
SET LOCAL search_path = qtkd, pg_catalog;

-- A decision is not a profile edit: the status_* decision columns must not bump customer.version (the status change itself does).
CREATE OR REPLACE FUNCTION qtkd.guard_customer() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE decision_columns text[] := ARRAY['version', 'status_decision_id', 'status_decision_type', 'status_reason', 'status_basis',
  'status_follow_up_plan', 'status_confirmed_by', 'status_decided_at', 'status_review_metadata'];
BEGIN
  IF NEW.customer_id IS DISTINCT FROM OLD.customer_id OR NEW.tax_code IS DISTINCT FROM OLD.tax_code
    OR NEW.customer_code IS DISTINCT FROM OLD.customer_code THEN
    RAISE EXCEPTION 'Customer identity, code and tax code are immutable' USING ERRCODE = '23514';
  END IF;
  NEW.version := OLD.version + CASE WHEN (to_jsonb(NEW) - decision_columns) IS DISTINCT FROM (to_jsonb(OLD) - decision_columns) THEN 1 ELSE 0 END;
  RETURN NEW;
END;
$$;

ALTER TABLE qtkd.customer
  ADD COLUMN status_decision_id uuid,
  ADD COLUMN status_decision_type qtkd.customer_decision_type,
  ADD COLUMN status_reason text,
  ADD COLUMN status_basis text,
  ADD COLUMN status_follow_up_plan text,
  ADD COLUMN status_confirmed_by uuid,
  ADD COLUMN status_decided_at timestamptz(6),
  ADD COLUMN status_review_metadata jsonb;

-- The latest decision keeps its id: audit rows and notification source keys ('customer:decision:<id>') stay valid.
UPDATE qtkd.customer c SET status_decision_id = d.customer_status_decision_id, status_decision_type = d.decision_type,
  status_reason = d.reason, status_basis = d.basis, status_follow_up_plan = d.follow_up_plan,
  status_confirmed_by = d.confirmed_by, status_decided_at = d.decided_at, status_review_metadata = d.review_metadata
FROM (SELECT DISTINCT ON (customer_id) * FROM qtkd.customer_status_decision
      ORDER BY customer_id, decided_at DESC, customer_status_decision_id DESC) d
WHERE d.customer_id = c.customer_id;

-- Keep every older decision reachable in the audit log unless the services already audited it.
INSERT INTO qtkd.audit_log (entity_type, entity_id, action, actor_id, acted_at, note, value_after)
SELECT 'Customer', d.customer_id, CASE d.decision_type WHEN 'Suspend' THEN 'CUSTOMER_SUSPENDED' ELSE 'CUSTOMER_REACTIVATED' END,
  d.confirmed_by, d.decided_at, d.reason,
  jsonb_build_object('migratedFrom', 'customer_status_decision', 'decisionId', d.customer_status_decision_id,
    'basis', d.basis, 'followUpPlan', d.follow_up_plan, 'review', d.review_metadata)
FROM qtkd.customer_status_decision d
JOIN qtkd.customer c ON c.customer_id = d.customer_id
WHERE c.status_decision_id IS DISTINCT FROM d.customer_status_decision_id
  AND NOT EXISTS (SELECT 1 FROM qtkd.audit_log a
    WHERE a.entity_type = 'Customer' AND a.entity_id = d.customer_id
      AND a.action = CASE d.decision_type WHEN 'Suspend' THEN 'CUSTOMER_SUSPENDED' ELSE 'CUSTOMER_REACTIVATED' END
      AND a.acted_at BETWEEN d.decided_at - interval '1 minute' AND d.decided_at + interval '1 minute');

DROP TABLE qtkd.customer_status_decision;

CREATE INDEX customer_status_confirmed_by_idx ON qtkd.customer (status_confirmed_by);
CREATE INDEX customer_status_decided_at_idx ON qtkd.customer (status_decided_at);
CREATE UNIQUE INDEX customer_status_decision_id_key ON qtkd.customer (status_decision_id);
ALTER TABLE qtkd.customer
  ADD CONSTRAINT customer_status_confirmed_by_fkey FOREIGN KEY (status_confirmed_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  -- All decision columns are set together; a customer that was never suspended has none of them.
  ADD CONSTRAINT customer_status_decision CHECK (
    (status_decision_id IS NULL AND status_decision_type IS NULL AND status_reason IS NULL AND status_basis IS NULL
      AND status_follow_up_plan IS NULL AND status_confirmed_by IS NULL AND status_decided_at IS NULL AND status_review_metadata IS NULL) OR
    (status_decision_id IS NOT NULL AND status_decision_type IS NOT NULL AND btrim(status_reason) <> ''
      AND status_confirmed_by IS NOT NULL AND status_decided_at IS NOT NULL));
COMMIT;
