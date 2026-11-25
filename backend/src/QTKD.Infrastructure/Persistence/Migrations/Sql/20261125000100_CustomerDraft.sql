-- Autosave: a customer being created is stored as a Draft row that may miss any field.
-- It cannot leave Draft until complete, and no other record may point at it.
-- Unsaved edits of an existing customer are kept per user in edit_drafts without changing the record.
ALTER TABLE qtkd.customer ADD COLUMN is_draft boolean NOT NULL DEFAULT false,
  ADD COLUMN edit_drafts jsonb NOT NULL DEFAULT '{}'::jsonb;

ALTER TABLE qtkd.customer ALTER COLUMN tax_code DROP NOT NULL, ALTER COLUMN address DROP NOT NULL,
  ALTER COLUMN legal_representative DROP NOT NULL;

ALTER TABLE qtkd.customer DROP CONSTRAINT customer_required;
ALTER TABLE qtkd.customer
  ADD CONSTRAINT customer_required CHECK (is_draft OR (btrim(customer_name) <> '' AND tax_code IS NOT NULL
    AND btrim(coalesce(address, '')) <> '' AND btrim(coalesce(legal_representative, '')) <> '')),
  ADD CONSTRAINT customer_draft_active CHECK (NOT is_draft OR status = 'Active'),
  ADD CONSTRAINT customer_edit_drafts CHECK (jsonb_typeof(edit_drafts) = 'object');

-- A draft may repeat a tax code; the check runs when it is completed.
DROP INDEX qtkd.customer_tax_code_key;
CREATE UNIQUE INDEX customer_tax_code_key ON qtkd.customer(tax_code) WHERE NOT is_draft;

CREATE OR REPLACE FUNCTION qtkd.guard_customer() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE decision_columns text[] := ARRAY['version', 'status_decision_id', 'status_decision_type', 'status_reason', 'status_basis',
  'status_follow_up_plan', 'status_confirmed_by', 'status_decided_at', 'status_review_metadata', 'edit_drafts'];
BEGIN
    IF NEW.customer_id IS DISTINCT FROM OLD.customer_id OR NEW.customer_code IS DISTINCT FROM OLD.customer_code THEN
        RAISE EXCEPTION 'Immutable customer identity' USING ERRCODE = '23514';
    END IF;
    IF NEW.is_draft AND NOT OLD.is_draft THEN
        RAISE EXCEPTION 'A saved customer cannot return to Draft' USING ERRCODE = '23514';
    END IF;
    IF NOT OLD.is_draft AND NEW.tax_code IS DISTINCT FROM OLD.tax_code AND NOT EXISTS (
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

-- The named contact becomes the primary person once, when the customer is saved for real.
CREATE OR REPLACE FUNCTION qtkd.seed_named_customer_contact() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
BEGIN
    IF NOT NEW.is_draft AND (TG_OP = 'INSERT' OR OLD.is_draft) AND nullif(btrim(NEW.contact_name),'') IS NOT NULL THEN
        INSERT INTO qtkd.customer_contact(customer_id,full_name,title,work_role,email,phone,is_primary)
        VALUES (NEW.customer_id,btrim(NEW.contact_name),coalesce(NEW.contact_title,''),'',coalesce(NEW.email,''),coalesce(NEW.phone,''),true);
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER customer_completed_contact AFTER UPDATE OF is_draft ON qtkd.customer
FOR EACH ROW EXECUTE FUNCTION qtkd.seed_named_customer_contact();

CREATE OR REPLACE FUNCTION qtkd.guard_contract_customer_saved() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM qtkd.customer WHERE customer_id = NEW.customer_id AND is_draft) THEN
        RAISE EXCEPTION 'A draft customer cannot be used on a contract' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
END;
$$;
REVOKE ALL ON FUNCTION qtkd.guard_contract_customer_saved() FROM PUBLIC;
CREATE TRIGGER contract_customer_saved BEFORE INSERT OR UPDATE OF customer_id ON qtkd.contract
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_contract_customer_saved();
