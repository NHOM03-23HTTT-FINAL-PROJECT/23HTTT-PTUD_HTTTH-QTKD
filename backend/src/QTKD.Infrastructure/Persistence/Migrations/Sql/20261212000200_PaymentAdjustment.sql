-- An adjustment statement runs alongside its signed original: one in-progress statement per period, and one per original.
DROP INDEX qtkd.payment_one_processing;
CREATE UNIQUE INDEX payment_one_processing ON qtkd.payment_statement (contract_id, billing_period)
  WHERE status IN ('Draft','Calculated','Reconciled','Submitted','Approved','Signing','Signed','Revision') AND original_statement_id IS NULL;
CREATE UNIQUE INDEX payment_one_adjustment ON qtkd.payment_statement (original_statement_id)
  WHERE status IN ('Draft','Calculated','Reconciled','Submitted','Approved','Signing','Signed','Revision') AND original_statement_id IS NOT NULL;
