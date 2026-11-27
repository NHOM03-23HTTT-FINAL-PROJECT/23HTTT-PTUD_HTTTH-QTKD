BEGIN;

ALTER TABLE qtkd.volume_line DROP CONSTRAINT volume_line_record_metadata;

INSERT INTO qtkd.audit_log (entity_type, entity_id, action, status_before, value_before)
SELECT 'VolumeLine', volume_line_id, 'OUTPUT_EXCEPTION_RETIRED', confirmation_status,
  jsonb_build_object('exceptionCode', exception_code, 'version', version, 'periodId', volume_period_id)
FROM qtkd.volume_line
WHERE confirmation_status = 'Exception' OR exception_code IS NOT NULL;

UPDATE qtkd.volume_line
SET confirmation_status = NULL, confirmed_at = NULL, confirmed_by = NULL
WHERE confirmation_status = 'Exception';

ALTER TABLE qtkd.volume_line
  DROP COLUMN exception_code,
  ADD CONSTRAINT volume_line_record_metadata CHECK (
    record_code IS NULL OR (
      nullif(btrim(record_code), '') IS NOT NULL AND version IS NOT NULL AND version > 0 AND
      nullif(btrim(unit), '') IS NOT NULL AND performed_at IS NOT NULL AND recorded_by IS NOT NULL AND recorded_at IS NOT NULL AND
      source_kind IS NOT NULL AND source_kind IN ('Document', 'Area') AND nullif(btrim(source_key), '') IS NOT NULL AND
      (area_id IS NULL OR (area_code_snapshot IS NOT NULL AND area_name_snapshot IS NOT NULL)))),
  ADD CONSTRAINT volume_line_confirmation CHECK (
    (confirmation_status IS NULL AND confirmed_by IS NULL AND confirmed_at IS NULL) OR
    (confirmation_status IS NOT DISTINCT FROM 'Confirmed' AND confirmed_by IS NOT NULL AND confirmed_at IS NOT NULL)),
  -- Retained lines without confirmation can be corrected in place. New or updated records require confirmation.
  ADD CONSTRAINT volume_line_confirmed_on_write CHECK (
    record_code IS NULL OR confirmation_status IS NOT DISTINCT FROM 'Confirmed') NOT VALID;

CREATE OR REPLACE FUNCTION qtkd.require_output_lock_snapshot() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  IF OLD.status = 'Confirmed' AND OLD.submitted_revision IS NOT NULL AND OLD.submitted_revision = NEW.revision AND
    EXISTS (SELECT 1 FROM qtkd.volume_period_version v WHERE v.volume_period_id = NEW.volume_period_id
      AND v.revision = NEW.revision AND v.locked_by = NEW.locked_by AND v.locked_at = NEW.locked_at) AND
    EXISTS (SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id) AND
    NOT EXISTS (
      SELECT 1 FROM qtkd.volume_line l WHERE l.volume_period_id = NEW.volume_period_id AND (
        l.confirmation_status IS DISTINCT FROM 'Confirmed' OR NOT EXISTS (
          SELECT 1 FROM qtkd.volume_line_version v
          JOIN qtkd.attachment a ON a.attachment_id = v.attachment_id AND a.volume_line_id = l.volume_line_id
          WHERE v.volume_line_id = l.volume_line_id AND v.version = l.version))) THEN
    RETURN NEW;
  END IF;
  RAISE EXCEPTION 'A complete submitted version and evidence are required to lock outputs' USING ERRCODE = '23514';
END;
$$;

COMMIT;
