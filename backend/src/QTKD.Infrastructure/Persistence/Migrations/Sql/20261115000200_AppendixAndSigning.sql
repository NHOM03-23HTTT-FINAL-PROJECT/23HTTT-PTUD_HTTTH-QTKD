BEGIN;
CREATE TABLE qtkd.contract_appendix_detail (
 contract_id uuid NOT NULL CONSTRAINT "PK_contract_appendix_detail" PRIMARY KEY,
 created_by uuid NOT NULL,
 adjustment_types jsonb NOT NULL,
 effective_from date NOT NULL,
 applicable_until date,
 original_end_date date,
 new_contract_end_date date,
 service_changes jsonb NOT NULL,
 terms_before text, terms_after text, other_name text, other_before text, other_after text,
 reason text NOT NULL,
 CONSTRAINT "FK_contract_appendix_detail_contract_contract_id" FOREIGN KEY(contract_id) REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
 CONSTRAINT "FK_contract_appendix_detail_user_account_created_by" FOREIGN KEY(created_by) REFERENCES qtkd.user_account(user_id) ON DELETE RESTRICT,
 CONSTRAINT appendix_dates CHECK(applicable_until IS NULL OR applicable_until >= effective_from),
 CONSTRAINT appendix_extension CHECK((original_end_date IS NULL) = (new_contract_end_date IS NULL)
   AND (new_contract_end_date IS NULL OR new_contract_end_date > original_end_date)),
 CONSTRAINT appendix_reason CHECK(btrim(reason) <> ''),
 CONSTRAINT appendix_arrays CHECK(jsonb_typeof(adjustment_types)='array' AND jsonb_array_length(adjustment_types)>0 AND jsonb_typeof(service_changes)='array')
);
CREATE TABLE qtkd.signing_evidence (
 signing_session_id uuid NOT NULL CONSTRAINT "PK_signing_evidence" PRIMARY KEY,
 document_version integer NOT NULL,
 request_fingerprint varchar(64) NOT NULL,
 snapshot jsonb NOT NULL,
 customer_token_hash varchar(64) NOT NULL,
 company_token_hash varchar(64) NOT NULL,
 company_signer_name varchar(200) NOT NULL,
 company_signer_email varchar(254) NOT NULL,
 customer_canvas text, company_canvas text,
 expires_at timestamptz NOT NULL, created_at timestamptz NOT NULL,
 CONSTRAINT "FK_signing_evidence_signing_session_signing_session_id" FOREIGN KEY(signing_session_id) REFERENCES qtkd.signing_session(signing_session_id) ON DELETE RESTRICT,
 CONSTRAINT signing_evidence_version CHECK(document_version>0),
 CONSTRAINT signing_evidence_order CHECK(company_canvas IS NULL OR customer_canvas IS NOT NULL),
 CONSTRAINT signing_evidence_dates CHECK(expires_at > created_at)
);
CREATE UNIQUE INDEX "IX_signing_evidence_customer_token_hash" ON qtkd.signing_evidence(customer_token_hash);
CREATE UNIQUE INDEX "IX_signing_evidence_company_token_hash" ON qtkd.signing_evidence(company_token_hash);
CREATE TABLE qtkd.signing_mail (
 id uuid NOT NULL CONSTRAINT "PK_signing_mail" PRIMARY KEY,
 signing_session_id uuid NOT NULL,
 party varchar(20) NOT NULL, recipient varchar(254) NOT NULL, body text NOT NULL,
 state varchar(20) NOT NULL, attempts integer NOT NULL, next_attempt_at timestamptz NOT NULL, sent_at timestamptz,
 CONSTRAINT "FK_signing_mail_signing_session_signing_session_id" FOREIGN KEY(signing_session_id) REFERENCES qtkd.signing_session(signing_session_id) ON DELETE RESTRICT,
 CONSTRAINT signing_mail_party CHECK(party IN ('customer','company')),
 CONSTRAINT signing_mail_state CHECK(state IN ('Pending','Blocked','Sent','Failed','Cancelled')),
 CONSTRAINT signing_mail_attempts CHECK(attempts >= 0)
);
CREATE UNIQUE INDEX "IX_signing_mail_signing_session_id_party" ON qtkd.signing_mail(signing_session_id,party);
CREATE INDEX "IX_signing_mail_state_next_attempt_at" ON qtkd.signing_mail(state,next_attempt_at);
DROP INDEX qtkd.signing_one_contract;
CREATE UNIQUE INDEX signing_one_contract ON qtkd.signing_session(contract_id)
 WHERE status IN ('PendingSend','Signing') AND contract_id IS NOT NULL;

