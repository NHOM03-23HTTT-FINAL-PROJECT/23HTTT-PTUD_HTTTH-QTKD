ALTER TABLE qtkd.contract_exit
    ADD COLUMN document_id uuid CONSTRAINT contract_exit_document_fk REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT;
CREATE UNIQUE INDEX contract_exit_document_id_key ON qtkd.contract_exit(document_id);
