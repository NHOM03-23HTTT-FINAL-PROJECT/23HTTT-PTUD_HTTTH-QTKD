-- Price check, customer confirmation and completion details of a payment statement reconciliation.
ALTER TABLE qtkd.reconciliation
  ADD COLUMN price_checked_by uuid,
  ADD COLUMN price_mismatch_at timestamp(6) with time zone,
  ADD COLUMN customer_contact_name varchar(200),
  ADD COLUMN customer_email varchar(254),
  ADD COLUMN customer_result_by uuid,
  ADD COLUMN customer_result_at timestamp(6) with time zone,
  ADD COLUMN reconcile_note text;

ALTER TABLE qtkd.reconciliation
  ADD CONSTRAINT reconciliation_price_mismatch_note_check CHECK (price_mismatch_at IS NULL OR nullif(btrim(price_mismatch_note), '') IS NOT NULL),
  ADD CONSTRAINT reconciliation_customer_disagreed_note_check
    CHECK (customer_result IS DISTINCT FROM 'Disagreed' OR nullif(btrim(customer_feedback), '') IS NOT NULL),
  ADD CONSTRAINT reconciliation_price_checked_by_fkey FOREIGN KEY (price_checked_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  ADD CONSTRAINT reconciliation_customer_result_by_fkey FOREIGN KEY (customer_result_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;
CREATE INDEX reconciliation_price_checked_by_idx ON qtkd.reconciliation (price_checked_by);
CREATE INDEX reconciliation_customer_result_by_idx ON qtkd.reconciliation (customer_result_by);
