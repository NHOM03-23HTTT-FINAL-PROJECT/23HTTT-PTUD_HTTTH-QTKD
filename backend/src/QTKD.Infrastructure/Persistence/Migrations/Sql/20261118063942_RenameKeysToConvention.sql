-- Naming convention: surrogate keys are <table>_id and foreign keys to them use the same name;
-- constraints/indexes follow <table>_<columns>_{pkey,fkey,key,idx}. Renames keep data, CHECKs, partial indexes,
-- triggers and the existing ON UPDATE/ON DELETE actions (PostgreSQL rewrites them); only PL/pgSQL bodies that
-- name a renamed column are replaced below.

ALTER TABLE qtkd.approval_round RENAME COLUMN round_id TO approval_round_id;
ALTER TABLE qtkd.approval_round RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.approval_step RENAME COLUMN step_id TO approval_step_id;
ALTER TABLE qtkd.approval_step RENAME COLUMN round_id TO approval_round_id;
ALTER TABLE qtkd.area_assignment RENAME COLUMN assignment_id TO area_assignment_id;
ALTER TABLE qtkd.area_assignment RENAME COLUMN user_id TO user_account_id;
ALTER TABLE qtkd.attachment RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.audit_log RENAME COLUMN log_id TO audit_log_id;
ALTER TABLE qtkd.change_request RENAME COLUMN request_id TO change_request_id;
ALTER TABLE qtkd.change_request RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.contract_cancellation_request RENAME COLUMN request_id TO contract_cancellation_request_id;
ALTER TABLE qtkd.contract_delivery RENAME COLUMN delivery_id TO contract_delivery_id;
ALTER TABLE qtkd.contract_delivery RENAME COLUMN request_id TO contract_cancellation_request_id;
ALTER TABLE qtkd.contract_item RENAME COLUMN item_id TO contract_item_id;
ALTER TABLE qtkd.customer RENAME COLUMN customer_updated_at TO updated_at;
ALTER TABLE qtkd.customer_status_decision RENAME COLUMN decision_id TO customer_status_decision_id;
ALTER TABLE qtkd.login_session RENAME COLUMN session_id TO login_session_id;
ALTER TABLE qtkd.login_session RENAME COLUMN user_id TO user_account_id;
ALTER TABLE qtkd.password_otp RENAME COLUMN otp_id TO password_otp_id;
ALTER TABLE qtkd.password_otp RENAME COLUMN user_id TO user_account_id;
ALTER TABLE qtkd.payment_statement RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.payment_statement_line RENAME COLUMN line_id TO payment_statement_line_id;
ALTER TABLE qtkd.payment_statement_line RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.permission RENAME COLUMN code TO permission_code;
ALTER TABLE qtkd.price_list_line RENAME COLUMN line_id TO price_list_line_id;
ALTER TABLE qtkd.reconciliation RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.role_definition RENAME COLUMN code TO role;
ALTER TABLE qtkd.signing_mail RENAME COLUMN id TO signing_mail_id;
ALTER TABLE qtkd.signing_session RENAME COLUMN statement_id TO payment_statement_id;
ALTER TABLE qtkd.user_account RENAME COLUMN user_id TO user_account_id;

