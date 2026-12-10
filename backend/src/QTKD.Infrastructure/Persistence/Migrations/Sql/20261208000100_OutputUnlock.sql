ALTER TABLE qtkd.document_draft DROP CONSTRAINT document_draft_valid;
ALTER TABLE qtkd.document_draft ADD CONSTRAINT document_draft_valid CHECK (
    (form_key ~ '^(contract-new|area-new|customer-new|price-list-new|output-new)$'
      OR form_key ~ '^(contract-edit|appendix-new|appendix-edit|area-edit|price-list-edit|price-revision|output-edit|output-unlock):[^[:space:]:/]{1,80}$'
      OR form_key ~ '^customer-edit:[^[:space:]:/]{1,80}/(edit|tax|add-person|edit-person:[0-9a-f-]{36})$')
    AND version > 0 AND (base_version IS NULL OR base_version > 0)
    AND jsonb_typeof(content) = 'object' AND octet_length(content::text) <= 262144
);

CREATE TABLE qtkd.output_unlock (
    id uuid PRIMARY KEY,
    period_id uuid NOT NULL REFERENCES qtkd.volume_period,
    base_version_id uuid NOT NULL REFERENCES qtkd.volume_period_version,
    result_version_id uuid REFERENCES qtkd.volume_period_version,
    status text NOT NULL CHECK (status IN ('Pending', 'Approved', 'Rejected', 'Adjusting', 'Completed', 'Stale')),
    discrepancy text NOT NULL,
    reason text NOT NULL,
    basis text NOT NULL,
    scope text NOT NULL,
    impact text NOT NULL,
    payment_references jsonb NOT NULL,
    submitted_by uuid NOT NULL REFERENCES qtkd.user_account,
    submitted_at timestamptz NOT NULL,
    decided_by uuid REFERENCES qtkd.user_account,
    decided_at timestamptz,
    decision_note text,
    opened_by uuid REFERENCES qtkd.user_account,
    opened_at timestamptz
);

CREATE INDEX output_unlock_period_idx ON qtkd.output_unlock(period_id);
CREATE UNIQUE INDEX output_unlock_result_version_id_key ON qtkd.output_unlock(result_version_id);
CREATE UNIQUE INDEX output_unlock_one_active ON qtkd.output_unlock(period_id) WHERE status = 'Adjusting';

CREATE TABLE qtkd.output_unlock_line (
    unlock_id uuid NOT NULL REFERENCES qtkd.output_unlock,
    line_id uuid NOT NULL REFERENCES qtkd.volume_line,
    PRIMARY KEY (unlock_id, line_id)
);

CREATE TABLE qtkd.output_unlock_evidence (
    id uuid PRIMARY KEY,
    unlock_id uuid NOT NULL REFERENCES qtkd.output_unlock,
    name text NOT NULL,
    storage_key text NOT NULL,
    size bigint NOT NULL
);

ALTER TABLE qtkd.volume_period ADD COLUMN active_unlock_id uuid REFERENCES qtkd.output_unlock;
ALTER TABLE qtkd.volume_line_version ADD COLUMN unlock_id uuid REFERENCES qtkd.output_unlock;

CREATE TABLE qtkd.output_reconciliation_hold (
    id uuid PRIMARY KEY,
    line_id uuid NOT NULL REFERENCES qtkd.volume_line,
    opened_version integer NOT NULL,
    reason text NOT NULL,
    reported_by text NOT NULL,
    evidence_id uuid REFERENCES qtkd.attachment,
    opened_by uuid NOT NULL REFERENCES qtkd.user_account,
    opened_at timestamptz NOT NULL,
    closed_by uuid REFERENCES qtkd.user_account,
    closed_at timestamptz,
    closed_version integer,
    conclusion text,
    basis text
);

CREATE UNIQUE INDEX output_hold_one_open ON qtkd.output_reconciliation_hold(line_id) WHERE closed_at IS NULL;

