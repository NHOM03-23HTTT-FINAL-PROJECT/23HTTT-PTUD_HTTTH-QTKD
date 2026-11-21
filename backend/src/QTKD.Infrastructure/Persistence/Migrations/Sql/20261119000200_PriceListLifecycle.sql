-- SYS-PRC-01..13: price list lifecycle modelled on the contract (same column names and guards), shared mail outbox,
-- customer confirmation. Additive except the documented renames (price_list.version -> version_no, signing_mail -> mail_outbox).
BEGIN;
SET LOCAL search_path = qtkd, pg_catalog;

CREATE SEQUENCE qtkd.price_list_code_seq;

------------------------------------------------------------------------------------------------------------------
-- price_list: same names as contract (price_list_code, owner_id, version, created_at, updated_at, cancelled_*)
------------------------------------------------------------------------------------------------------------------
ALTER TABLE qtkd.price_list RENAME COLUMN version TO version_no;   -- number of the version in its chain (1, 2, ...)
DROP INDEX qtkd.price_list_contract_id_version_key;
ALTER TABLE qtkd.price_list DROP CONSTRAINT price_version_positive;
ALTER TABLE qtkd.price_list
  ADD COLUMN version integer NOT NULL DEFAULT 1,                  -- content version, like contract.version
  ADD COLUMN price_list_code varchar(50) NOT NULL DEFAULT ('BG-'::text || lpad((nextval('qtkd.price_list_code_seq'::regclass))::text, 6, '0'::text)),
  ADD COLUMN owner_id uuid,
  ADD COLUMN created_at timestamptz(6) NOT NULL DEFAULT CURRENT_TIMESTAMP,
  ADD COLUMN updated_at timestamptz(6) NOT NULL DEFAULT CURRENT_TIMESTAMP,
  ADD COLUMN parent_price_list_id uuid,
  ADD COLUMN adjustment_reason text,
  ADD COLUMN appendix_contract_id uuid,
  ADD COLUMN cancelled_by uuid,
  ADD COLUMN cancelled_at timestamptz(6),
  ADD COLUMN cancellation_reason text,
  ADD COLUMN approved_at timestamptz(6),
  ADD COLUMN applied_at timestamptz(6),
  ADD COLUMN applied_from date,
  ADD COLUMN applied_to date;
UPDATE qtkd.price_list SET owner_id = created_by;
UPDATE qtkd.price_list SET approved_at = created_at WHERE status IN ('Approved', 'Effective');
UPDATE qtkd.price_list SET applied_at = created_at, applied_from = effective_from, applied_to = effective_to WHERE status = 'Effective';
ALTER TABLE qtkd.price_list ALTER COLUMN owner_id SET NOT NULL;

CREATE UNIQUE INDEX price_list_price_list_code_key ON qtkd.price_list (price_list_code);
CREATE INDEX price_list_owner_id_idx ON qtkd.price_list (owner_id);
CREATE INDEX price_list_parent_price_list_id_idx ON qtkd.price_list (parent_price_list_id);
CREATE INDEX price_list_appendix_contract_id_idx ON qtkd.price_list (appendix_contract_id);
CREATE INDEX price_list_cancelled_by_idx ON qtkd.price_list (cancelled_by);
-- A parent has at most one live child; a cancelled child frees the slot (SYS-PRC-05 A1.1).
CREATE UNIQUE INDEX price_list_parent_price_list_id_key ON qtkd.price_list (parent_price_list_id)
  WHERE parent_price_list_id IS NOT NULL AND status <> 'Cancelled';