ALTER TABLE qtkd.approval_round RENAME CONSTRAINT "approval_round_statement_id_fkey" TO approval_round_payment_statement_id_fkey;
ALTER TABLE qtkd.approval_step RENAME CONSTRAINT "approval_step_round_id_fkey" TO approval_step_approval_round_id_fkey;
ALTER TABLE qtkd.area_assignment RENAME CONSTRAINT "area_assignment_user_id_fkey" TO area_assignment_user_account_id_fkey;
ALTER TABLE qtkd.attachment RENAME CONSTRAINT "attachment_statement_id_fkey" TO attachment_payment_statement_id_fkey;
ALTER TABLE qtkd.change_request RENAME CONSTRAINT "change_request_statement_id_fkey" TO change_request_payment_statement_id_fkey;
ALTER TABLE qtkd.contract RENAME CONSTRAINT "contract_department_fk" TO contract_owning_department_id_fkey;
ALTER TABLE qtkd.contract RENAME CONSTRAINT "contract_cancelled_by_fk" TO contract_cancelled_by_fkey;
ALTER TABLE qtkd.contract_appendix_detail RENAME CONSTRAINT "PK_contract_appendix_detail" TO contract_appendix_detail_pkey;
ALTER TABLE qtkd.contract_appendix_detail RENAME CONSTRAINT "FK_contract_appendix_detail_contract_contract_id" TO contract_appendix_detail_contract_id_fkey;
ALTER TABLE qtkd.contract_appendix_detail RENAME CONSTRAINT "FK_contract_appendix_detail_user_account_created_by" TO contract_appendix_detail_created_by_fkey;
ALTER TABLE qtkd.contract_delivery RENAME CONSTRAINT "contract_delivery_request_id_fkey" TO contract_delivery_contract_cancellation_request_id_fkey;
ALTER TABLE qtkd.login_session RENAME CONSTRAINT "login_session_user_id_fkey" TO login_session_user_account_id_fkey;
ALTER TABLE qtkd.password_otp RENAME CONSTRAINT "password_otp_user_id_fkey" TO password_otp_user_account_id_fkey;
ALTER TABLE qtkd.payment_statement_line RENAME CONSTRAINT "payment_statement_line_statement_id_fkey" TO payment_statement_line_payment_statement_id_fkey;
ALTER TABLE qtkd.reconciliation RENAME CONSTRAINT "reconciliation_statement_id_fkey" TO reconciliation_payment_statement_id_fkey;
ALTER TABLE qtkd.signing_evidence RENAME CONSTRAINT "PK_signing_evidence" TO signing_evidence_pkey;
ALTER TABLE qtkd.signing_evidence RENAME CONSTRAINT "FK_signing_evidence_signing_session_signing_session_id" TO signing_evidence_signing_session_id_fkey;
ALTER TABLE qtkd.signing_mail RENAME CONSTRAINT "PK_signing_mail" TO signing_mail_pkey;
ALTER TABLE qtkd.signing_mail RENAME CONSTRAINT "FK_signing_mail_signing_session_signing_session_id" TO signing_mail_signing_session_id_fkey;
ALTER TABLE qtkd.signing_session RENAME CONSTRAINT "signing_session_statement_id_fkey" TO signing_session_payment_statement_id_fkey;

ALTER INDEX qtkd."approval_round_statement_id_round_no_key" RENAME TO approval_round_payment_statement_id_round_no_key;
ALTER INDEX qtkd."approval_round_statement_id_idx" RENAME TO approval_round_payment_statement_id_idx;
ALTER INDEX qtkd."approval_step_round_id_step_order_key" RENAME TO approval_step_approval_round_id_step_order_key;
ALTER INDEX qtkd."approval_step_round_id_idx" RENAME TO approval_step_approval_round_id_idx;
ALTER INDEX qtkd."area_assignment_user_id_idx" RENAME TO area_assignment_user_account_id_idx;
ALTER INDEX qtkd."attachment_statement_id_idx" RENAME TO attachment_payment_statement_id_idx;
ALTER INDEX qtkd."change_request_statement_id_idx" RENAME TO change_request_payment_statement_id_idx;
ALTER INDEX qtkd."contract_delivery_request_id_key" RENAME TO contract_delivery_contract_cancellation_request_id_key;
ALTER INDEX qtkd."login_session_user_id_idx" RENAME TO login_session_user_account_id_idx;
ALTER INDEX qtkd."login_session_user_id_is_revoked_expires_at_idx" RENAME TO login_session_user_account_id_is_revoked_expires_at_idx;
ALTER INDEX qtkd."password_otp_user_id_idx" RENAME TO password_otp_user_account_id_idx;
ALTER INDEX qtkd."password_otp_user_id_sent_at_idx" RENAME TO password_otp_user_account_id_sent_at_idx;
ALTER INDEX qtkd."payment_statement_line_statement_id_idx" RENAME TO payment_statement_line_payment_statement_id_idx;
ALTER INDEX qtkd."reconciliation_statement_id_key" RENAME TO reconciliation_payment_statement_id_key;
ALTER INDEX qtkd."signing_session_statement_id_idx" RENAME TO signing_session_payment_statement_id_idx;
ALTER INDEX qtkd."IX_signing_evidence_company_token_hash" RENAME TO signing_evidence_company_token_hash_key;
ALTER INDEX qtkd."IX_signing_evidence_customer_token_hash" RENAME TO signing_evidence_customer_token_hash_key;
ALTER INDEX qtkd."IX_signing_mail_signing_session_id_party" RENAME TO signing_mail_signing_session_id_party_key;
ALTER INDEX qtkd."IX_signing_mail_state_next_attempt_at" RENAME TO signing_mail_state_next_attempt_at_idx;

CREATE OR REPLACE FUNCTION qtkd.guard_approval_history()
 RETURNS trigger
 LANGUAGE plpgsql
 SET search_path TO 'pg_catalog', 'qtkd'
AS $function$
BEGIN
  IF TG_OP = 'DELETE' THEN RAISE EXCEPTION 'Approval history cannot be deleted' USING ERRCODE = '23514'; END IF;
  IF TG_TABLE_NAME = 'approval_round' THEN
    IF (to_jsonb(NEW) - ARRAY['result','ended_at']) IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['result','ended_at']) OR OLD.result <> 'Running' THEN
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