CREATE OR REPLACE FUNCTION qtkd.guard_output_period() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.active_unlock_id IS NOT NULL OR (NEW.status = 'Locked'
            AND coalesce(current_setting('qtkd.history_import', true), '') <> 'on') THEN
            RAISE EXCEPTION 'An output period must be locked through review' USING ERRCODE = '23514';
        END IF;
        RETURN NEW;
    END IF;
    IF OLD.status <> 'Locked' THEN
        IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
        IF NEW.active_unlock_id IS NULL THEN RETURN NEW; END IF;
    ELSIF TG_OP = 'UPDATE' AND NEW.status = 'Locked'
      AND (NEW.volume_period_id, NEW.contract_id, NEW.billing_period) =
          (OLD.volume_period_id, OLD.contract_id, OLD.billing_period) THEN
        IF NEW.active_unlock_id IS NOT NULL
          AND NEW.locked_by IS NOT DISTINCT FROM OLD.locked_by AND NEW.locked_at IS NOT DISTINCT FROM OLD.locked_at
          AND (OLD.active_unlock_id IS NULL OR OLD.active_unlock_id = NEW.active_unlock_id)
          AND EXISTS (SELECT 1 FROM qtkd.output_unlock r WHERE r.id = NEW.active_unlock_id
              AND r.period_id = NEW.volume_period_id AND r.status = 'Adjusting' AND r.decided_by IS NOT NULL)
        THEN RETURN NEW; END IF;
        IF OLD.active_unlock_id IS NOT NULL AND NEW.active_unlock_id IS NULL AND EXISTS (
            SELECT 1 FROM qtkd.output_unlock r JOIN qtkd.volume_period_version v ON v.volume_period_version_id = r.result_version_id
            WHERE r.id = OLD.active_unlock_id AND r.status = 'Completed' AND v.volume_period_id = NEW.volume_period_id
                AND v.revision = NEW.revision AND v.locked_by = NEW.locked_by AND v.locked_at = NEW.locked_at
        ) THEN RETURN NEW; END IF;
    END IF;
    RAISE EXCEPTION 'Locked output period cannot be changed' USING ERRCODE = '23514';
END
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_output_line() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
    period_id uuid;
    locked boolean;
    active_id uuid;
BEGIN
    IF TG_OP = 'INSERT' AND NEW.record_code IS NULL THEN
        IF coalesce(current_setting('qtkd.history_import', true), '') = 'on' THEN RETURN NEW; END IF;
        RAISE EXCEPTION 'New output lines need a record code' USING ERRCODE = '23514';
    END IF;
    IF TG_OP = 'UPDATE' AND
        (OLD.volume_line_id, OLD.volume_period_id, OLD.record_code, OLD.source_kind, OLD.source_key, OLD.recorded_by, OLD.recorded_at)
        IS DISTINCT FROM (NEW.volume_line_id, NEW.volume_period_id, NEW.record_code, NEW.source_kind, NEW.source_key, NEW.recorded_by, NEW.recorded_at)
    THEN RAISE EXCEPTION 'Output line identity and source cannot be changed' USING ERRCODE = '23514'; END IF;
    period_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.volume_period_id ELSE NEW.volume_period_id END;
    SELECT p.status = 'Locked', p.active_unlock_id INTO locked, active_id
      FROM qtkd.volume_period p WHERE p.volume_period_id = period_id FOR UPDATE;
    IF locked AND (TG_OP <> 'UPDATE' OR active_id IS NULL OR NOT EXISTS (
        SELECT 1 FROM qtkd.output_unlock_line l WHERE l.unlock_id = active_id AND l.line_id = OLD.volume_line_id
    )) THEN RAISE EXCEPTION 'Locked output line cannot be changed' USING ERRCODE = '23514'; END IF;
    RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_output_evidence() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
    locked boolean;
    active_id uuid;
BEGIN
    IF TG_OP <> 'INSERT' AND OLD.volume_line_id IS NOT NULL THEN
        RAISE EXCEPTION 'Output evidence is append-only' USING ERRCODE = '23514';
    END IF;
    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    IF NEW.volume_line_id IS NULL THEN RETURN NEW; END IF;
    IF TG_OP = 'UPDATE' THEN
        RAISE EXCEPTION 'A file cannot be moved onto an output line' USING ERRCODE = '23514';
    END IF;
    SELECT p.status = 'Locked', p.active_unlock_id INTO locked, active_id
      FROM qtkd.volume_period p JOIN qtkd.volume_line l ON l.volume_period_id = p.volume_period_id
      WHERE l.volume_line_id = NEW.volume_line_id FOR UPDATE OF p;
    IF locked AND (active_id IS NULL OR NOT EXISTS (
        SELECT 1 FROM qtkd.output_unlock_line l WHERE l.unlock_id = active_id AND l.line_id = NEW.volume_line_id
    )) THEN RAISE EXCEPTION 'Cannot add evidence to a locked period' USING ERRCODE = '23514'; END IF;
    RETURN NEW;
