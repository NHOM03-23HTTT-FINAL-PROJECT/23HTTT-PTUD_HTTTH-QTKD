-- Autosave: an area being created is kept as a draft row of its author until it is created for real; nothing may
-- point at a draft. Unsaved edits of an existing area are kept per user in edit_drafts without changing the area.
ALTER TABLE qtkd.area ADD COLUMN is_draft boolean NOT NULL DEFAULT false,
  ADD COLUMN draft_owner_id uuid REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  ADD COLUMN draft_saved_at timestamptz,
  ADD COLUMN draft_address text,
  ADD COLUMN edit_drafts jsonb NOT NULL DEFAULT '{}'::jsonb;

ALTER TABLE qtkd.area DROP CONSTRAINT area_required, DROP CONSTRAINT area_dimensions;
ALTER TABLE qtkd.area
  ADD CONSTRAINT area_required CHECK (position('/' IN area_code) = 0
    AND (is_draft OR (btrim(area_code) <> '' AND btrim(area_name) <> '' AND btrim(area_type) <> ''))),
  ADD CONSTRAINT area_dimensions CHECK (is_draft OR (area_m2 > 0 AND capacity > 0)),
  ADD CONSTRAINT area_draft_owner CHECK (is_draft = (draft_owner_id IS NOT NULL AND draft_saved_at IS NOT NULL)),
  ADD CONSTRAINT area_draft_active CHECK (NOT is_draft OR status = 'Active'),
  ADD CONSTRAINT area_edit_drafts CHECK (jsonb_typeof(edit_drafts) = 'object');

-- Codes and sibling names are unique among created areas only; each user has at most one area being created.
DROP INDEX qtkd.area_area_code_key;
CREATE UNIQUE INDEX area_area_code_key ON qtkd.area (area_code) WHERE NOT is_draft;
DROP INDEX qtkd.area_code_ci;
CREATE UNIQUE INDEX area_code_ci ON qtkd.area (lower(btrim(area_code))) WHERE NOT is_draft;
DROP INDEX qtkd.area_sibling_name_ci;
CREATE UNIQUE INDEX area_sibling_name_ci ON qtkd.area (parent_area_id, lower(btrim(area_name))) NULLS NOT DISTINCT WHERE NOT is_draft;
CREATE UNIQUE INDEX area_one_draft_per_owner ON qtkd.area (draft_owner_id) WHERE is_draft;

CREATE OR REPLACE FUNCTION qtkd.guard_area_tree() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE parent qtkd.area; cycle_found boolean;
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('qtkd.area.tree', 0));
  IF TG_OP = 'UPDATE' AND NEW.is_draft IS DISTINCT FROM OLD.is_draft THEN
    RAISE EXCEPTION 'An area cannot switch between draft and created' USING ERRCODE = '23514';
  END IF;
  IF NEW.parent_area_id IS NULL THEN
    NEW.level := 1; NEW.hierarchy_path := '/' || NEW.area_code;
  ELSE
    WITH RECURSIVE ancestors AS (
      SELECT a.area_id, a.parent_area_id FROM qtkd.area a WHERE a.area_id = NEW.parent_area_id
      UNION
      SELECT a.area_id, a.parent_area_id FROM qtkd.area a JOIN ancestors p ON a.area_id = p.parent_area_id
    ) SELECT EXISTS (SELECT 1 FROM ancestors WHERE area_id = NEW.area_id) INTO cycle_found;
    IF cycle_found THEN RAISE EXCEPTION 'Area hierarchy cycle' USING ERRCODE = '23514'; END IF;
    SELECT * INTO STRICT parent FROM qtkd.area WHERE area_id = NEW.parent_area_id;
    IF parent.is_draft THEN RAISE EXCEPTION 'A draft area cannot be a parent' USING ERRCODE = '23514'; END IF;
    NEW.level := parent.level + 1; NEW.hierarchy_path := parent.hierarchy_path || '/' || NEW.area_code;
  END IF;
  IF TG_OP = 'UPDATE' THEN
    IF NEW.area_code IS DISTINCT FROM OLD.area_code AND (
      EXISTS (SELECT 1 FROM qtkd.contract_item WHERE area_id = OLD.area_id) OR
      EXISTS (SELECT 1 FROM qtkd.price_list_line WHERE area_id = OLD.area_id) OR
      EXISTS (SELECT 1 FROM qtkd.volume_line WHERE area_id = OLD.area_id)) THEN
      RAISE EXCEPTION 'Referenced area code is immutable' USING ERRCODE = '23514';
    END IF;
    -- Saving someone's unsaved edits is not a change of the area.
    NEW.row_version := OLD.row_version + CASE WHEN (to_jsonb(NEW) - 'row_version' - 'edit_drafts')
      IS DISTINCT FROM (to_jsonb(OLD) - 'row_version' - 'edit_drafts') THEN 1 ELSE 0 END;
  END IF;
  RETURN NEW;
END;
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_area_not_draft() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
BEGIN
  IF NEW.area_id IS NOT NULL AND EXISTS (SELECT 1 FROM qtkd.area WHERE area_id = NEW.area_id AND is_draft) THEN
    RAISE EXCEPTION 'A draft area cannot be used' USING ERRCODE = '23514';
  END IF;
  RETURN NEW;
END;
$$;
REVOKE ALL ON FUNCTION qtkd.guard_area_not_draft() FROM PUBLIC;
CREATE TRIGGER contract_item_area_saved BEFORE INSERT OR UPDATE OF area_id ON qtkd.contract_item
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_not_draft();
CREATE TRIGGER price_list_line_area_saved BEFORE INSERT OR UPDATE OF area_id ON qtkd.price_list_line
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_not_draft();
CREATE TRIGGER volume_line_area_saved BEFORE INSERT OR UPDATE OF area_id ON qtkd.volume_line
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_not_draft();
CREATE TRIGGER area_service_area_saved BEFORE INSERT OR UPDATE OF area_id ON qtkd.area_service
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_not_draft();
CREATE TRIGGER area_assignment_area_saved BEFORE INSERT OR UPDATE OF area_id ON qtkd.area_assignment
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_area_not_draft();
