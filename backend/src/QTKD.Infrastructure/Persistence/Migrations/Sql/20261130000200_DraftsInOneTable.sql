-- Autosave keeps every unsaved create/edit form in qtkd.document_draft. Drafts move out of the record tables, which get
-- back the constraints they had before drafts were stored in them.

ALTER TABLE qtkd.document_draft DROP CONSTRAINT document_draft_valid;
ALTER TABLE qtkd.document_draft ADD CONSTRAINT document_draft_valid CHECK (
  (form_key ~ '^(contract-new|area-new|customer-new|price-list-new|output-new)$'
    OR form_key ~ '^(contract-edit|appendix-new|appendix-edit|area-edit|price-list-edit|price-revision|output-edit):[^[:space:]:/]{1,80}$'
    OR form_key ~ '^customer-edit:[^[:space:]:/]{1,80}/(edit|tax|add-person|edit-person:[0-9a-f-]{36})$') AND
  version > 0 AND (base_version IS NULL OR base_version > 0) AND
  jsonb_typeof(content) = 'object' AND octet_length(content::text) <= 262144);

-- 1. Areas: the area being created and the unsaved edits of an area.
INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT a.draft_owner_id, 'area-new', NULL, 1, a.draft_saved_at, jsonb_build_object(
    'areaCode', nullif(a.area_code, ''), 'areaName', nullif(a.area_name, ''), 'areaType', nullif(a.area_type, ''),
    'parentCode', parent.area_code, 'coordinates', a.coordinates, 'address', a.draft_address,
    'areaM2', nullif(a.area_m2, 0), 'capacity', nullif(a.capacity, 0), 'technicalDescription', a.technical_description)
FROM qtkd.area a LEFT JOIN qtkd.area parent ON parent.area_id = a.parent_area_id
WHERE a.is_draft
ON CONFLICT (user_id, form_key) DO NOTHING;

INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT u.user_account_id, 'area-edit:' || a.area_code, (d.value->>'baseVersion')::integer, 1, (d.value->>'savedAt')::timestamptz,
  d.value->'values'
FROM qtkd.area a CROSS JOIN LATERAL jsonb_each(a.edit_drafts) d
JOIN qtkd.user_account u ON u.user_account_id::text = d.key
WHERE NOT a.is_draft AND jsonb_typeof(d.value->'values') = 'object'
ON CONFLICT (user_id, form_key) DO NOTHING;

DELETE FROM qtkd.area WHERE is_draft;

-- 2. Customers: the customer being created and the unsaved edit forms of a customer.
INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT DISTINCT ON (c.created_by) c.created_by, 'customer-new', NULL, 1, c.updated_at, jsonb_build_object(
    'name', c.customer_name, 'taxCode', coalesce(c.tax_code, ''), 'address', coalesce(c.address, ''),
    'representative', coalesce(c.legal_representative, ''), 'contactName', coalesce(c.contact_name, ''),
    'contactTitle', coalesce(c.contact_title, ''), 'phone', coalesce(c.phone, ''), 'email', coalesce(c.email, ''),
    'customerGroup', coalesce(c.customer_group, ''), 'serviceGroups', to_jsonb(coalesce(c.service_groups, ARRAY[]::text[])))
FROM qtkd.customer c
WHERE c.is_draft
ORDER BY c.created_by, c.updated_at DESC
ON CONFLICT (user_id, form_key) DO NOTHING;

INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT u.user_account_id, 'customer-edit:' || c.customer_code || '/' || f.key, (f.value->>'baseVersion')::integer, 1,
  (f.value->>'savedAt')::timestamptz, f.value->'values'
FROM qtkd.customer c CROSS JOIN LATERAL jsonb_each(c.edit_drafts) d CROSS JOIN LATERAL jsonb_each(d.value) f
JOIN qtkd.user_account u ON u.user_account_id::text = d.key
WHERE NOT c.is_draft AND jsonb_typeof(f.value->'values') = 'object'
  AND f.key ~ '^(edit|tax|add-person|edit-person:[0-9a-f-]{36})$'