CREATE FUNCTION qtkd.guard_appendix_parent() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE p qtkd.contract;
BEGIN
 IF NEW.document_type='Appendix' THEN
  SELECT * INTO p FROM qtkd.contract WHERE contract_id=NEW.parent_contract_id FOR UPDATE;
  IF p.contract_id IS NULL OR p.document_type<>'Contract' OR p.customer_id<>NEW.customer_id THEN
   RAISE EXCEPTION 'Appendix must reference an original contract with the same customer' USING ERRCODE='23514';
  END IF;
 END IF;
 RETURN NEW;
END;
$$;
CREATE TRIGGER appendix_parent BEFORE INSERT OR UPDATE OF parent_contract_id,customer_id,document_type ON qtkd.contract
 FOR EACH ROW EXECUTE FUNCTION qtkd.guard_appendix_parent();

CREATE FUNCTION qtkd.guard_appendix_details() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE c qtkd.contract;
BEGIN
 SELECT * INTO c FROM qtkd.contract WHERE contract_id=NEW.contract_id FOR UPDATE;
 IF c.document_type<>'Appendix' OR c.status NOT IN ('Draft','RevisionRequested') THEN
  RAISE EXCEPTION 'Appendix details are editable only in Draft or RevisionRequested' USING ERRCODE='23514';
 END IF;
 IF TG_OP='UPDATE' AND (NEW.contract_id<>OLD.contract_id OR NEW.created_by<>OLD.created_by) THEN
  RAISE EXCEPTION 'Appendix identity and creator are immutable' USING ERRCODE='23514';
 END IF;
 RETURN NEW;
END;
$$;
CREATE TRIGGER appendix_details BEFORE INSERT OR UPDATE ON qtkd.contract_appendix_detail
 FOR EACH ROW EXECUTE FUNCTION qtkd.guard_appendix_details();

-- Expiration must remain possible while a legacy cancellation request is still awaiting a decision.
CREATE OR REPLACE FUNCTION qtkd.guard_contract_content() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE changed boolean;
BEGIN
 IF NEW.owner_id<>OLD.owner_id OR (OLD.owning_department_id IS NOT NULL AND NEW.owning_department_id IS DISTINCT FROM OLD.owning_department_id) THEN
  RAISE EXCEPTION 'Contract owner and department are immutable' USING ERRCODE='23514';
 END IF;
 changed := (to_jsonb(NEW)-ARRAY['status','version','updated_at','cancelled_by','cancelled_at','cancellation_reason'])
  IS DISTINCT FROM (to_jsonb(OLD)-ARRAY['status','version','updated_at','cancelled_by','cancelled_at','cancellation_reason']);
 IF OLD.status IN ('Cancelled','Expired') AND NEW IS DISTINCT FROM OLD THEN
  RAISE EXCEPTION 'Ended contract is read-only' USING ERRCODE='23514';
 END IF;
 IF changed AND OLD.status NOT IN ('Draft','RevisionRequested') THEN
  RAISE EXCEPTION 'Contract content can only change in Draft or RevisionRequested' USING ERRCODE='23514';
 END IF;
 IF (changed OR NEW.status<>OLD.status OR NEW.version<>OLD.version) AND
    NOT (NEW.status='Expired' AND NOT changed AND NEW.version=OLD.version) AND EXISTS(
  SELECT 1 FROM qtkd.contract_cancellation_request WHERE contract_id=OLD.contract_id AND status IN ('pending-sales','pending-board')) THEN
  RAISE EXCEPTION 'Cancellation request is pending' USING ERRCODE='23514';
 END IF;
 IF NEW.version NOT IN (OLD.version,OLD.version+1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE='23514'; END IF;
 NEW.version:=OLD.version+CASE WHEN changed OR NEW.version=OLD.version+1 THEN 1 ELSE 0 END;
 NEW.updated_at:=CURRENT_TIMESTAMP;
 RETURN NEW;
END;
$$;
REVOKE ALL ON FUNCTION qtkd.guard_appendix_parent(),qtkd.guard_appendix_details(),qtkd.guard_contract_content() FROM PUBLIC;
DO $$
DECLARE tab text; role_name text;
BEGIN
 FOREACH tab IN ARRAY ARRAY['contract_appendix_detail','signing_evidence','signing_mail'] LOOP
  EXECUTE format('ALTER TABLE qtkd.%I ENABLE ROW LEVEL SECURITY',tab);
  EXECUTE format('REVOKE ALL ON TABLE qtkd.%I FROM PUBLIC',tab);
  FOREACH role_name IN ARRAY ARRAY['anon','authenticated'] LOOP
   IF EXISTS(SELECT 1 FROM pg_roles WHERE rolname=role_name) THEN
    EXECUTE format('REVOKE ALL ON TABLE qtkd.%I FROM %I',tab,role_name);
   END IF;
  END LOOP;
 END LOOP;
END;
$$;
COMMIT;
