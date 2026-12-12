-- Billing checks belong to the customer's n-th suspension instead of a copied decision id.
ALTER TABLE qtkd.billing_line_mark ADD COLUMN suspension_no integer;

WITH numbered AS (
  SELECT a.entity_id AS customer_id, a.value_after->'decision'->>'id' AS decision_id,
         row_number() OVER (PARTITION BY a.entity_id ORDER BY a.acted_at, a.audit_log_id) AS n
  FROM qtkd.audit_log a WHERE a.entity_type = 'Customer' AND a.action = 'CUSTOMER_SUSPENDED')
UPDATE qtkd.billing_line_mark m SET suspension_no = coalesce(
  (SELECT n.n FROM numbered n WHERE n.customer_id = m.customer_id AND n.decision_id = m.decision_id::text),
  greatest(1, (SELECT count(*) FROM numbered n WHERE n.customer_id = m.customer_id)));

ALTER TABLE qtkd.billing_line_mark ALTER COLUMN suspension_no SET NOT NULL;
ALTER TABLE qtkd.billing_line_mark ADD CONSTRAINT billing_line_mark_suspension_no_positive CHECK (suspension_no > 0);
DROP INDEX qtkd.billing_line_mark_decision_line_key;
ALTER TABLE qtkd.billing_line_mark DROP COLUMN decision_id;
CREATE UNIQUE INDEX billing_line_mark_suspension_line_key ON qtkd.billing_line_mark (customer_id, suspension_no, volume_line_id);
