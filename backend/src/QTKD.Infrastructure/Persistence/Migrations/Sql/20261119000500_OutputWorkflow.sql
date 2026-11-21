ALTER TABLE qtkd.volume_period ADD return_reason character varying(1000);

ALTER TABLE qtkd.volume_period ADD revision integer NOT NULL DEFAULT 0;

ALTER TABLE qtkd.volume_period ADD submitted_at timestamp with time zone;

ALTER TABLE qtkd.volume_period ADD submitted_by uuid;

ALTER TABLE qtkd.volume_period ADD submitted_revision integer;

ALTER TABLE qtkd.volume_line ALTER COLUMN area_id DROP NOT NULL;

ALTER TABLE qtkd.volume_line ADD area_code_snapshot text;

ALTER TABLE qtkd.volume_line ADD area_name_snapshot text;

ALTER TABLE qtkd.volume_line ADD confirmation_status character varying(20);

ALTER TABLE qtkd.volume_line ADD confirmed_at timestamp with time zone;

ALTER TABLE qtkd.volume_line ADD confirmed_by uuid;

ALTER TABLE qtkd.volume_line ADD exception_code character varying(80);

ALTER TABLE qtkd.volume_line ADD performed_at timestamp with time zone;

ALTER TABLE qtkd.volume_line ADD record_code character varying(40);

ALTER TABLE qtkd.volume_line ADD recorded_at timestamp with time zone;

ALTER TABLE qtkd.volume_line ADD recorded_by uuid;

ALTER TABLE qtkd.volume_line ADD source_key character varying(120);

ALTER TABLE qtkd.volume_line ADD source_kind character varying(20);

ALTER TABLE qtkd.volume_line ADD unit character varying(50);

ALTER TABLE qtkd.volume_line ADD version integer;

ALTER TABLE qtkd.attachment ADD volume_line_id uuid;

