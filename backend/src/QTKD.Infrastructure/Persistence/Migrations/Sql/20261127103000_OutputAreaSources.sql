CREATE TABLE qtkd.area_output_source (
  source_id uuid NOT NULL,
  revision integer NOT NULL,
  reference varchar(120) NOT NULL,
  contract_id uuid NOT NULL,
  billing_period varchar(7) NOT NULL,
  area_id uuid NOT NULL,
  area_code varchar(50) NOT NULL,
  area_name varchar(200) NOT NULL,
  service_id uuid NOT NULL,
  quantity numeric(19,4) NOT NULL,
  unit varchar(50) NOT NULL,
  performed_at timestamptz NOT NULL,
  confirmed_by uuid NOT NULL,
  confirmed_at timestamptz NOT NULL,
  evidence_name varchar(255) NOT NULL,
  evidence_key varchar(32) NOT NULL,
  evidence_size bigint NOT NULL,
  reason varchar(1000),
  CONSTRAINT area_output_source_pkey PRIMARY KEY (source_id, revision),
  CONSTRAINT area_output_source_area_id_fkey FOREIGN KEY (area_id) REFERENCES qtkd.area(area_id) ON DELETE RESTRICT,
  CONSTRAINT area_output_source_contract_id_fkey FOREIGN KEY (contract_id) REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
  CONSTRAINT area_output_source_service_id_fkey FOREIGN KEY (service_id) REFERENCES qtkd.service(service_id) ON DELETE RESTRICT,
  CONSTRAINT area_output_source_confirmed_by_fkey FOREIGN KEY (confirmed_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT area_output_source_valid CHECK (
    ((revision = 1 AND reason IS NULL) OR
      (revision > 1 AND reason IS NOT NULL AND btrim(reason) <> '')) AND
    btrim(reference) <> '' AND btrim(area_code) <> '' AND btrim(area_name) <> '' AND btrim(unit) <> '' AND
    quantity >= 0 AND billing_period = to_char(performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYYY-MM') AND
    btrim(evidence_name) <> '' AND evidence_key ~ '^[a-f0-9]{32}$' AND evidence_size BETWEEN 1 AND 20971520)
);

CREATE UNIQUE INDEX area_output_source_reference_key
  ON qtkd.area_output_source (area_id, contract_id, reference) WHERE revision = 1;

ALTER TABLE qtkd.volume_line
  ADD COLUMN area_source_id uuid,
  ADD COLUMN area_source_revision integer,
  ADD CONSTRAINT volume_line_area_source_fkey FOREIGN KEY (area_source_id, area_source_revision)
    REFERENCES qtkd.area_output_source (source_id, revision) ON DELETE RESTRICT,
  ADD CONSTRAINT volume_line_area_source_match CHECK (
    (area_source_id IS NULL AND area_source_revision IS NULL) OR
    (area_source_id IS NOT NULL AND area_source_revision IS NOT NULL AND
      source_kind IS NOT DISTINCT FROM 'Area' AND source_key IS NOT DISTINCT FROM upper(area_source_id::text)));

CREATE UNIQUE INDEX volume_line_area_source_key ON qtkd.volume_line (area_source_id);

CREATE TRIGGER area_output_source_append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON qtkd.area_output_source
  FOR EACH STATEMENT EXECUTE FUNCTION qtkd.reject_output_history_change();

CREATE FUNCTION qtkd.guard_area_output_handover() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  IF NEW.revision > 1 AND NOT EXISTS (
    SELECT 1 FROM qtkd.area_output_source s
    WHERE s.source_id = NEW.source_id AND s.revision = NEW.revision - 1 AND s.contract_id = NEW.contract_id
      AND s.area_id = NEW.area_id AND s.billing_period = NEW.billing_period AND s.reference = NEW.reference
  ) THEN
    RAISE EXCEPTION 'An area output revision requires the same source identity' USING ERRCODE = '23514';
  END IF;
  IF (SELECT status FROM qtkd.volume_period
      WHERE contract_id = NEW.contract_id AND billing_period = NEW.billing_period FOR UPDATE) = 'Locked' THEN
    RAISE EXCEPTION 'Cannot hand over area output for a locked period' USING ERRCODE = '23514';
  END IF;
  RETURN NEW;
END;
$$;

CREATE TRIGGER guard_area_output_handover BEFORE INSERT ON qtkd.area_output_source
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_output_handover();

CREATE FUNCTION qtkd.require_current_area_output_source() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
BEGIN
  IF EXISTS (
    SELECT 1 FROM qtkd.volume_line l
    JOIN qtkd.area_output_source s ON s.source_id = l.area_source_id AND s.revision > l.area_source_revision
    WHERE l.volume_period_id = NEW.volume_period_id
  ) THEN
    RAISE EXCEPTION 'The latest area output revision must be received before locking' USING ERRCODE = '23514';
  END IF;
  RETURN NEW;
END;
$$;

CREATE CONSTRAINT TRIGGER require_current_area_output_source AFTER UPDATE ON qtkd.volume_period
  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
  WHEN (NEW.status = 'Locked' AND OLD.status <> 'Locked')
  EXECUTE FUNCTION qtkd.require_current_area_output_source();

ALTER TABLE qtkd.area_output_source ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.area_output_source FROM %I', browser_role);
  END LOOP;
END;
$$;