END
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_area_output_handover() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
    locked boolean;
    active_id uuid;
BEGIN
    IF NEW.revision > 1 AND NOT EXISTS (
        SELECT 1 FROM qtkd.area_output_source s
        WHERE s.source_id = NEW.source_id AND s.revision = NEW.revision - 1 AND s.contract_id = NEW.contract_id
          AND s.area_id = NEW.area_id AND s.billing_period = NEW.billing_period AND s.reference = NEW.reference
    ) THEN RAISE EXCEPTION 'An area output revision requires the same source identity' USING ERRCODE = '23514'; END IF;
    SELECT p.status = 'Locked', p.active_unlock_id INTO locked, active_id
      FROM qtkd.volume_period p WHERE p.contract_id = NEW.contract_id AND p.billing_period = NEW.billing_period FOR UPDATE;
    IF locked AND (active_id IS NULL OR NEW.revision = 1 OR NOT EXISTS (
        SELECT 1 FROM qtkd.output_unlock_line l JOIN qtkd.volume_line v ON v.volume_line_id = l.line_id
          WHERE l.unlock_id = active_id AND v.area_source_id = NEW.source_id
    )) THEN RAISE EXCEPTION 'Cannot hand over area output for a locked period' USING ERRCODE = '23514'; END IF;
    RETURN NEW;
END
$$;

CREATE CONSTRAINT TRIGGER require_area_source_on_relock AFTER UPDATE ON qtkd.volume_period
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (OLD.active_unlock_id IS NOT NULL AND NEW.active_unlock_id IS NULL)
EXECUTE FUNCTION qtkd.require_current_area_output_source();

CREATE OR REPLACE FUNCTION qtkd.require_output_lock_snapshot() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
    IF ((OLD.status = 'Confirmed' AND OLD.submitted_revision = NEW.revision)
        OR (OLD.active_unlock_id IS NOT NULL AND NEW.active_unlock_id IS NULL))
      AND EXISTS (
        SELECT 1 FROM qtkd.volume_period_version v WHERE v.volume_period_id = NEW.volume_period_id
          AND v.revision = NEW.revision AND v.locked_by = NEW.locked_by AND v.locked_at = NEW.locked_at
      )
      AND EXISTS (SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id)
      AND NOT EXISTS (
        SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id AND (
          l.confirmation_status IS DISTINCT FROM 'Confirmed' OR NOT EXISTS (
            SELECT 1 FROM qtkd.volume_line_version v JOIN qtkd.attachment a ON a.attachment_id = v.attachment_id
            WHERE v.volume_line_id = l.volume_line_id AND v.version = l.version AND a.volume_line_id = l.volume_line_id
          )
        )
      )
    THEN RETURN NEW; END IF;
    RAISE EXCEPTION 'A complete submitted version and evidence are required to lock outputs' USING ERRCODE = '23514';
END
$$;

CREATE CONSTRAINT TRIGGER require_snapshot_on_relock AFTER UPDATE ON qtkd.volume_period
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (OLD.active_unlock_id IS NOT NULL AND NEW.active_unlock_id IS NULL)
EXECUTE FUNCTION qtkd.require_output_lock_snapshot();

CREATE FUNCTION qtkd.require_closed_output_holds() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM qtkd.output_reconciliation_hold h JOIN qtkd.volume_line l ON l.volume_line_id = h.line_id
        WHERE l.volume_period_id = NEW.volume_period_id AND h.closed_at IS NULL
    ) THEN RAISE EXCEPTION 'Output reconciliation must be completed before locking' USING ERRCODE = '23514'; END IF;
    RETURN NEW;
END
$$;

CREATE CONSTRAINT TRIGGER require_closed_output_holds AFTER UPDATE ON qtkd.volume_period
DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.status = 'Locked' AND NEW.active_unlock_id IS NULL)
EXECUTE FUNCTION qtkd.require_closed_output_holds();

