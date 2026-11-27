-- An unapproved price list stays editable while Rejected; status and history rules are unchanged.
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
    (OLD.status = 'RevisionRequested' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Rejected' AND NEW.status IN ('Draft','Cancelled')) OR
    (OLD.status = 'Approved' AND NEW.status IN ('Effective', 'Superseded', 'Expired')) OR
    (OLD.status = 'Effective' AND NEW.status IN ('Superseded', 'Expired'))) THEN
    RAISE EXCEPTION 'Invalid price list status transition % -> %', OLD.status, NEW.status USING ERRCODE = '23514';
  END IF;
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_price_list_line() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE p qtkd.price_list; ci qtkd.contract_item;
BEGIN
  SELECT * INTO p FROM qtkd.price_list WHERE price_list_id = CASE WHEN TG_OP = 'DELETE' THEN OLD.price_list_id ELSE NEW.price_list_id END FOR SHARE;
  IF TG_OP = 'UPDATE' AND (to_jsonb(NEW) - ARRAY['is_open', 'applied_from', 'applied_to'])
     IS NOT DISTINCT FROM (to_jsonb(OLD) - ARRAY['is_open', 'applied_from', 'applied_to']) THEN
    RETURN NEW; -- synchronized columns only
  END IF;
  -- Lines of an already-decided list are frozen. Only the demo seed/import sets qtkd.history_import (SET LOCAL) to load history.
  IF p.status NOT IN ('Draft', 'RevisionRequested', 'Rejected')
     AND NOT (TG_OP = 'INSERT' AND coalesce(current_setting('qtkd.history_import', true), '') = 'on') THEN
    RAISE EXCEPTION 'Price lines can only change while the price list is Draft, RevisionRequested or Rejected' USING ERRCODE = '23514';
  END IF;
  IF TG_OP IN ('UPDATE', 'DELETE') AND EXISTS (SELECT 1 FROM qtkd.payment_statement_line WHERE price_list_line_id = OLD.price_list_line_id) THEN
    RAISE EXCEPTION 'A price line used by a payment statement cannot be changed; create a new version' USING ERRCODE = '23514';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  IF TG_OP = 'UPDATE' AND NEW.price_list_id <> OLD.price_list_id THEN
    RAISE EXCEPTION 'Price line cannot move to another price list' USING ERRCODE = '23514';
  END IF;
  SELECT * INTO ci FROM qtkd.contract_item WHERE contract_item_id = NEW.contract_item_id;
  IF NOT FOUND OR ci.contract_id <> p.contract_id OR ci.service_id <> NEW.service_id OR ci.area_id IS DISTINCT FROM NEW.area_id THEN
    RAISE EXCEPTION 'Price line service and area must belong to the contract' USING ERRCODE = '23514';
  END IF;
  NEW.contract_id := p.contract_id;
  NEW.is_open := p.status IN ('Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected');
  RETURN NEW;
END;
$$;
