-- The company signs first and the customer second.
-- NOT VALID keeps sessions the customer already signed under the old order; their company signature still completes them.
ALTER TABLE qtkd.signing_evidence
    DROP CONSTRAINT signing_evidence_order,
    ADD CONSTRAINT signing_evidence_order CHECK (customer_canvas IS NULL OR company_canvas IS NOT NULL) NOT VALID;
