-- Separate, nontransactional EF migration: new enum values must commit before predicates use them.
-- Price list lifecycle mirrors the contract: Submitted/UnderReview/RevisionRequested/Rejected/Cancelled, plus Superseded.
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'Submitted';
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'UnderReview';
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'RevisionRequested';
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'Rejected';
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'Cancelled';
ALTER TYPE qtkd.price_list_status ADD VALUE IF NOT EXISTS 'Superseded';
ALTER TYPE qtkd.document_record_type ADD VALUE IF NOT EXISTS 'PriceList';