ON CONFLICT (user_id, form_key) DO NOTHING;

DELETE FROM qtkd.customer WHERE is_draft;

-- 3. Price lists: a new list still missing its period, lines or prices, and a new version still missing its reason.
--    Only lists nothing else refers to are moved; anything still incomplete afterwards stops the migration below.
CREATE TEMP TABLE autosaved_price_list ON COMMIT DROP AS
SELECT p.* FROM qtkd.price_list p
WHERE p.status = 'Draft'
  AND NOT EXISTS (SELECT 1 FROM qtkd.mail_outbox m WHERE m.price_list_id = p.price_list_id)
  AND NOT EXISTS (SELECT 1 FROM qtkd.approval_round r WHERE r.price_list_id = p.price_list_id)
  AND NOT EXISTS (SELECT 1 FROM qtkd.price_list_customer_response r WHERE r.price_list_id = p.price_list_id)
  AND NOT EXISTS (SELECT 1 FROM qtkd.payment_statement s WHERE s.price_list_id = p.price_list_id)
  AND NOT EXISTS (SELECT 1 FROM qtkd.price_list child WHERE child.parent_price_list_id = p.price_list_id)
  AND ((p.parent_price_list_id IS NOT NULL AND p.adjustment_reason IS NULL)
    OR (p.parent_price_list_id IS NULL AND p.appendix_contract_id IS NULL AND (p.effective_from IS NULL OR p.effective_to IS NULL
      OR NOT EXISTS (SELECT 1 FROM qtkd.price_list_line l WHERE l.price_list_id = p.price_list_id)
      OR EXISTS (SELECT 1 FROM qtkd.price_list_line l WHERE l.price_list_id = p.price_list_id AND (l.unit_price IS NULL OR l.unit IS NULL)))));

INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT DISTINCT ON (p.created_by, source.price_list_code) p.created_by, 'price-revision:' || source.price_list_code, source.version, 1,
  p.updated_at, jsonb_build_object(
    'from', coalesce(p.effective_from::text, ''), 'to', coalesce(p.effective_to::text, ''),
    'appendix', coalesce(p.appendix_contract_id::text, ''), 'reason', '',
    'rates', coalesce((SELECT jsonb_agg(jsonb_build_object('serviceId', l.service_id, 'areaId', l.area_id,
      'price', coalesce(l.unit_price::text, ''))) FROM qtkd.price_list_line l WHERE l.price_list_id = p.price_list_id), '[]'::jsonb))
FROM autosaved_price_list p JOIN qtkd.price_list source ON source.price_list_id = p.parent_price_list_id
ORDER BY p.created_by, source.price_list_code, p.updated_at DESC
ON CONFLICT (user_id, form_key) DO NOTHING;

INSERT INTO qtkd.document_draft (user_id, form_key, base_version, version, saved_at, content)
SELECT DISTINCT ON (p.owner_id) p.owner_id, 'price-list-new', NULL, 1, p.updated_at, jsonb_build_object(
    'customerCode', cu.customer_code, 'contractCode', k.contract_code, 'draft', jsonb_build_object(
      'effectiveFrom', coalesce(p.effective_from::text, ''), 'effectiveTo', coalesce(p.effective_to::text, ''),
      'lines', coalesce((SELECT jsonb_agg(jsonb_build_object('key', l.price_list_line_id, 'serviceId', l.service_id,
        'areaId', coalesce(l.area_id::text, ''), 'unit', coalesce(l.unit, ''), 'unitPrice', coalesce(l.unit_price::text, ''),
        'taxRate', l.tax_rate::text)) FROM qtkd.price_list_line l WHERE l.price_list_id = p.price_list_id), '[]'::jsonb)))
FROM autosaved_price_list p JOIN qtkd.contract k ON k.contract_id = p.contract_id JOIN qtkd.customer cu ON cu.customer_id = k.customer_id
WHERE p.parent_price_list_id IS NULL
ORDER BY p.owner_id, p.updated_at DESC
ON CONFLICT (user_id, form_key) DO NOTHING;

