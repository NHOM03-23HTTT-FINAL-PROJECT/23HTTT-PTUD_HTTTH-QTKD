-- SYS-PAY-09: Idempotent forward migration for issued_file_id & issued_file_sha256.
-- Safe on clean DB, DBs that ran older 20261209000200 without these columns, and DBs that already have them.

-- 1. Temporarily drop triggers so historical Issued rows can be backfilled in this transaction.
DROP TRIGGER IF EXISTS payment_statement_guard ON qtkd.payment_statement;
DROP TRIGGER IF EXISTS payment_issued_attachment_guard ON qtkd.attachment;

-- 2. Add columns if missing.
ALTER TABLE qtkd.payment_statement
  ADD COLUMN IF NOT EXISTS issued_file_id uuid,
  ADD COLUMN IF NOT EXISTS issued_file_sha256 varchar(64);

-- 3. Backfill historical Issued rows ONLY when BOTH issued_file_id and issued_file_sha256 are NULL,
--    and ONLY from reliable, non-conflicting outbox/audit evidence (never cross-join file_id and sha).
WITH outbox_ev AS (
  SELECT DISTINCT ON (m.payment_statement_id)
    m.payment_statement_id,
    CASE
      WHEN m.source_id IS NOT NULL AND EXISTS (
        SELECT 1 FROM qtkd.attachment a
        WHERE a.attachment_id = m.source_id
          AND a.record_type = 'PaymentStatement'
          AND a.payment_statement_id = m.payment_statement_id
      ) THEN m.source_id
      ELSE NULL
    END AS file_id,
    CASE
      WHEN m.payload IS NOT NULL
        AND (m.payload::jsonb ->> 'signedFileSha256') ~ '^[0-9A-Fa-f]{64}$'
      THEN upper(trim(m.payload::jsonb ->> 'signedFileSha256'))
      ELSE NULL
    END AS sha256,
    (m.source_id IS NOT NULL OR (m.payload IS NOT NULL AND (m.payload::jsonb ? 'signedFileSha256'))) AS has_any
  FROM qtkd.mail_outbox m
  WHERE m.record_type = 'PaymentStatement'
    AND m.purpose = 'PaymentIssued'
    AND m.payment_statement_id IS NOT NULL
  ORDER BY m.payment_statement_id, m.created_at DESC
),
audit_ev AS (
  SELECT DISTINCT ON (a.entity_id)
    a.entity_id AS payment_statement_id,
    CASE
      WHEN a.value_after IS NOT NULL
        AND (a.value_after::jsonb ->> 'signedFileId') ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
        AND EXISTS (
          SELECT 1 FROM qtkd.attachment att
          WHERE att.attachment_id = (a.value_after::jsonb ->> 'signedFileId')::uuid
            AND att.record_type = 'PaymentStatement'
            AND att.payment_statement_id = a.entity_id
        ) THEN (a.value_after::jsonb ->> 'signedFileId')::uuid
      ELSE NULL
    END AS file_id,
    CASE
      WHEN a.value_after IS NOT NULL
        AND (a.value_after::jsonb ->> 'signedFileSha256') ~ '^[0-9A-Fa-f]{64}$'
      THEN upper(trim(a.value_after::jsonb ->> 'signedFileSha256'))
      ELSE NULL
    END AS sha256,
    (a.value_after IS NOT NULL AND ((a.value_after::jsonb ? 'signedFileId') OR (a.value_after::jsonb ? 'signedFileSha256'))) AS has_any
  FROM qtkd.audit_log a
  WHERE a.entity_type = 'PaymentStatement'
    AND a.action = 'PAYMENT_ISSUED'
  ORDER BY a.entity_id, a.acted_at DESC
),
candidates AS (
  SELECT
    s.payment_statement_id,
    CASE
      WHEN o.file_id IS NOT NULL AND o.sha256 IS NOT NULL
       AND a.file_id IS NOT NULL AND a.sha256 IS NOT NULL
       AND o.file_id = a.file_id AND o.sha256 = a.sha256
        THEN o.file_id
      WHEN o.file_id IS NOT NULL AND o.sha256 IS NOT NULL
       AND (a.payment_statement_id IS NULL OR (NOT coalesce(a.has_any, false))
            OR ((a.file_id IS NULL OR a.file_id = o.file_id) AND (a.sha256 IS NULL OR a.sha256 = o.sha256)))
        THEN o.file_id
      WHEN a.file_id IS NOT NULL AND a.sha256 IS NOT NULL
       AND (o.payment_statement_id IS NULL OR (NOT coalesce(o.has_any, false))
            OR ((o.file_id IS NULL OR o.file_id = a.file_id) AND (o.sha256 IS NULL OR o.sha256 = a.sha256)))
        THEN a.file_id
      ELSE NULL
    END AS resolved_file_id,
    CASE
      WHEN o.file_id IS NOT NULL AND o.sha256 IS NOT NULL
       AND a.file_id IS NOT NULL AND a.sha256 IS NOT NULL
       AND o.file_id = a.file_id AND o.sha256 = a.sha256
        THEN o.sha256
      WHEN o.file_id IS NOT NULL AND o.sha256 IS NOT NULL
       AND (a.payment_statement_id IS NULL OR (NOT coalesce(a.has_any, false))
            OR ((a.file_id IS NULL OR a.file_id = o.file_id) AND (a.sha256 IS NULL OR a.sha256 = o.sha256)))
        THEN o.sha256
      WHEN a.file_id IS NOT NULL AND a.sha256 IS NOT NULL
       AND (o.payment_statement_id IS NULL OR (NOT coalesce(o.has_any, false))
            OR ((o.file_id IS NULL OR o.file_id = a.file_id) AND (o.sha256 IS NULL OR o.sha256 = a.sha256)))
        THEN a.sha256
      ELSE NULL
    END AS resolved_sha256
  FROM qtkd.payment_statement s
  LEFT JOIN outbox_ev o ON o.payment_statement_id = s.payment_statement_id
  LEFT JOIN audit_ev a ON a.payment_statement_id = s.payment_statement_id
  WHERE s.status = 'Issued'
    AND s.issued_file_id IS NULL
    AND s.issued_file_sha256 IS NULL
)
UPDATE qtkd.payment_statement s
SET issued_file_id = c.resolved_file_id,
    issued_file_sha256 = c.resolved_sha256
