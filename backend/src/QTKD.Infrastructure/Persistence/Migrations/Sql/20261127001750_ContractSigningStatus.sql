-- Commit the new enum value before the separate data migration uses it.
ALTER TYPE qtkd.contract_status ADD VALUE IF NOT EXISTS 'Signing';
