-- Original statements predate the manager role, regardless of the creator's current job.
ALTER TABLE qtkd.payment_statement
    ADD COLUMN created_by_role qtkd.user_role NOT NULL DEFAULT 'Accountant',
    ADD CONSTRAINT payment_statement_creator_role_check
        CHECK (created_by_role IN ('Accountant', 'AccountingManager'));
