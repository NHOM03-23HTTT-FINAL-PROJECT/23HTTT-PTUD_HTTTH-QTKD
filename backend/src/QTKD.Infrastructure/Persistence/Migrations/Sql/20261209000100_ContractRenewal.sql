-- Renewal proposals decided by the Sales manager and decisions not to renew; proposal files live in attachment.
CREATE TABLE qtkd.renewal_proposal (
  proposal_id uuid NOT NULL,
  proposal_code varchar(20) NOT NULL,
  contract_id uuid NOT NULL,
  proposed_by uuid NOT NULL,
  status varchar(20) NOT NULL,
  new_end_date date NOT NULL,
  adjust_price boolean NOT NULL,
  adjust_terms boolean NOT NULL,
  adjustment_note text NULL,
  discussed_on date NOT NULL,
  contact_name varchar(200) NOT NULL,
  discussion_note text NOT NULL,
  overdue_debt boolean NOT NULL,
  debt_note text NULL,
  payment_due_date date NULL,
  decided_by uuid NULL,
  decided_at timestamptz NULL,
  decision_comment text NULL,
  close_reason text NULL,
  appendix_id uuid NULL,
  submitted_at timestamptz NULL,
  created_at timestamptz NOT NULL,
  updated_at timestamptz NOT NULL,
  version integer NOT NULL,
  CONSTRAINT renewal_proposal_pkey PRIMARY KEY (proposal_id),
  CONSTRAINT renewal_proposal_contract_id_fkey FOREIGN KEY (contract_id) REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
  CONSTRAINT renewal_proposal_appendix_id_fkey FOREIGN KEY (appendix_id) REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
  CONSTRAINT renewal_proposal_proposed_by_fkey FOREIGN KEY (proposed_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT renewal_proposal_decided_by_fkey FOREIGN KEY (decided_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT renewal_proposal_valid CHECK (
    proposal_code ~ '^GH-[0-9]{4}-[0-9]{3,}$' AND
    status IN ('Draft', 'PendingDecision', 'AwaitingPayment', 'Approved', 'Rejected', 'Cancelled', 'Closed', 'Renewed') AND
    btrim(contact_name) <> '' AND btrim(discussion_note) <> '' AND version >= 1 AND
    (status <> 'AwaitingPayment' OR payment_due_date IS NOT NULL))
);

CREATE UNIQUE INDEX renewal_proposal_code_key ON qtkd.renewal_proposal (proposal_code);
CREATE UNIQUE INDEX renewal_proposal_open_key ON qtkd.renewal_proposal (contract_id)
  WHERE status IN ('Draft', 'PendingDecision', 'AwaitingPayment', 'Approved');

ALTER TABLE qtkd.attachment ADD renewal_proposal_id uuid NULL,
  ADD CONSTRAINT attachment_renewal_proposal_id_fkey FOREIGN KEY (renewal_proposal_id) REFERENCES qtkd.renewal_proposal(proposal_id) ON DELETE RESTRICT;
CREATE INDEX attachment_renewal_proposal_id_idx ON qtkd.attachment (renewal_proposal_id);
ALTER TABLE qtkd.attachment DROP CONSTRAINT attachment_one_target;
ALTER TABLE qtkd.attachment ADD CONSTRAINT attachment_one_target CHECK (
  (record_type = 'Contract' AND contract_id IS NOT NULL AND payment_statement_id IS NULL AND volume_line_id IS NULL AND renewal_proposal_id IS NULL) OR
  (record_type = 'PaymentStatement' AND payment_statement_id IS NOT NULL AND contract_id IS NULL AND volume_line_id IS NULL AND renewal_proposal_id IS NULL) OR
  (record_type = 'VolumeLine' AND volume_line_id IS NOT NULL AND contract_id IS NULL AND payment_statement_id IS NULL AND renewal_proposal_id IS NULL) OR
  (record_type = 'RenewalProposal' AND renewal_proposal_id IS NOT NULL AND contract_id IS NULL AND payment_statement_id IS NULL AND volume_line_id IS NULL));

CREATE TABLE qtkd.contract_non_renewal (
  non_renewal_id uuid NOT NULL,
  contract_id uuid NOT NULL,
  reason varchar(20) NOT NULL,
  notice_date date NULL,
  note text NULL,
  proposal_id uuid NULL,
  recorded_by uuid NOT NULL,
  recorded_at timestamptz NOT NULL,
  superseded_at timestamptz NULL,
  CONSTRAINT contract_non_renewal_pkey PRIMARY KEY (non_renewal_id),
  CONSTRAINT contract_non_renewal_contract_id_fkey FOREIGN KEY (contract_id) REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
  CONSTRAINT contract_non_renewal_proposal_id_fkey FOREIGN KEY (proposal_id) REFERENCES qtkd.renewal_proposal(proposal_id) ON DELETE RESTRICT,
  CONSTRAINT contract_non_renewal_recorded_by_fkey FOREIGN KEY (recorded_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT contract_non_renewal_valid CHECK (
    reason IN ('CustomerDeclined', 'Other', 'ManagerRejected') AND
    (reason = 'ManagerRejected' OR notice_date IS NOT NULL) AND
    (reason <> 'Other' OR btrim(coalesce(note, '')) <> ''))
);

CREATE UNIQUE INDEX contract_non_renewal_current_key ON qtkd.contract_non_renewal (contract_id) WHERE superseded_at IS NULL;

DO $$
DECLARE browser_role text; t text;
BEGIN
  FOREACH t IN ARRAY ARRAY['renewal_proposal', 'contract_non_renewal'] LOOP
    EXECUTE format('ALTER TABLE qtkd.%I ENABLE ROW LEVEL SECURITY', t);
    FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
      EXECUTE format('REVOKE ALL ON qtkd.%I FROM %I', t, browser_role);
    END LOOP;
  END LOOP;
END;
$$;
