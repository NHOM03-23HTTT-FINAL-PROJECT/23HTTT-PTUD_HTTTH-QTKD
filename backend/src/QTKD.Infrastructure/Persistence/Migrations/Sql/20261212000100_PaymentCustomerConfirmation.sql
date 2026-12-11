-- The table of customer answers now serves price lists and payment statement figures, so its name no longer says "price list".
ALTER TABLE qtkd.price_list_customer_response RENAME TO customer_response;
ALTER TABLE qtkd.customer_response RENAME COLUMN price_list_customer_response_id TO customer_response_id;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_pkey TO customer_response_pkey;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_price_list_id_fkey TO customer_response_price_list_id_fkey;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_mail_outbox_id_fkey TO customer_response_mail_outbox_id_fkey;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_recorded_by_fkey TO customer_response_recorded_by_fkey;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_version TO customer_response_version;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_document TO customer_response_document;
ALTER TABLE qtkd.customer_response
  RENAME CONSTRAINT price_list_customer_response_snapshot TO customer_response_snapshot;
ALTER INDEX qtkd.price_list_customer_response_price_list_id_recorded_at_idx RENAME TO customer_response_price_list_id_recorded_at_idx;
ALTER INDEX qtkd.price_list_customer_response_mail_outbox_id_idx RENAME TO customer_response_mail_outbox_id_idx;
ALTER INDEX qtkd.price_list_customer_response_recorded_by_idx RENAME TO customer_response_recorded_by_idx;
ALTER TRIGGER price_list_customer_response_append_only ON qtkd.customer_response RENAME TO customer_response_append_only;

-- SQL function bodies are not rewritten by a rename.
CREATE OR REPLACE FUNCTION qtkd.price_customer_agreed(pid uuid) RETURNS boolean LANGUAGE sql STABLE SET search_path=pg_catalog,qtkd AS $$
  SELECT coalesce((SELECT r.result='Agreed' AND r.recorded_at >= coalesce((SELECT max(m.sent_at) FROM mail_outbox m
      WHERE m.price_list_id=p.price_list_id AND m.content_version=p.version AND m.purpose='PriceListDraft' AND m.state='Sent'),r.recorded_at)
    FROM price_list p JOIN customer_response r ON r.price_list_id=p.price_list_id AND r.version=p.version
    WHERE p.price_list_id=pid ORDER BY r.recorded_at DESC,r.customer_response_id DESC LIMIT 1),false)
$$;

-- It also keeps the customer's answers to the figures of a payment statement; each send is a qtkd.mail_outbox row (purpose PaymentFigures).
ALTER TABLE qtkd.customer_response
  ALTER COLUMN price_list_id DROP NOT NULL,
  ALTER COLUMN version DROP NOT NULL,
  ADD COLUMN payment_statement_id uuid;

ALTER TABLE qtkd.customer_response
  ADD CONSTRAINT customer_response_statement_fkey FOREIGN KEY (payment_statement_id) REFERENCES qtkd.payment_statement (payment_statement_id) ON DELETE RESTRICT,
  ADD CONSTRAINT customer_response_one_target CHECK (
    (price_list_id IS NOT NULL AND version IS NOT NULL AND payment_statement_id IS NULL) OR
    (price_list_id IS NULL AND version IS NULL AND payment_statement_id IS NOT NULL));
CREATE INDEX customer_response_statement_idx ON qtkd.customer_response (payment_statement_id, recorded_at);

ALTER TABLE qtkd.mail_outbox
  ADD CONSTRAINT mail_outbox_payment_figures_version CHECK (purpose <> 'PaymentFigures' OR content_version IS NOT NULL);
