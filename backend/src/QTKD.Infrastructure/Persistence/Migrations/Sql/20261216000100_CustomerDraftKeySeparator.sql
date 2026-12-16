-- Customer edit drafts name their form after "." instead of "/", which a route segment cannot carry.
DELETE FROM qtkd.document_draft WHERE form_key LIKE 'customer-edit:%/%';
ALTER TABLE qtkd.document_draft DROP CONSTRAINT document_draft_valid;
ALTER TABLE qtkd.document_draft ADD CONSTRAINT document_draft_valid CHECK (
    (form_key ~ '^(contract-new|area-new|customer-new|price-list-new|output-new)$'
      OR form_key ~ '^(contract-edit|appendix-new|appendix-edit|area-edit|price-list-edit|price-revision|output-edit|output-unlock):[^[:space:]:/]{1,80}$'
      OR form_key ~ '^customer-edit:[^[:space:]:/.]{1,80}\.(edit|tax|add-person|edit-person:[0-9a-f-]{36})$')
    AND version > 0 AND (base_version IS NULL OR base_version > 0)
    AND jsonb_typeof(content) = 'object' AND octet_length(content::text) <= 262144
);
