DROP INDEX qtkd.area_output_source_reference_key;
CREATE INDEX area_output_source_reference_key
  ON qtkd.area_output_source (contract_id, billing_period, reference) WHERE revision = 1;

-- Keep any legacy first revisions that already share the new key. Guard new entries under the same lock as the API.
CREATE FUNCTION qtkd.guard_area_output_reference() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended(
    'qtkd-area-handover:' || NEW.contract_id::text || ':' || NEW.billing_period || ':' || NEW.reference, 0));
  IF EXISTS (
    SELECT 1 FROM qtkd.area_output_source s
    WHERE s.revision = 1 AND s.contract_id = NEW.contract_id
      AND s.billing_period = NEW.billing_period AND s.reference = NEW.reference
  ) THEN
    RAISE EXCEPTION 'The document number already exists for this contract and period'
      USING ERRCODE = '23505', CONSTRAINT = 'area_output_source_reference_key';
  END IF;
  RETURN NEW;
END;
$$;

CREATE TRIGGER guard_area_output_reference BEFORE INSERT ON qtkd.area_output_source
  FOR EACH ROW WHEN (NEW.revision = 1) EXECUTE FUNCTION qtkd.guard_area_output_reference();
