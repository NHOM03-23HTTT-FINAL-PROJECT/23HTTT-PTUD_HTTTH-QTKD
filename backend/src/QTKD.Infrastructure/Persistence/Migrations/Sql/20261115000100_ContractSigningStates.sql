-- Separate, nontransactional EF migration: new enum values must commit before predicates use them.
ALTER TYPE qtkd.contract_status ADD VALUE IF NOT EXISTS 'Signed';
ALTER TYPE qtkd.contract_status ADD VALUE IF NOT EXISTS 'Expired';
ALTER TYPE qtkd.signing_status ADD VALUE IF NOT EXISTS 'PendingSend';
