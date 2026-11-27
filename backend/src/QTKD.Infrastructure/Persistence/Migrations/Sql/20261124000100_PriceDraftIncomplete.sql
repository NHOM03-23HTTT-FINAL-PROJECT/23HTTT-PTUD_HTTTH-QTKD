-- A Draft price list may be saved incomplete (autosave): period and line prices can still be empty. The list cannot leave Draft until complete.
ALTER TABLE qtkd.price_list ALTER COLUMN effective_from DROP NOT NULL, ALTER COLUMN effective_to DROP NOT NULL;
ALTER TABLE qtkd.price_list_line ALTER COLUMN unit_price DROP NOT NULL, ALTER COLUMN unit DROP NOT NULL;

CREATE OR REPLACE FUNCTION qtkd.guard_price_list_content() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE changed boolean;
BEGIN
  IF NEW.owner_id <> OLD.owner_id OR NEW.created_by <> OLD.created_by OR NEW.price_list_code <> OLD.price_list_code
     OR NEW.contract_id <> OLD.contract_id OR NEW.version_no <> OLD.version_no
     OR NEW.parent_price_list_id IS DISTINCT FROM OLD.parent_price_list_id THEN
    RAISE EXCEPTION 'Price list identity, owner and version chain are immutable' USING ERRCODE = '23514';
  END IF;
  changed := (to_jsonb(NEW) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason'])
    IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason']);
  IF OLD.status IN ('Cancelled', 'Superseded', 'Expired') AND NEW IS DISTINCT FROM OLD
     AND NOT (OLD.status IN ('Superseded','Expired') AND NOT changed AND NEW.status=OLD.status
       AND NEW.applied_from IS NOT DISTINCT FROM OLD.applied_from AND NEW.applied_at IS NOT DISTINCT FROM OLD.applied_at
       AND NEW.applied_to <= OLD.applied_to AND NEW.applied_to >= NEW.applied_from
       AND (to_jsonb(NEW)-'applied_to') = (to_jsonb(OLD)-'applied_to')) THEN
    RAISE EXCEPTION 'Ended price list is read-only' USING ERRCODE = '23514';
  END IF;
  IF changed AND OLD.status NOT IN ('Draft', 'RevisionRequested', 'Rejected') THEN
    RAISE EXCEPTION 'Price list content can only change in Draft, RevisionRequested or Rejected' USING ERRCODE = '23514';
  END IF;
  IF NEW.status <> OLD.status AND NOT (
    (OLD.status = 'Draft' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Submitted' AND NEW.status IN ('UnderReview', 'Draft')) OR
    (OLD.status = 'UnderReview' AND NEW.status IN ('Approved', 'RevisionRequested', 'Rejected')) OR
    (OLD.status IN ('Submitted', 'UnderReview') AND NEW.status = 'Cancelled'
      AND EXISTS (SELECT 1 FROM qtkd.contract WHERE contract_id = NEW.contract_id AND status = 'Cancelled')) OR
    (OLD.status = 'RevisionRequested' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Rejected' AND NEW.status IN ('Draft','Cancelled')) OR
    (OLD.status = 'Approved' AND NEW.status IN ('Effective', 'Superseded', 'Expired')) OR
    (OLD.status = 'Effective' AND NEW.status IN ('Superseded', 'Expired'))) THEN
    RAISE EXCEPTION 'Invalid price list status transition % -> %', OLD.status, NEW.status USING ERRCODE = '23514';
  END IF;
  IF NEW.status NOT IN ('Draft', 'Cancelled') AND (NEW.effective_from IS NULL OR NEW.effective_to IS NULL
     OR EXISTS (SELECT 1 FROM qtkd.price_list_line WHERE price_list_id = NEW.price_list_id AND (unit_price IS NULL OR unit IS NULL))) THEN
    RAISE EXCEPTION 'Price list must be complete before it leaves Draft' USING ERRCODE = '23514';
  END IF;
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;
