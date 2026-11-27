-- Commit the new signing status before the separate constraint migration references it.
ALTER TYPE qtkd.signing_status ADD VALUE IF NOT EXISTS 'Declined';