DELETE FROM qtkd.price_list_line WHERE price_list_id IN (SELECT price_list_id FROM autosaved_price_list);
DELETE FROM qtkd.price_list WHERE price_list_id IN (SELECT price_list_id FROM autosaved_price_list);

-- 4. Areas get back their original rules.
DROP TRIGGER contract_item_area_saved ON qtkd.contract_item;
DROP TRIGGER price_list_line_area_saved ON qtkd.price_list_line;
DROP TRIGGER volume_line_area_saved ON qtkd.volume_line;
DROP TRIGGER area_service_area_saved ON qtkd.area_service;
DROP TRIGGER area_assignment_area_saved ON qtkd.area_assignment;
DROP FUNCTION qtkd.guard_area_not_draft();

CREATE OR REPLACE FUNCTION qtkd.guard_area_tree() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE parent qtkd.area; cycle_found boolean;
BEGIN
  PERFORM pg_advisory_xact_lock(hashtextextended('qtkd.area.tree', 0));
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
    NEW.level := parent.level + 1; NEW.hierarchy_path := parent.hierarchy_path || '/' || NEW.area_code;
  END IF;
  IF TG_OP = 'UPDATE' THEN
    IF NEW.area_code IS DISTINCT FROM OLD.area_code AND (
      EXISTS (SELECT 1 FROM qtkd.contract_item WHERE area_id = OLD.area_id) OR
      EXISTS (SELECT 1 FROM qtkd.price_list_line WHERE area_id = OLD.area_id) OR
      EXISTS (SELECT 1 FROM qtkd.volume_line WHERE area_id = OLD.area_id)) THEN
      RAISE EXCEPTION 'Referenced area code is immutable' USING ERRCODE = '23514';
    END IF;
    NEW.row_version := OLD.row_version + CASE WHEN (to_jsonb(NEW) - 'row_version') IS DISTINCT FROM (to_jsonb(OLD) - 'row_version') THEN 1 ELSE 0 END;
  END IF;
  RETURN NEW;
END;
$$;

ALTER TABLE qtkd.area DROP CONSTRAINT area_required, DROP CONSTRAINT area_dimensions, DROP CONSTRAINT area_draft_owner,
  DROP CONSTRAINT area_draft_active, DROP CONSTRAINT area_edit_drafts;
ALTER TABLE qtkd.area
  ADD CONSTRAINT area_required CHECK (btrim(area_code) <> '' AND btrim(area_name) <> '' AND btrim(area_type) <> '' AND position('/' IN area_code) = 0),
  ADD CONSTRAINT area_dimensions CHECK (area_m2 > 0 AND capacity > 0);

DROP INDEX qtkd.area_one_draft_per_owner;
DROP INDEX qtkd.area_area_code_key;
CREATE UNIQUE INDEX area_area_code_key ON qtkd.area (area_code);
DROP INDEX qtkd.area_code_ci;
CREATE UNIQUE INDEX area_code_ci ON qtkd.area (lower(btrim(area_code)));
DROP INDEX qtkd.area_sibling_name_ci;
CREATE UNIQUE INDEX area_sibling_name_ci ON qtkd.area (parent_area_id, lower(btrim(area_name))) NULLS NOT DISTINCT;

ALTER TABLE qtkd.area DROP COLUMN is_draft, DROP COLUMN draft_owner_id, DROP COLUMN draft_saved_at, DROP COLUMN draft_address,
  DROP COLUMN edit_drafts;

-- 5. Customers get back their original rules.
DROP TRIGGER customer_completed_contact ON qtkd.customer;
DROP TRIGGER contract_customer_saved ON qtkd.contract;
DROP FUNCTION qtkd.guard_contract_customer_saved();

CREATE OR REPLACE FUNCTION qtkd.seed_named_customer_contact() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
BEGIN
    IF nullif(btrim(NEW.contact_name),'') IS NOT NULL THEN
        INSERT INTO qtkd.customer_contact(customer_id,full_name,title,work_role,email,phone,is_primary)
        VALUES (NEW.customer_id,btrim(NEW.contact_name),coalesce(NEW.contact_title,''),'',coalesce(NEW.email,''),coalesce(NEW.phone,''),true);
    END IF;
    RETURN NEW;