CREATE TABLE qtkd.volume_line_version (
    volume_line_id uuid NOT NULL,
    version integer NOT NULL,
    before_data jsonb,
    after_data jsonb NOT NULL,
    reason character varying(1000),
    attachment_id uuid NOT NULL,
    changed_by uuid NOT NULL,
    changed_at timestamp with time zone NOT NULL,
    CONSTRAINT volume_line_version_pkey PRIMARY KEY (volume_line_id, version),
    CONSTRAINT volume_line_version_attachment_id_fkey FOREIGN KEY (attachment_id) REFERENCES qtkd.attachment (attachment_id) ON DELETE RESTRICT,
    CONSTRAINT volume_line_version_changed_by_fkey FOREIGN KEY (changed_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
    CONSTRAINT volume_line_version_volume_line_id_fkey FOREIGN KEY (volume_line_id) REFERENCES qtkd.volume_line (volume_line_id) ON DELETE RESTRICT
);

CREATE TABLE qtkd.volume_period_version (
    volume_period_version_id uuid NOT NULL,
    volume_period_id uuid NOT NULL,
    revision integer NOT NULL,
    snapshot jsonb NOT NULL,
    locked_by uuid NOT NULL,
    locked_at timestamp with time zone NOT NULL,
    CONSTRAINT volume_period_version_pkey PRIMARY KEY (volume_period_version_id),
    CONSTRAINT volume_period_version_locked_by_fkey FOREIGN KEY (locked_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
    CONSTRAINT volume_period_version_volume_period_id_fkey FOREIGN KEY (volume_period_id) REFERENCES qtkd.volume_period (volume_period_id) ON DELETE RESTRICT
);

CREATE INDEX volume_period_submitted_by_idx ON qtkd.volume_period (submitted_by);

CREATE INDEX volume_line_confirmed_by_idx ON qtkd.volume_line (confirmed_by);

CREATE INDEX volume_line_performed_at_idx ON qtkd.volume_line (performed_at);

CREATE UNIQUE INDEX volume_line_record_code_key ON qtkd.volume_line (record_code);

CREATE INDEX volume_line_recorded_by_idx ON qtkd.volume_line (recorded_by);

CREATE UNIQUE INDEX volume_line_source_key ON qtkd.volume_line (source_kind, source_key);

CREATE INDEX attachment_volume_line_id_idx ON qtkd.attachment (volume_line_id);

CREATE INDEX volume_line_version_attachment_id_idx ON qtkd.volume_line_version (attachment_id);

CREATE INDEX volume_line_version_changed_by_idx ON qtkd.volume_line_version (changed_by);

CREATE INDEX volume_period_version_locked_by_idx ON qtkd.volume_period_version (locked_by);

CREATE UNIQUE INDEX volume_period_version_revision_key ON qtkd.volume_period_version (volume_period_id, revision);

ALTER TABLE qtkd.attachment ADD CONSTRAINT attachment_volume_line_id_fkey FOREIGN KEY (volume_line_id) REFERENCES qtkd.volume_line (volume_line_id) ON DELETE RESTRICT;

ALTER TABLE qtkd.volume_line ADD CONSTRAINT volume_line_confirmed_by_fkey FOREIGN KEY (confirmed_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;

ALTER TABLE qtkd.volume_line ADD CONSTRAINT volume_line_recorded_by_fkey FOREIGN KEY (recorded_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;

ALTER TABLE qtkd.volume_period ADD CONSTRAINT volume_period_submitted_by_fkey FOREIGN KEY (submitted_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;

ALTER TABLE qtkd.attachment DROP CONSTRAINT attachment_one_target;
ALTER TABLE qtkd.attachment ADD CONSTRAINT attachment_one_target CHECK (
  (record_type = 'Contract' AND contract_id IS NOT NULL AND payment_statement_id IS NULL AND volume_line_id IS NULL) OR
  (record_type = 'PaymentStatement' AND payment_statement_id IS NOT NULL AND contract_id IS NULL AND volume_line_id IS NULL) OR
  (record_type = 'VolumeLine' AND volume_line_id IS NOT NULL AND contract_id IS NULL AND payment_statement_id IS NULL));

ALTER TABLE qtkd.volume_line ADD CONSTRAINT volume_line_record_metadata CHECK (
  record_code IS NULL OR (
    nullif(btrim(record_code), '') IS NOT NULL AND version IS NOT NULL AND version > 0 AND
    nullif(btrim(unit), '') IS NOT NULL AND performed_at IS NOT NULL AND recorded_by IS NOT NULL AND recorded_at IS NOT NULL AND
    source_kind IS NOT NULL AND source_kind IN ('Document', 'Area') AND nullif(btrim(source_key), '') IS NOT NULL AND
    confirmation_status IS NOT NULL AND (
      (confirmation_status = 'Confirmed' AND confirmed_by IS NOT NULL AND confirmed_at IS NOT NULL AND exception_code IS NULL) OR
      (confirmation_status = 'Exception' AND confirmed_by IS NULL AND confirmed_at IS NULL AND exception_code IS NOT NULL)) AND
    (area_id IS NULL OR (area_code_snapshot IS NOT NULL AND area_name_snapshot IS NOT NULL))));

ALTER TABLE qtkd.volume_period ADD CONSTRAINT volume_period_review_consistent CHECK (
  revision >= 0 AND (
    (submitted_revision IS NULL AND submitted_by IS NULL AND submitted_at IS NULL) OR
    (submitted_revision IS NOT NULL AND submitted_revision = revision AND submitted_by IS NOT NULL AND submitted_at IS NOT NULL
      AND status IN ('Confirmed', 'Locked'))));
ALTER TABLE qtkd.volume_line_version ADD CONSTRAINT volume_line_version_valid CHECK (
  jsonb_typeof(after_data) = 'object' AND (
    (version = 1 AND before_data IS NULL AND reason IS NULL) OR
    (version > 1 AND before_data IS NOT NULL AND jsonb_typeof(before_data) = 'object' AND nullif(btrim(reason), '') IS NOT NULL)));
ALTER TABLE qtkd.volume_period_version ADD CONSTRAINT volume_period_version_valid
  CHECK (revision > 0 AND jsonb_typeof(snapshot) = 'object');

CREATE FUNCTION qtkd.guard_output_period() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.status = 'Locked' AND coalesce(current_setting('qtkd.history_import', true), '') <> 'on' THEN
      RAISE EXCEPTION 'An output period must be locked through review' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
  END IF;
  IF OLD.status = 'Locked' THEN
    RAISE EXCEPTION 'Locked output period cannot be changed' USING ERRCODE = '23514';
  END IF;
  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END;
$$;

CREATE TRIGGER guard_output_period BEFORE INSERT OR UPDATE OR DELETE ON qtkd.volume_period
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_output_period();

CREATE FUNCTION qtkd.guard_output_line() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
  period_id uuid;
BEGIN
  -- Older fixtures may be restored without metadata that was never collected.
  IF TG_OP = 'INSERT' AND NEW.record_code IS NULL THEN
    IF coalesce(current_setting('qtkd.history_import', true), '') = 'on' THEN RETURN NEW; END IF;
    RAISE EXCEPTION 'New output lines need a record code' USING ERRCODE = '23514';
  END IF;
  IF TG_OP = 'UPDATE' THEN
    IF (OLD.volume_line_id, OLD.volume_period_id, OLD.record_code, OLD.source_kind, OLD.source_key, OLD.recorded_by, OLD.recorded_at)
      IS DISTINCT FROM (NEW.volume_line_id, NEW.volume_period_id, NEW.record_code, NEW.source_kind, NEW.source_key, NEW.recorded_by, NEW.recorded_at) THEN
      RAISE EXCEPTION 'Output line identity and source cannot be changed' USING ERRCODE = '23514';
    END IF;
  END IF;
  period_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.volume_period_id ELSE NEW.volume_period_id END;
  IF (SELECT status FROM qtkd.volume_period WHERE volume_period_id = period_id FOR UPDATE) = 'Locked' THEN
    RAISE EXCEPTION 'Locked output line cannot be changed' USING ERRCODE = '23514';
  END IF;
  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END;
$$;

CREATE TRIGGER guard_output_line BEFORE INSERT OR UPDATE OR DELETE ON qtkd.volume_line
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_output_line();

CREATE FUNCTION qtkd.guard_output_evidence() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
  target_line uuid;
BEGIN
  IF TG_OP <> 'INSERT' AND OLD.volume_line_id IS NOT NULL THEN
    RAISE EXCEPTION 'Output evidence is append-only' USING ERRCODE = '23514';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  target_line := NEW.volume_line_id;
  IF target_line IS NULL THEN RETURN NEW; END IF;
  IF TG_OP = 'UPDATE' THEN
    RAISE EXCEPTION 'A file cannot be moved onto an output line' USING ERRCODE = '23514';
  END IF;
  IF (SELECT p.status FROM qtkd.volume_period p
      JOIN qtkd.volume_line l ON l.volume_period_id = p.volume_period_id
      WHERE l.volume_line_id = target_line FOR UPDATE OF p) = 'Locked' THEN
    RAISE EXCEPTION 'Cannot add evidence to a locked period' USING ERRCODE = '23514';
  END IF;
  RETURN NEW;
END;
$$;

CREATE TRIGGER guard_output_evidence BEFORE INSERT OR UPDATE OR DELETE ON qtkd.attachment
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_output_evidence();

CREATE FUNCTION qtkd.reject_output_history_change() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  RAISE EXCEPTION 'Output history is append-only' USING ERRCODE = '23514';
END;
$$;

CREATE TRIGGER volume_line_version_append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON qtkd.volume_line_version
  FOR EACH STATEMENT EXECUTE FUNCTION qtkd.reject_output_history_change();
CREATE TRIGGER volume_period_version_append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON qtkd.volume_period_version
  FOR EACH STATEMENT EXECUTE FUNCTION qtkd.reject_output_history_change();

CREATE FUNCTION qtkd.require_output_lock_snapshot() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  IF OLD.status = 'Confirmed' AND OLD.submitted_revision IS NOT NULL AND OLD.submitted_revision = NEW.revision AND
    EXISTS (SELECT 1 FROM qtkd.volume_period_version v WHERE v.volume_period_id = NEW.volume_period_id
      AND v.revision = NEW.revision AND v.locked_by = NEW.locked_by AND v.locked_at = NEW.locked_at) AND
    EXISTS (SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id) AND
    NOT EXISTS (
      SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id AND (
        l.confirmation_status IS DISTINCT FROM 'Confirmed' OR l.exception_code IS NOT NULL OR NOT EXISTS (
          SELECT 1 FROM qtkd.volume_line_version v
          JOIN qtkd.attachment a ON a.attachment_id = v.attachment_id AND a.volume_line_id = l.volume_line_id
          WHERE v.volume_line_id = l.volume_line_id AND v.version = l.version))) THEN
    RETURN NEW;
  END IF;
  RAISE EXCEPTION 'A complete submitted version and evidence are required to lock outputs' USING ERRCODE = '23514';
END;
$$;

CREATE CONSTRAINT TRIGGER require_output_lock_snapshot AFTER UPDATE ON qtkd.volume_period
  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
  WHEN (NEW.status = 'Locked' AND OLD.status <> 'Locked')
  EXECUTE FUNCTION qtkd.require_output_lock_snapshot();

ALTER TABLE qtkd.volume_line_version ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.volume_period_version ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.volume_line_version, qtkd.volume_period_version FROM %I', browser_role);
  END LOOP;
END;
$$;

INSERT INTO qtkd.permission (permission_code, name)
SELECT code, code FROM unnest(ARRAY['outputs.view', 'outputs.create', 'outputs.adjust', 'outputs.submit', 'outputs.lock']) AS code
ON CONFLICT (permission_code) DO NOTHING;

INSERT INTO qtkd.role_permission (role, permission_code)
SELECT role::qtkd.user_role, code FROM (
  SELECT 'OperationsStaff', unnest(ARRAY['outputs.view', 'outputs.create', 'outputs.adjust', 'outputs.submit'])
  UNION ALL
  SELECT 'OperationsManager', unnest(ARRAY['outputs.view', 'outputs.lock'])
  UNION ALL
  SELECT 'Accountant', unnest(ARRAY['outputs.view'])
) AS grants(role, code)
ON CONFLICT (role, permission_code) DO NOTHING;