ALTER TABLE qtkd.price_list
  ADD CONSTRAINT price_list_owner_id_fkey FOREIGN KEY (owner_id) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  ADD CONSTRAINT price_list_parent_price_list_id_fkey FOREIGN KEY (parent_price_list_id) REFERENCES qtkd.price_list (price_list_id) ON DELETE RESTRICT,
  ADD CONSTRAINT price_list_appendix_contract_id_fkey FOREIGN KEY (appendix_contract_id) REFERENCES qtkd.contract (contract_id) ON DELETE RESTRICT,
  ADD CONSTRAINT price_list_cancelled_by_fkey FOREIGN KEY (cancelled_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT;
ALTER TABLE qtkd.price_list
  ADD CONSTRAINT price_list_version_positive CHECK (version > 0 AND version_no > 0),
  ADD CONSTRAINT price_list_chain CHECK ((parent_price_list_id IS NULL) = (version_no = 1) AND parent_price_list_id IS DISTINCT FROM price_list_id),
  ADD CONSTRAINT price_list_adjustment_reason CHECK (adjustment_reason IS NULL OR btrim(adjustment_reason) <> ''),
  ADD CONSTRAINT price_list_approved CHECK (status NOT IN ('Approved', 'Effective', 'Superseded') OR approved_at IS NOT NULL),
  ADD CONSTRAINT price_list_cancelled CHECK (
    (status = 'Cancelled' AND cancelled_by IS NOT NULL AND cancelled_at IS NOT NULL AND nullif(btrim(cancellation_reason), '') IS NOT NULL) OR
    (status <> 'Cancelled' AND cancelled_by IS NULL AND cancelled_at IS NULL AND cancellation_reason IS NULL)),
  ADD CONSTRAINT price_list_applied CHECK (
    (applied_from IS NULL) = (applied_to IS NULL) AND (applied_to IS NULL OR applied_to >= applied_from)
    AND (status NOT IN ('Effective', 'Superseded') OR (applied_from IS NOT NULL AND applied_at IS NOT NULL))
    AND (status IN ('Effective', 'Superseded', 'Expired') OR (applied_from IS NULL AND applied_at IS NULL)));

------------------------------------------------------------------------------------------------------------------
-- price_list_line: service/area must belong to the contract; one price per (list, service, area)
------------------------------------------------------------------------------------------------------------------
ALTER TABLE qtkd.price_list_line
  ALTER COLUMN area_id DROP NOT NULL,
  ADD COLUMN contract_item_id uuid,
  ADD COLUMN contract_id uuid,
  ADD COLUMN tax_rate numeric(5,2) NOT NULL DEFAULT 0.0,
  ADD COLUMN is_open boolean NOT NULL DEFAULT true,
  ADD COLUMN applied_from date,
  ADD COLUMN applied_to date;
UPDATE qtkd.price_list_line l SET contract_id = p.contract_id,
  is_open = p.status IN ('Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected'),
  applied_from = p.applied_from, applied_to = p.applied_to
FROM qtkd.price_list p WHERE p.price_list_id = l.price_list_id;
UPDATE qtkd.price_list_line l SET contract_item_id = ci.contract_item_id
FROM qtkd.contract_item ci WHERE ci.contract_id = l.contract_id AND ci.service_id = l.service_id AND ci.area_id IS NOT DISTINCT FROM l.area_id;
ALTER TABLE qtkd.price_list_line ALTER COLUMN contract_item_id SET NOT NULL, ALTER COLUMN contract_id SET NOT NULL;
DROP INDEX qtkd.price_list_line_price_list_id_service_id_area_id_key;
CREATE UNIQUE INDEX price_list_line_price_list_id_service_id_area_id_key ON qtkd.price_list_line (price_list_id, service_id, area_id) NULLS NOT DISTINCT;
CREATE INDEX price_list_line_contract_item_id_idx ON qtkd.price_list_line (contract_item_id);
CREATE INDEX price_list_line_contract_id_idx ON qtkd.price_list_line (contract_id);
-- Only one unapproved price list per (contract, service, area): SYS-PRC-01 A1.
CREATE UNIQUE INDEX price_list_line_open_key ON qtkd.price_list_line (contract_id, service_id, area_id) NULLS NOT DISTINCT WHERE is_open;
ALTER TABLE qtkd.price_list_line
  ADD CONSTRAINT price_list_line_contract_item_id_fkey FOREIGN KEY (contract_item_id) REFERENCES qtkd.contract_item (contract_item_id) ON DELETE RESTRICT,
  ADD CONSTRAINT price_list_line_contract_id_fkey FOREIGN KEY (contract_id) REFERENCES qtkd.contract (contract_id) ON DELETE RESTRICT,
  ADD CONSTRAINT price_list_line_tax_rate CHECK (tax_rate >= 0 AND tax_rate <= 100),
  ADD CONSTRAINT price_list_line_applied CHECK ((applied_from IS NULL) = (applied_to IS NULL) AND (applied_to IS NULL OR applied_to >= applied_from));

------------------------------------------------------------------------------------------------------------------
-- Approval: price list is a third kind of approved record; same assignment mechanism as contracts (SYS-CTR-10)
------------------------------------------------------------------------------------------------------------------
ALTER TABLE qtkd.approval_round
  ADD COLUMN price_list_id uuid,
  ADD COLUMN end_reason varchar(40);
CREATE UNIQUE INDEX approval_round_price_list_id_round_no_key ON qtkd.approval_round (price_list_id, round_no);
CREATE INDEX approval_round_price_list_id_idx ON qtkd.approval_round (price_list_id);
CREATE UNIQUE INDEX round_one_running_price_list ON qtkd.approval_round (price_list_id) WHERE result = 'Running' AND price_list_id IS NOT NULL;
ALTER TABLE qtkd.approval_round
  ADD CONSTRAINT approval_round_price_list_id_fkey FOREIGN KEY (price_list_id) REFERENCES qtkd.price_list (price_list_id) ON DELETE RESTRICT,
  DROP CONSTRAINT round_one_target,
  ADD CONSTRAINT round_one_target CHECK (
    (record_type = 'Contract' AND contract_id IS NOT NULL AND payment_statement_id IS NULL AND price_list_id IS NULL) OR
    (record_type = 'PaymentStatement' AND payment_statement_id IS NOT NULL AND contract_id IS NULL AND price_list_id IS NULL) OR
    (record_type = 'PriceList' AND price_list_id IS NOT NULL AND contract_id IS NULL AND payment_statement_id IS NULL)),
  ADD CONSTRAINT approval_round_end_reason CHECK (end_reason IS NULL OR (result <> 'Running' AND btrim(end_reason) <> ''));
ALTER TABLE qtkd.approval_step ADD COLUMN assigned_by uuid;
CREATE INDEX approval_step_assigned_by_idx ON qtkd.approval_step (assigned_by);
ALTER TABLE qtkd.approval_step
  ADD CONSTRAINT approval_step_assigned_by_fkey FOREIGN KEY (assigned_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  ADD CONSTRAINT approval_step_assigned_by_assignee CHECK (assigned_by IS NULL OR assignee_id IS NOT NULL);

-- Only end_reason joins result/ended_at as the columns that may change on a running round.
CREATE OR REPLACE FUNCTION qtkd.guard_approval_history()
 RETURNS trigger
 LANGUAGE plpgsql
 SET search_path TO 'pg_catalog', 'qtkd'
AS $function$
BEGIN
  IF TG_OP = 'DELETE' THEN RAISE EXCEPTION 'Approval history cannot be deleted' USING ERRCODE = '23514'; END IF;
  IF TG_TABLE_NAME = 'approval_round' THEN
    IF (to_jsonb(NEW) - ARRAY['result','ended_at','end_reason']) IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['result','ended_at','end_reason']) OR OLD.result <> 'Running' THEN
      RAISE EXCEPTION 'Approval source, snapshot and completed history are immutable' USING ERRCODE = '23514';
    END IF;
    IF NEW.result = 'Completed' AND (NOT EXISTS (SELECT 1 FROM qtkd.approval_step WHERE approval_round_id = NEW.approval_round_id) OR
      EXISTS (SELECT 1 FROM qtkd.approval_step WHERE approval_round_id = NEW.approval_round_id AND (step_status <> 'Completed' OR decision IS DISTINCT FROM 'Approve'))) THEN
      RAISE EXCEPTION 'Cannot complete approval before all steps approve' USING ERRCODE = '23514';
    END IF;
  ELSE
    IF OLD.decision IS NOT NULL OR NEW.approval_round_id <> OLD.approval_round_id OR NEW.step_order <> OLD.step_order OR
      (NEW.assignee_id IS DISTINCT FROM OLD.assignee_id AND NOT (
        OLD.assignee_id IS NULL AND NEW.assignee_id IS NOT NULL AND OLD.step_status = 'NotStarted'
        AND NEW.step_status = 'Pending'
      )) THEN
      RAISE EXCEPTION 'Decision, assignment and order are immutable' USING ERRCODE = '23514';
    END IF;
    PERFORM 1 FROM qtkd.approval_round WHERE approval_round_id=NEW.approval_round_id AND result='Running' FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'Approval round is closed' USING ERRCODE = '23514'; END IF;
    IF NEW.step_status IN ('Pending','Reviewing','Completed') AND EXISTS (
      SELECT 1 FROM qtkd.approval_step WHERE approval_round_id=NEW.approval_round_id AND step_order<NEW.step_order
        AND (step_status<>'Completed' OR decision IS DISTINCT FROM 'Approve')) THEN
      RAISE EXCEPTION 'Cannot skip approval steps' USING ERRCODE = '23514';
    END IF;
  END IF;
  RETURN NEW;
END;
$function$;

------------------------------------------------------------------------------------------------------------------
-- Shared mail outbox: signing_mail becomes mail_outbox (contract signing, price list sends, later cancellation notices)
------------------------------------------------------------------------------------------------------------------
ALTER TABLE qtkd.signing_mail RENAME TO mail_outbox;
ALTER TABLE qtkd.mail_outbox RENAME COLUMN signing_mail_id TO mail_outbox_id;
ALTER TABLE qtkd.mail_outbox RENAME CONSTRAINT signing_mail_pkey TO mail_outbox_pkey;
ALTER TABLE qtkd.mail_outbox RENAME CONSTRAINT signing_mail_signing_session_id_fkey TO mail_outbox_signing_session_id_fkey;
ALTER INDEX qtkd.signing_mail_state_next_attempt_at_idx RENAME TO mail_outbox_state_next_attempt_at_idx;
DROP INDEX qtkd.signing_mail_signing_session_id_party_key;
ALTER TABLE qtkd.mail_outbox DROP CONSTRAINT signing_mail_party, DROP CONSTRAINT signing_mail_state, DROP CONSTRAINT signing_mail_attempts;

ALTER TABLE qtkd.mail_outbox
  ALTER COLUMN signing_session_id DROP NOT NULL,
  ADD COLUMN record_type qtkd.document_record_type NOT NULL DEFAULT 'Contract',
  ADD COLUMN contract_id uuid,
  ADD COLUMN payment_statement_id uuid,
  ADD COLUMN price_list_id uuid,
  ADD COLUMN purpose varchar(40) NOT NULL DEFAULT 'SigningInvitation',
  ADD COLUMN channel varchar(20) NOT NULL DEFAULT 'Email',
  ADD COLUMN source_id uuid,
  ADD COLUMN content_version integer,
  ADD COLUMN subject varchar(200),
  ADD COLUMN payload jsonb,
  ADD COLUMN created_by uuid,
  ADD COLUMN created_at timestamptz(6) NOT NULL DEFAULT CURRENT_TIMESTAMP;
UPDATE qtkd.mail_outbox m SET record_type = s.record_type, contract_id = s.contract_id, payment_statement_id = s.payment_statement_id,
  source_id = s.signing_session_id, created_by = s.sent_by, created_at = s.sent_at
FROM qtkd.signing_session s WHERE s.signing_session_id = m.signing_session_id;
ALTER TABLE qtkd.mail_outbox ALTER COLUMN record_type DROP DEFAULT, ALTER COLUMN purpose DROP DEFAULT;

CREATE INDEX mail_outbox_signing_session_id_idx ON qtkd.mail_outbox (signing_session_id);
CREATE INDEX mail_outbox_contract_id_idx ON qtkd.mail_outbox (contract_id);
CREATE INDEX mail_outbox_payment_statement_id_idx ON qtkd.mail_outbox (payment_statement_id);
CREATE INDEX mail_outbox_price_list_id_idx ON qtkd.mail_outbox (price_list_id);
CREATE INDEX mail_outbox_created_by_idx ON qtkd.mail_outbox (created_by);
-- One mail per party of a signing session (unchanged rule, now partial because other purposes have no session).
CREATE UNIQUE INDEX mail_outbox_signing_session_id_party_key ON qtkd.mail_outbox (signing_session_id, party) WHERE signing_session_id IS NOT NULL;
-- The official send is complete when each party has one successful log for that content version (SYS-PRC-03/04).
CREATE UNIQUE INDEX mail_outbox_price_list_official_key ON qtkd.mail_outbox (price_list_id, content_version, party)
  WHERE purpose = 'PriceListOfficial' AND state = 'Sent';
ALTER TABLE qtkd.mail_outbox
  ADD CONSTRAINT mail_outbox_contract_id_fkey FOREIGN KEY (contract_id) REFERENCES qtkd.contract (contract_id) ON DELETE RESTRICT,
  ADD CONSTRAINT mail_outbox_payment_statement_id_fkey FOREIGN KEY (payment_statement_id) REFERENCES qtkd.payment_statement (payment_statement_id) ON DELETE RESTRICT,
  ADD CONSTRAINT mail_outbox_price_list_id_fkey FOREIGN KEY (price_list_id) REFERENCES qtkd.price_list (price_list_id) ON DELETE RESTRICT,
  ADD CONSTRAINT mail_outbox_created_by_fkey FOREIGN KEY (created_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  ADD CONSTRAINT mail_outbox_party CHECK (party IN ('customer', 'company', 'accounting')),
  ADD CONSTRAINT mail_outbox_state CHECK (state IN ('Pending', 'Blocked', 'Sent', 'Failed', 'Cancelled')),
  ADD CONSTRAINT mail_outbox_attempts CHECK (attempts >= 0),
  ADD CONSTRAINT mail_outbox_one_target CHECK (
    (record_type = 'Contract' AND contract_id IS NOT NULL AND payment_statement_id IS NULL AND price_list_id IS NULL) OR
    (record_type = 'PaymentStatement' AND payment_statement_id IS NOT NULL AND contract_id IS NULL AND price_list_id IS NULL) OR
    (record_type = 'PriceList' AND price_list_id IS NOT NULL AND contract_id IS NULL AND payment_statement_id IS NULL)),
  ADD CONSTRAINT mail_outbox_purpose CHECK (btrim(purpose) <> ''),
  ADD CONSTRAINT mail_outbox_channel CHECK (channel IN ('Email', 'ExportFile', 'Internal') AND (channel = 'Email' OR state IN ('Sent', 'Cancelled'))),
  ADD CONSTRAINT mail_outbox_signing_purpose CHECK ((purpose = 'SigningInvitation') = (signing_session_id IS NOT NULL)),
  ADD CONSTRAINT mail_outbox_content_version CHECK (content_version IS NULL OR content_version > 0),
  ADD CONSTRAINT mail_outbox_price_list_version CHECK (record_type <> 'PriceList' OR content_version IS NOT NULL);

------------------------------------------------------------------------------------------------------------------
-- Customer confirmation of a draft price list (SYS-PRC-02); append-only
------------------------------------------------------------------------------------------------------------------
CREATE TABLE qtkd.price_list_customer_response (
  price_list_customer_response_id uuid NOT NULL DEFAULT gen_random_uuid(),
  price_list_id uuid NOT NULL,
  mail_outbox_id uuid,
  version integer NOT NULL,
  result qtkd.customer_result NOT NULL,
  document_name varchar(255) NOT NULL,
  document_path text NOT NULL,
  document_content_type varchar(200) NOT NULL,
  document_size bigint NOT NULL,
  snapshot jsonb NOT NULL,
  recorded_by uuid NOT NULL,
  recorded_at timestamptz(6) NOT NULL DEFAULT CURRENT_TIMESTAMP,
  CONSTRAINT price_list_customer_response_pkey PRIMARY KEY (price_list_customer_response_id),
  CONSTRAINT price_list_customer_response_price_list_id_fkey FOREIGN KEY (price_list_id) REFERENCES qtkd.price_list (price_list_id) ON DELETE RESTRICT,
  CONSTRAINT price_list_customer_response_mail_outbox_id_fkey FOREIGN KEY (mail_outbox_id) REFERENCES qtkd.mail_outbox (mail_outbox_id) ON DELETE RESTRICT,
  CONSTRAINT price_list_customer_response_recorded_by_fkey FOREIGN KEY (recorded_by) REFERENCES qtkd.user_account (user_account_id) ON DELETE RESTRICT,
  CONSTRAINT price_list_customer_response_version CHECK (version > 0),
  CONSTRAINT price_list_customer_response_document CHECK (btrim(document_name) <> '' AND btrim(document_path) <> '' AND document_size > 0 AND document_size <= 20971520),
  CONSTRAINT price_list_customer_response_snapshot CHECK (jsonb_typeof(snapshot) = 'object')
);
CREATE INDEX price_list_customer_response_price_list_id_recorded_at_idx ON qtkd.price_list_customer_response (price_list_id, recorded_at);
CREATE INDEX price_list_customer_response_mail_outbox_id_idx ON qtkd.price_list_customer_response (mail_outbox_id);
CREATE INDEX price_list_customer_response_recorded_by_idx ON qtkd.price_list_customer_response (recorded_by);
CREATE TRIGGER price_list_customer_response_append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON qtkd.price_list_customer_response
  FOR EACH STATEMENT EXECUTE FUNCTION qtkd.reject_history_mutation();

------------------------------------------------------------------------------------------------------------------
-- Guards: price list content/transitions (mirrors guard_contract_content), lines, applied-period overlap
------------------------------------------------------------------------------------------------------------------
CREATE FUNCTION qtkd.guard_price_list_content() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE changed boolean;
BEGIN
  IF NEW.owner_id <> OLD.owner_id OR NEW.created_by <> OLD.created_by OR NEW.price_list_code <> OLD.price_list_code
     OR NEW.contract_id <> OLD.contract_id OR NEW.version_no <> OLD.version_no
     OR NEW.parent_price_list_id IS DISTINCT FROM OLD.parent_price_list_id THEN
    RAISE EXCEPTION 'Price list identity, owner and version chain are immutable' USING ERRCODE = '23514';
  END IF;
  changed := (to_jsonb(NEW) - ARRAY['status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason'])
    IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason']);
  IF OLD.status IN ('Cancelled', 'Superseded', 'Expired') AND NEW IS DISTINCT FROM OLD THEN
    RAISE EXCEPTION 'Ended price list is read-only' USING ERRCODE = '23514';
  END IF;
  IF changed AND OLD.status NOT IN ('Draft', 'RevisionRequested') THEN
    RAISE EXCEPTION 'Price list content can only change in Draft or RevisionRequested' USING ERRCODE = '23514';
  END IF;
  IF NEW.status <> OLD.status AND NOT (
    (OLD.status = 'Draft' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Submitted' AND NEW.status IN ('UnderReview', 'Draft')) OR
    (OLD.status = 'UnderReview' AND NEW.status IN ('Approved', 'RevisionRequested', 'Rejected')) OR
    (OLD.status = 'RevisionRequested' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Rejected' AND NEW.status = 'Draft') OR
    (OLD.status = 'Approved' AND NEW.status IN ('Effective', 'Expired')) OR
    (OLD.status = 'Effective' AND NEW.status IN ('Superseded', 'Expired'))) THEN
    RAISE EXCEPTION 'Invalid price list status transition % -> %', OLD.status, NEW.status USING ERRCODE = '23514';
  END IF;
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;
CREATE TRIGGER price_list_content BEFORE UPDATE ON qtkd.price_list
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_price_list_content();

-- Header status/applied period are mirrored onto the lines that carry the partial unique and overlap rules.
CREATE FUNCTION qtkd.sync_price_list_lines() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
BEGIN
  UPDATE qtkd.price_list_line SET
    is_open = NEW.status IN ('Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected'),
    applied_from = CASE WHEN NEW.status IN ('Effective', 'Superseded', 'Expired') THEN NEW.applied_from END,
    applied_to = CASE WHEN NEW.status IN ('Effective', 'Superseded', 'Expired') THEN NEW.applied_to END
  WHERE price_list_id = NEW.price_list_id;
  RETURN NEW;
END;
$$;
CREATE TRIGGER price_list_sync_lines AFTER UPDATE OF status, applied_from, applied_to ON qtkd.price_list
  FOR EACH ROW EXECUTE FUNCTION qtkd.sync_price_list_lines();

CREATE FUNCTION qtkd.guard_price_list_line() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE p qtkd.price_list; ci qtkd.contract_item;
BEGIN
  SELECT * INTO p FROM qtkd.price_list WHERE price_list_id = CASE WHEN TG_OP = 'DELETE' THEN OLD.price_list_id ELSE NEW.price_list_id END FOR SHARE;
  IF TG_OP = 'UPDATE' AND (to_jsonb(NEW) - ARRAY['is_open', 'applied_from', 'applied_to'])
     IS NOT DISTINCT FROM (to_jsonb(OLD) - ARRAY['is_open', 'applied_from', 'applied_to']) THEN
    RETURN NEW; -- synchronized columns only
  END IF;
  -- Lines of an already-decided list are frozen. Only the demo seed/import sets qtkd.history_import (SET LOCAL) to load history.
  IF p.status NOT IN ('Draft', 'RevisionRequested')
     AND NOT (TG_OP = 'INSERT' AND coalesce(current_setting('qtkd.history_import', true), '') = 'on') THEN
    RAISE EXCEPTION 'Price lines can only change while the price list is Draft or RevisionRequested' USING ERRCODE = '23514';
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
CREATE TRIGGER price_line_1_guard BEFORE INSERT OR UPDATE OR DELETE ON qtkd.price_list_line
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_price_list_line();

-- No two Effective/Superseded/Expired price lines may overlap for one contract + service + area (SYS-PRC-04).
-- Serialized per contract; callers update the replaced version (shorter applied_to) before activating the new one.
CREATE FUNCTION qtkd.guard_price_line_overlap() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
BEGIN
  IF NEW.applied_from IS NULL THEN RETURN NEW; END IF;
  PERFORM pg_advisory_xact_lock(hashtextextended('price-applied:' || NEW.contract_id::text, 0));
  IF EXISTS (SELECT 1 FROM qtkd.price_list_line l
    WHERE l.price_list_line_id <> NEW.price_list_line_id AND l.contract_id = NEW.contract_id AND l.service_id = NEW.service_id
      AND l.area_id IS NOT DISTINCT FROM NEW.area_id AND l.applied_from IS NOT NULL
      AND daterange(l.applied_from, l.applied_to, '[]') && daterange(NEW.applied_from, NEW.applied_to, '[]')) THEN
    RAISE EXCEPTION 'Applied price period overlaps another price list for the same service and area' USING ERRCODE = '23P01';
  END IF;
  RETURN NEW;
END;
$$;
CREATE TRIGGER price_line_2_overlap BEFORE INSERT OR UPDATE OF applied_from, applied_to ON qtkd.price_list_line
  FOR EACH ROW EXECUTE FUNCTION qtkd.guard_price_line_overlap();

------------------------------------------------------------------------------------------------------------------
-- Access: permissions, RLS and revokes for new objects
------------------------------------------------------------------------------------------------------------------
INSERT INTO qtkd.permission (permission_code, name) VALUES ('prices.view', 'prices.view'), ('prices.create', 'prices.create') ON CONFLICT DO NOTHING;
WITH grants(role, permission_code) AS (
  SELECT 'SalesStaff', unnest(ARRAY['prices.view', 'prices.create']) UNION ALL
  SELECT 'SalesManager', 'prices.view' UNION ALL
  SELECT 'BoardMember', 'prices.view' UNION ALL
  SELECT 'BoardChair', 'prices.view' UNION ALL
  SELECT 'Accountant', 'prices.view'
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role, permission_code FROM grants ON CONFLICT DO NOTHING;

REVOKE ALL ON FUNCTION qtkd.guard_price_list_content(), qtkd.sync_price_list_lines(), qtkd.guard_price_list_line(),
  qtkd.guard_price_line_overlap() FROM PUBLIC;
ALTER TABLE qtkd.price_list_customer_response ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON TABLE qtkd.price_list_customer_response FROM PUBLIC;
DO $$
DECLARE role_name text;
BEGIN
  FOREACH role_name IN ARRAY ARRAY['anon', 'authenticated'] LOOP
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = role_name) THEN
      EXECUTE format('REVOKE ALL ON TABLE qtkd.price_list_customer_response FROM %I', role_name);
      EXECUTE format('REVOKE ALL ON FUNCTION qtkd.guard_price_list_content(), qtkd.sync_price_list_lines(), qtkd.guard_price_list_line(), qtkd.guard_price_line_overlap() FROM %I', role_name);
    END IF;
  END LOOP;
END;
$$;
COMMIT;
