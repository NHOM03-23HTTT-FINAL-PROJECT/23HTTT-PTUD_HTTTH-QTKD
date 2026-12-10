BEGIN;

CREATE SEQUENCE qtkd.output_line_code_seq AS bigint;
CREATE SEQUENCE qtkd.output_unlock_code_seq AS bigint;

CREATE FUNCTION qtkd.format_output_public_code(prefix text, code_year text, code_number bigint)
RETURNS text LANGUAGE sql IMMUTABLE STRICT SET search_path = '' AS $$
    SELECT prefix || '-' || code_year || '-'
        || repeat('0', greatest(6 - length(code_number::text), 0)) || code_number::text
$$;

ALTER TABLE qtkd.volume_line ADD COLUMN public_code character varying(27);
ALTER TABLE qtkd.output_unlock ADD COLUMN public_code character varying(27);

-- Keep the original confirmation state on grandfathered lines while assigning display codes.
-- The exclusive DDL lock keeps both protections in place for all other transactions.
ALTER TABLE qtkd.volume_line DROP CONSTRAINT volume_line_confirmed_on_write;
ALTER TABLE qtkd.volume_line DISABLE TRIGGER guard_output_line;
UPDATE qtkd.volume_line l
SET public_code = qtkd.format_output_public_code('SL', left(p.billing_period, 4), nextval('qtkd.output_line_code_seq'))
FROM qtkd.volume_period p
WHERE p.volume_period_id = l.volume_period_id;
ALTER TABLE qtkd.volume_line ENABLE TRIGGER guard_output_line;
ALTER TABLE qtkd.volume_line ADD CONSTRAINT volume_line_confirmed_on_write CHECK (
    record_code IS NULL OR confirmation_status IS NOT DISTINCT FROM 'Confirmed') NOT VALID;

UPDATE qtkd.output_unlock
SET public_code = qtkd.format_output_public_code('MK', to_char(submitted_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYYY'),
    nextval('qtkd.output_unlock_code_seq'));

ALTER TABLE qtkd.volume_line ALTER COLUMN public_code SET NOT NULL;
ALTER TABLE qtkd.output_unlock ALTER COLUMN public_code SET NOT NULL;
CREATE UNIQUE INDEX volume_line_public_code_key ON qtkd.volume_line(public_code);
CREATE UNIQUE INDEX output_unlock_public_code_key ON qtkd.output_unlock(public_code);

CREATE FUNCTION qtkd.assign_output_public_code() RETURNS trigger LANGUAGE plpgsql SET search_path = '' AS $$
DECLARE
    billing_year text;
BEGIN
    IF TG_OP = 'UPDATE' THEN
        IF NEW.public_code IS DISTINCT FROM OLD.public_code THEN
            RAISE EXCEPTION 'Output public code is immutable' USING ERRCODE = '23514';
        END IF;
    ELSIF TG_TABLE_NAME = 'volume_line' THEN
        SELECT left(p.billing_period, 4) INTO billing_year
        FROM qtkd.volume_period p WHERE p.volume_period_id = NEW.volume_period_id;
        NEW.public_code := qtkd.format_output_public_code('SL', billing_year, nextval('qtkd.output_line_code_seq'));
    ELSE
        NEW.public_code := qtkd.format_output_public_code('MK',
            to_char(NEW.submitted_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYYY'), nextval('qtkd.output_unlock_code_seq'));
    END IF;
    RETURN NEW;
END
$$;

CREATE TRIGGER issue_volume_line_public_code BEFORE INSERT OR UPDATE OF public_code ON qtkd.volume_line
FOR EACH ROW EXECUTE FUNCTION qtkd.assign_output_public_code();
CREATE TRIGGER issue_output_unlock_public_code BEFORE INSERT OR UPDATE OF public_code ON qtkd.output_unlock
FOR EACH ROW EXECUTE FUNCTION qtkd.assign_output_public_code();

COMMIT;
