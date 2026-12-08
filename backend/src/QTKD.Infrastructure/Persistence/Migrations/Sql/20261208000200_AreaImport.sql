-- Committed spreadsheet imports of areas: source file, result report and counts.
CREATE TABLE qtkd.area_import (
  import_id uuid NOT NULL,
  import_code varchar(20) NOT NULL,
  file_name varchar(255) NOT NULL,
  file_key varchar(32) NOT NULL,
  file_size bigint NOT NULL,
  report_key varchar(32) NOT NULL,
  report_size bigint NOT NULL,
  imported_by uuid NOT NULL,
  imported_at timestamptz NOT NULL,
  created_count integer NOT NULL,
  error_count integer NOT NULL,
  CONSTRAINT area_import_pkey PRIMARY KEY (import_id),
  CONSTRAINT area_import_imported_by_fkey FOREIGN KEY (imported_by) REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
  CONSTRAINT area_import_valid CHECK (
    import_code ~ '^NK-[0-9]{4}-[0-9]{3,}$' AND btrim(file_name) <> '' AND
    file_key ~ '^[a-f0-9]{32}$' AND report_key ~ '^[a-f0-9]{32}$' AND
    file_size BETWEEN 1 AND 5242880 AND report_size > 0 AND created_count > 0 AND error_count >= 0)
);

CREATE UNIQUE INDEX area_import_import_code_key ON qtkd.area_import (import_code);

ALTER TABLE qtkd.area_import ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.area_import FROM %I', browser_role);
  END LOOP;
END;
$$;
