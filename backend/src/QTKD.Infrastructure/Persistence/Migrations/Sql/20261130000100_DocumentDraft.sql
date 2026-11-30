-- Autosave: unsaved contract and appendix forms, one draft per user and form. A draft is never a document.
CREATE TABLE qtkd.document_draft (
  user_id uuid NOT NULL REFERENCES qtkd.user_account(user_account_id) ON DELETE CASCADE,
  form_key varchar(150) NOT NULL,
  base_version integer,
  version integer NOT NULL,
  saved_at timestamptz NOT NULL,
  content jsonb NOT NULL,
  CONSTRAINT document_draft_pkey PRIMARY KEY (user_id, form_key),
  CONSTRAINT document_draft_valid CHECK (
    form_key ~ '^(contract-new|(contract-edit|appendix-new|appendix-edit):[^[:space:]:]{1,100})$' AND
    version > 0 AND (base_version IS NULL OR base_version > 0) AND
    jsonb_typeof(content) = 'object' AND octet_length(content::text) <= 262144)
);

ALTER TABLE qtkd.document_draft ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.document_draft FROM %I', browser_role);
  END LOOP;
END;
$$;
