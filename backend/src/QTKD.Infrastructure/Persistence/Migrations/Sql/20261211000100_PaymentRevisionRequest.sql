-- Revision requests for payment statements that are no longer edited directly: what is wrong, which lines, why and where it came from.
ALTER TYPE qtkd.change_request_status ADD VALUE IF NOT EXISTS 'Withdrawn';

ALTER TABLE qtkd.change_request
  ADD COLUMN description text,
  ADD COLUMN request_source varchar(30),
  ADD COLUMN statement_status qtkd.payment_status,
  ADD COLUMN line_ids uuid[] NOT NULL DEFAULT ARRAY[]::uuid[],
  ADD COLUMN withdrawn_reason text,
  ADD COLUMN withdrawn_at timestamp(6) with time zone;

-- NOT VALID: older payment revision rows were recorded before these details existed.
ALTER TABLE qtkd.change_request
  ADD CONSTRAINT change_request_payment_revision_details CHECK (
    request_type IS DISTINCT FROM 'Revision' OR payment_statement_id IS NULL OR (
      nullif(btrim(description), '') IS NOT NULL AND statement_status IS NOT NULL
      AND request_source IN ('Review', 'SourceChange', 'SignedCheck', 'CustomerFeedback'))) NOT VALID,
  ADD CONSTRAINT change_request_withdrawn_reason CHECK (withdrawn_at IS NULL OR nullif(btrim(withdrawn_reason), '') IS NOT NULL);

CREATE UNIQUE INDEX change_request_one_pending_payment_revision ON qtkd.change_request (payment_statement_id)
  WHERE request_type = 'Revision' AND status = 'Pending' AND payment_statement_id IS NOT NULL;

ALTER TABLE qtkd.attachment
  ADD COLUMN change_request_id uuid,
  ADD CONSTRAINT attachment_change_request_id_fkey FOREIGN KEY (change_request_id) REFERENCES qtkd.change_request (change_request_id) ON DELETE RESTRICT;
CREATE INDEX attachment_change_request_id_idx ON qtkd.attachment (change_request_id);

INSERT INTO qtkd.permission (permission_code, name) VALUES ('payments.request-revision', 'Lập yêu cầu chỉnh sửa bảng thanh toán')
ON CONFLICT DO NOTHING;
INSERT INTO qtkd.role_permission (role, permission_code) VALUES ('Accountant', 'payments.request-revision') ON CONFLICT DO NOTHING;
