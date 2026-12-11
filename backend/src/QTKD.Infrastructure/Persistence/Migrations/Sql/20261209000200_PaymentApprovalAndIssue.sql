-- SYS-PAY-04, SYS-PAY-05 & SYS-PAY-09: content version, submission note, issuer accountability,
-- immutable issued file reference & SHA-256, immutability guards for submitted/issued payment statements
-- and attachments (PAY-05, APR-04), and role grants.
ALTER TABLE qtkd.payment_statement
  ADD COLUMN version integer NOT NULL DEFAULT 1,
  ADD COLUMN submission_note text,
  ADD COLUMN issued_by uuid,
  ADD COLUMN issued_file_id uuid,
  ADD COLUMN issued_file_sha256 varchar(64);

-- Backfill issued_by ONLY when an explicit PAYMENT_ISSUED audit event with a non-null actor exists.
-- Never invent issued_by = created_by for historical/legacy Issued rows without audit evidence!
UPDATE qtkd.payment_statement s
SET issued_by = a.actor_id
FROM (
  SELECT DISTINCT ON (entity_id) entity_id, actor_id
  FROM qtkd.audit_log
  WHERE entity_type = 'PaymentStatement' AND action = 'PAYMENT_ISSUED' AND actor_id IS NOT NULL
  ORDER BY entity_id, acted_at DESC
) a
WHERE s.payment_statement_id = a.entity_id
  AND s.status = 'Issued'
  AND s.issued_by IS NULL;

CREATE INDEX payment_statement_issued_by_idx ON qtkd.payment_statement (issued_by);
CREATE INDEX payment_statement_issued_file_id_idx ON qtkd.payment_statement (issued_file_id);

ALTER TABLE qtkd.payment_statement
  ADD CONSTRAINT payment_statement_issued_by_fkey FOREIGN KEY (issued_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  ADD CONSTRAINT payment_statement_issued_file_id_fkey FOREIGN KEY (issued_file_id) REFERENCES qtkd.attachment (attachment_id) ON DELETE RESTRICT,
  ADD CONSTRAINT payment_version_positive CHECK (version > 0),
  ADD CONSTRAINT payment_issued_file_sha256_format CHECK (issued_file_sha256 IS NULL OR issued_file_sha256 ~ '^[0-9A-Fa-f]{64}$'),
  DROP CONSTRAINT payment_issued_lock,
  ADD CONSTRAINT payment_issued_lock CHECK (
    (status = 'Issued') = is_locked
    AND (status <> 'Issued' OR issued_at IS NOT NULL)
    AND (status = 'Issued' OR (issued_by IS NULL AND issued_file_id IS NULL AND issued_file_sha256 IS NULL))
  );

CREATE OR REPLACE FUNCTION qtkd.guard_payment_statement() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE
  figures_changed boolean;
BEGIN
  IF TG_OP = 'DELETE' THEN
    IF OLD.is_locked OR OLD.status = 'Issued' THEN
      RAISE EXCEPTION 'Issued payment statement is immutable' USING ERRCODE = '23514';
    END IF;
    RETURN OLD;
  END IF;

  IF TG_OP = 'INSERT' THEN
    IF NEW.status = 'Issued' THEN
      IF coalesce(current_setting('qtkd.history_import', true), '') <> 'on' THEN
        IF NEW.issued_by IS NULL OR NEW.issued_at IS NULL OR NEW.issued_file_id IS NULL OR NEW.issued_file_sha256 IS NULL THEN
          RAISE EXCEPTION 'Issuing a payment statement requires issued_by, issued_at, issued_file_id and issued_file_sha256' USING ERRCODE = '23514';
        END IF;
      END IF;
      IF NEW.issued_file_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM qtkd.attachment a
        WHERE a.attachment_id = NEW.issued_file_id
          AND a.record_type = 'PaymentStatement'
          AND a.payment_statement_id = NEW.payment_statement_id
      ) THEN
        RAISE EXCEPTION 'Issued file must belong to this payment statement' USING ERRCODE = '23514';
      END IF;
    END IF;
    RETURN NEW;
  END IF;

  IF OLD.is_locked OR OLD.status = 'Issued' THEN
    RAISE EXCEPTION 'Issued payment statement is immutable' USING ERRCODE = '23514';
  END IF;

  IF (NEW.payment_statement_id, NEW.payment_statement_code, NEW.contract_id, NEW.billing_period, NEW.created_by, NEW.created_at)
     IS DISTINCT FROM
     (OLD.payment_statement_id, OLD.payment_statement_code, OLD.contract_id, OLD.billing_period, OLD.created_by, OLD.created_at)
     OR NEW.original_statement_id IS DISTINCT FROM OLD.original_statement_id THEN
    RAISE EXCEPTION 'Payment statement identity and creator are immutable' USING ERRCODE = '23514';
  END IF;

  IF OLD.status = 'Rejected' AND NEW.status <> 'Rejected' THEN
    RAISE EXCEPTION 'Rejected payment statement cannot re-enter workflow' USING ERRCODE = '23514';
  END IF;

  IF OLD.status = 'Cancelled' AND NEW IS DISTINCT FROM OLD THEN
    RAISE EXCEPTION 'Cancelled payment statement is read-only' USING ERRCODE = '23514';
  END IF;

  IF NEW.status = 'Issued' THEN
    IF NEW.issued_by IS NULL OR NEW.issued_at IS NULL OR NEW.issued_file_id IS NULL OR NEW.issued_file_sha256 IS NULL THEN
      RAISE EXCEPTION 'Issuing a payment statement requires issued_by, issued_at, issued_file_id and issued_file_sha256' USING ERRCODE = '23514';
    END IF;
    IF NOT EXISTS (
      SELECT 1 FROM qtkd.attachment a
      WHERE a.attachment_id = NEW.issued_file_id
        AND a.record_type = 'PaymentStatement'
        AND a.payment_statement_id = NEW.payment_statement_id
    ) THEN
      RAISE EXCEPTION 'Issued file must belong to this payment statement' USING ERRCODE = '23514';
    END IF;
  END IF;

  figures_changed := (to_jsonb(NEW) - ARRAY['status', 'version', 'submission_note', 'issued_at', 'issued_by', 'issued_file_id', 'issued_file_sha256', 'is_locked'])
    IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['status', 'version', 'submission_note', 'issued_at', 'issued_by', 'issued_file_id', 'issued_file_sha256', 'is_locked']);

  IF figures_changed AND OLD.status NOT IN ('Draft', 'Calculated', 'Reconciled', 'Revision') THEN
    RAISE EXCEPTION 'Payment statement figures are locked in status %', OLD.status USING ERRCODE = '23514';
  END IF;

  IF NEW.version < OLD.version THEN
    RAISE EXCEPTION 'Payment statement version cannot decrease' USING ERRCODE = '23514';
  END IF;

  IF figures_changed AND NEW.version = OLD.version THEN
    NEW.version := OLD.version + 1;
  END IF;

  RETURN NEW;
