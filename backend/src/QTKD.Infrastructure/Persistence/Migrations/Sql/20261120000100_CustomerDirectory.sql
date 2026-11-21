CREATE TABLE qtkd.customer_contact (
    contact_id uuid CONSTRAINT "PK_customer_contact" PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id uuid NOT NULL CONSTRAINT "FK_customer_contact_customer_customer_id" REFERENCES qtkd.customer(customer_id) ON DELETE RESTRICT,
    full_name varchar(200) NOT NULL CHECK (btrim(full_name) <> ''),
    title varchar(150) NOT NULL, work_role varchar(150) NOT NULL,
    email varchar(254) NOT NULL, phone varchar(30) NOT NULL,
    is_primary boolean NOT NULL, removed_at timestamptz,
    CHECK (removed_at IS NULL OR NOT is_primary)
);
CREATE UNIQUE INDEX customer_contact_primary ON qtkd.customer_contact(customer_id) WHERE is_primary;
ALTER TABLE qtkd.customer_contact ENABLE ROW LEVEL SECURITY;

-- A named legacy contact represented the primary. A company channel alone identifies no person.
INSERT INTO qtkd.customer_contact (customer_id, full_name, title, work_role, email, phone, is_primary)
SELECT customer_id, btrim(contact_name), coalesce(contact_title,''), '', coalesce(email,''), coalesce(phone,''), true
FROM qtkd.customer WHERE nullif(btrim(contact_name),'') IS NOT NULL;
CREATE FUNCTION qtkd.seed_named_customer_contact() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
BEGIN
    IF nullif(btrim(NEW.contact_name),'') IS NOT NULL THEN
        INSERT INTO qtkd.customer_contact(customer_id,full_name,title,work_role,email,phone,is_primary)
        VALUES (NEW.customer_id,btrim(NEW.contact_name),coalesce(NEW.contact_title,''),'',coalesce(NEW.email,''),coalesce(NEW.phone,''),true);
    END IF;
    RETURN NEW;
END;
$$;
REVOKE ALL ON FUNCTION qtkd.seed_named_customer_contact() FROM PUBLIC;
CREATE TRIGGER customer_initial_contact AFTER INSERT ON qtkd.customer
FOR EACH ROW EXECUTE FUNCTION qtkd.seed_named_customer_contact();

-- Profile saves validate general and active-person channels. Removal is allowed to leave neither.
ALTER TABLE qtkd.customer DROP CONSTRAINT customer_contact;
INSERT INTO qtkd.permission(permission_code,name) VALUES ('customers.change-tax','Thay đổi mã số thuế khách hàng') ON CONFLICT (permission_code) DO NOTHING;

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