END;
$$;

CREATE OR REPLACE FUNCTION qtkd.guard_customer() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE decision_columns text[] := ARRAY['version', 'status_decision_id', 'status_decision_type', 'status_reason', 'status_basis',
  'status_follow_up_plan', 'status_confirmed_by', 'status_decided_at', 'status_review_metadata'];
BEGIN
    IF NEW.customer_id IS DISTINCT FROM OLD.customer_id OR NEW.customer_code IS DISTINCT FROM OLD.customer_code THEN
        RAISE EXCEPTION 'Immutable customer identity' USING ERRCODE = '23514';
    END IF;
    IF NEW.tax_code IS DISTINCT FROM OLD.tax_code AND NOT EXISTS (
        SELECT 1 FROM qtkd.audit_log a
        JOIN qtkd.user_account u ON u.user_account_id = a.actor_id AND u.status = 'Active'
        JOIN qtkd.user_account owner ON owner.user_account_id = OLD.account_manager_id AND owner.department_id = u.department_id
        JOIN qtkd.department d ON d.department_id = u.department_id AND d.code = 'KD'
        JOIN qtkd.role_permission g ON g.role = u.role AND g.permission_code = 'customers.change-tax'
        WHERE a.entity_type='Customer' AND a.entity_id=OLD.customer_id AND a.action='CUSTOMER_TAX_CHANGED'
          AND a.xmin = pg_current_xact_id()::xid
          AND (u.user_account_id = OLD.account_manager_id OR u.role = 'SalesManager')
          AND a.value_before->>'taxCode'=OLD.tax_code AND a.value_after->>'taxCode'=NEW.tax_code
          AND (a.value_before->>'version')::integer = OLD.version
          AND nullif(btrim(a.value_after->>'basis'),'') IS NOT NULL AND nullif(btrim(a.note),'') IS NOT NULL
    ) THEN
        RAISE EXCEPTION 'Tax change requires an authorized audit in the same transaction' USING ERRCODE = '23514';
    END IF;
    NEW.version := OLD.version + CASE WHEN (to_jsonb(NEW)-decision_columns) IS DISTINCT FROM (to_jsonb(OLD)-decision_columns) THEN 1 ELSE 0 END;
    RETURN NEW;
END;
$$;

ALTER TABLE qtkd.customer DROP CONSTRAINT customer_required, DROP CONSTRAINT customer_draft_active, DROP CONSTRAINT customer_edit_drafts;
ALTER TABLE qtkd.customer
  ADD CONSTRAINT customer_required CHECK (btrim(customer_name) <> '' AND btrim(address) <> '' AND btrim(legal_representative) <> '');

DROP INDEX qtkd.customer_tax_code_key;
CREATE UNIQUE INDEX customer_tax_code_key ON qtkd.customer (tax_code);

ALTER TABLE qtkd.customer ALTER COLUMN tax_code SET NOT NULL, ALTER COLUMN address SET NOT NULL,
  ALTER COLUMN legal_representative SET NOT NULL;
ALTER TABLE qtkd.customer DROP COLUMN is_draft, DROP COLUMN edit_drafts;

-- 6. Price lists get back their original rules; a new version always has its reason.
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
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;

ALTER TABLE qtkd.price_list ALTER COLUMN effective_from SET NOT NULL, ALTER COLUMN effective_to SET NOT NULL;
ALTER TABLE qtkd.price_list_line ALTER COLUMN unit_price SET NOT NULL, ALTER COLUMN unit SET NOT NULL;
ALTER TABLE qtkd.price_list DROP CONSTRAINT price_list_revision_reason;
ALTER TABLE qtkd.price_list ADD CONSTRAINT price_list_revision_reason
  CHECK (parent_price_list_id IS NULL OR adjustment_reason IS NOT NULL);