ALTER TABLE qtkd.payment_statement ADD COLUMN volume_period_version_id uuid REFERENCES qtkd.volume_period_version;
CREATE INDEX payment_statement_volume_version_idx ON qtkd.payment_statement(volume_period_version_id);

WITH candidates AS (
    SELECT p.payment_statement_id, min(v.volume_period_version_id::text)::uuid AS version_id
    FROM qtkd.payment_statement p
    JOIN qtkd.volume_period_version v ON v.volume_period_id = p.volume_period_id AND v.locked_at <= p.created_at
    GROUP BY p.payment_statement_id
    HAVING count(*) = 1
)
UPDATE qtkd.payment_statement p SET volume_period_version_id = c.version_id
FROM candidates c WHERE p.payment_statement_id = c.payment_statement_id;

CREATE FUNCTION qtkd.pin_payment_output_version() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
    current_version uuid;
BEGIN
    IF TG_OP = 'UPDATE' THEN
        IF NEW.volume_period_id IS DISTINCT FROM OLD.volume_period_id OR
           (OLD.volume_period_version_id IS NOT NULL AND NEW.volume_period_version_id IS DISTINCT FROM OLD.volume_period_version_id)
        THEN RAISE EXCEPTION 'The payment output reference is immutable' USING ERRCODE = '23514'; END IF;
        IF NEW.volume_period_version_id IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM qtkd.volume_period_version v WHERE v.volume_period_version_id = NEW.volume_period_version_id
              AND v.volume_period_id = NEW.volume_period_id AND v.locked_at <= NEW.created_at
        ) THEN RAISE EXCEPTION 'Invalid historical output reference' USING ERRCODE = '23514'; END IF;
        RETURN NEW;
    END IF;

    IF coalesce(current_setting('qtkd.history_import', true), '') = 'on' AND NEW.volume_period_version_id IS NULL THEN
        RETURN NEW;
    END IF;
    PERFORM 1 FROM qtkd.volume_period p WHERE p.volume_period_id = NEW.volume_period_id
        AND p.contract_id = NEW.contract_id AND p.status = 'Locked' AND p.active_unlock_id IS NULL FOR SHARE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Output period is not available for billing' USING ERRCODE = '23514'; END IF;
    SELECT v.volume_period_version_id INTO current_version FROM qtkd.volume_period_version v
      WHERE v.volume_period_id = NEW.volume_period_id ORDER BY v.revision DESC LIMIT 1;
    IF current_version IS NULL OR (NEW.volume_period_version_id IS NOT NULL AND NEW.volume_period_version_id <> current_version)
    THEN RAISE EXCEPTION 'The selected output snapshot is no longer current' USING ERRCODE = '23514'; END IF;
    NEW.volume_period_version_id := current_version;
    RETURN NEW;
END
$$;

CREATE TRIGGER pin_payment_output_version BEFORE INSERT OR UPDATE OF volume_period_id, volume_period_version_id
ON qtkd.payment_statement FOR EACH ROW EXECUTE FUNCTION qtkd.pin_payment_output_version();

INSERT INTO qtkd.permission (permission_code, name) VALUES ('outputs.unlock.decide', 'outputs.unlock.decide') ON CONFLICT DO NOTHING;
INSERT INTO qtkd.role_permission (role, permission_code) VALUES
    ('BoardMember', 'outputs.view'), ('BoardChair', 'outputs.view'),
    ('BoardMember', 'outputs.unlock.decide'), ('BoardChair', 'outputs.unlock.decide'),
    ('Accountant', 'payments.view')
ON CONFLICT DO NOTHING;

ALTER TABLE qtkd.output_unlock ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.output_unlock_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.output_unlock_evidence ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.output_reconciliation_hold ENABLE ROW LEVEL SECURITY;

REVOKE ALL ON qtkd.output_unlock, qtkd.output_unlock_line, qtkd.output_unlock_evidence, qtkd.output_reconciliation_hold FROM PUBLIC;
DO $$
DECLARE browser_role text;
BEGIN
    FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
        EXECUTE format('REVOKE ALL ON qtkd.output_unlock, qtkd.output_unlock_line, qtkd.output_unlock_evidence, qtkd.output_reconciliation_hold FROM %I', browser_role);
    END LOOP;
END
$$;