END;
$$;

CREATE TRIGGER payment_statement_guard BEFORE INSERT OR UPDATE OR DELETE ON qtkd.payment_statement
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_payment_statement();

CREATE OR REPLACE FUNCTION qtkd.guard_payment_statement_line() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE
  stmt_id uuid;
  stmt_status qtkd.payment_status;
  stmt_locked boolean;
BEGIN
  stmt_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.payment_statement_id ELSE NEW.payment_statement_id END;
  SELECT s.status, s.is_locked INTO stmt_status, stmt_locked
  FROM qtkd.payment_statement s
  WHERE s.payment_statement_id = stmt_id
  FOR SHARE;

  IF stmt_locked OR stmt_status NOT IN ('Draft', 'Calculated', 'Reconciled', 'Revision') THEN
    RAISE EXCEPTION 'Payment statement lines are locked in status %', stmt_status USING ERRCODE = '23514';
  END IF;

  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END;
$$;

CREATE TRIGGER payment_statement_line_guard BEFORE INSERT OR UPDATE OR DELETE ON qtkd.payment_statement_line
  FOR EACH ROW
  WHEN (coalesce(current_setting('qtkd.history_import', true), '') <> 'on')
  EXECUTE FUNCTION qtkd.guard_payment_statement_line();

CREATE OR REPLACE FUNCTION qtkd.guard_payment_issued_attachment() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
BEGIN
  IF OLD.payment_statement_id IS NOT NULL AND EXISTS (
    SELECT 1 FROM qtkd.payment_statement s
    WHERE s.payment_statement_id = OLD.payment_statement_id
      AND (s.issued_file_id = OLD.attachment_id OR s.is_locked OR s.status = 'Issued')
  ) THEN
    RAISE EXCEPTION 'Attachment of an issued payment statement is immutable' USING ERRCODE = '23514';
  END IF;

  IF TG_OP = 'UPDATE' AND NEW.payment_statement_id IS NOT NULL AND NEW.payment_statement_id IS DISTINCT FROM OLD.payment_statement_id THEN
    IF EXISTS (
      SELECT 1 FROM qtkd.payment_statement s
      WHERE s.payment_statement_id = NEW.payment_statement_id
        AND (s.is_locked OR s.status = 'Issued')
    ) THEN
      RAISE EXCEPTION 'Cannot reattach file onto an issued payment statement' USING ERRCODE = '23514';
    END IF;
  END IF;

  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END;
$$;

CREATE TRIGGER payment_issued_attachment_guard BEFORE UPDATE OR DELETE ON qtkd.attachment
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_payment_issued_attachment();

REVOKE ALL ON FUNCTION qtkd.guard_payment_statement(), qtkd.guard_payment_statement_line(), qtkd.guard_payment_issued_attachment() FROM PUBLIC;

WITH grants(role, permission_code) AS (
  SELECT 'Accountant', unnest(ARRAY['approvals.track', 'approvals.approve']) UNION ALL
  SELECT 'BoardMember', unnest(ARRAY['payments.view']) UNION ALL
  SELECT 'BoardChair', unnest(ARRAY['payments.view'])
) INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;