FROM candidates c
WHERE s.payment_statement_id = c.payment_statement_id
  AND c.resolved_file_id IS NOT NULL
  AND c.resolved_sha256 IS NOT NULL;

-- 4. Indexes & constraints (idempotent).
CREATE INDEX IF NOT EXISTS payment_statement_issued_file_id_idx ON qtkd.payment_statement (issued_file_id);

DO $$
BEGIN
  IF NOT EXISTS (
    SELECT 1 FROM pg_constraint
    WHERE conname = 'payment_statement_issued_file_id_fkey'
      AND conrelid = 'qtkd.payment_statement'::regclass
  ) THEN
    ALTER TABLE qtkd.payment_statement
      ADD CONSTRAINT payment_statement_issued_file_id_fkey
      FOREIGN KEY (issued_file_id) REFERENCES qtkd.attachment (attachment_id) ON DELETE RESTRICT;
  END IF;

  IF NOT EXISTS (
    SELECT 1 FROM pg_constraint
    WHERE conname = 'payment_issued_file_sha256_format'
      AND conrelid = 'qtkd.payment_statement'::regclass
  ) THEN
    ALTER TABLE qtkd.payment_statement
      ADD CONSTRAINT payment_issued_file_sha256_format
      CHECK (issued_file_sha256 IS NULL OR issued_file_sha256 ~ '^[0-9A-Fa-f]{64}$');
  END IF;
END $$;

ALTER TABLE qtkd.payment_statement
  DROP CONSTRAINT IF EXISTS payment_issued_lock,
  ADD CONSTRAINT payment_issued_lock CHECK (
    (status = 'Issued') = is_locked
    AND (status <> 'Issued' OR issued_at IS NOT NULL)
    AND (status = 'Issued' OR (issued_by IS NULL AND issued_file_id IS NULL AND issued_file_sha256 IS NULL))
  );

-- 5. Restore immutability functions & triggers.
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

REVOKE ALL ON FUNCTION qtkd.guard_payment_statement(), qtkd.guard_payment_issued_attachment() FROM PUBLIC;
