-- A rejected case is closed; the contract may then get a new exit case.
DROP INDEX qtkd.contract_exit_contract_id_key;
CREATE INDEX contract_exit_contract_idx ON qtkd.contract_exit(contract_id);
